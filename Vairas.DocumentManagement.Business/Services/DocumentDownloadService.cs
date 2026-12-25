namespace Vairas.DocumentManagement.Business.Services;

/// <summary>
/// Downloads in two steps. First the user asks for a link and gets a grant that lives for a minute. Then the user
/// follows the link, and everything is checked again: the grant only names the file, it does not prove the right
/// to read it at the moment of the download.
/// </summary>
public sealed class DocumentDownloadService(
    IUnitOfWork unitOfWork,
    ITrainingDocumentRepository documents,
    ITrainingContractRepository contracts,
    IRenderedArtifactRepository artifacts,
    IDownloadGrantRepository grants,
    IFileObjectRepository files,
    IDocumentAuthorizationService authorization,
    IOwnerDecisionService ownerDecisions,
    IFileContentService content,
    DocumentOptions options,
    TimeProvider clock
) : IDocumentDownloadService
{
    private const string HistoricalNameSuffix = "-history";

    public async Task<DocumentDownloadDto> RequestDownloadAsync(
        RequestDownloadCommand command,
        DocumentActor actor,
        CancellationToken ct
    )
    {
        var schoolId = command.SchoolId;
        await authorization.AuthorizeAsync(schoolId, null, actor, administratorRequired: false, ct);
        if (!ArtifactFormats.IsKnown(command.Format))
        {
            throw new BadRequestException(ErrorMessages.DownloadFormatNotValid);
        }

        // The same address serves documents and contracts: the ID is looked up as a document first.
        TrainingDocument? document;
        TrainingContract? contract;
        await using (var read = await unitOfWork.BeginTransactionAsync(schoolId, write: false, ct))
        {
            document = await documents.FindAsync(schoolId, command.DocumentId, ct);
            contract = document is null ? await contracts.FindAsync(schoolId, command.DocumentId, ct) : null;
        }

        DocumentAuthority authority;
        DownloadTarget target;
        if (document is not null)
        {
            authority = await authorization.AuthorizeAsync(
                schoolId,
                document.EnrollmentId,
                actor,
                administratorRequired: false,
                ct
            );
            target = await FindDocumentTargetAsync(command, document, authority, ct);
        }
        else if (contract is not null)
        {
            authority = await authorization.AuthorizeAsync(
                schoolId,
                contract.EnrollmentId,
                actor,
                administratorRequired: false,
                ct
            );
            target = await FindContractTargetAsync(command, contract, authority, ct);
        }
        else
        {
            throw new NotFoundException();
        }

        var grant = new DownloadGrant
        {
            Id = Guid.NewGuid(),
            SchoolId = schoolId,
            ActorId = actor.UserId,
            DocumentId = command.DocumentId,
            FileId = target.FileId,
            VersionId = target.VersionId,
            SignedCopyId = target.SignedCopyId,
            Historical = command.Historical,
            ExpiresAt = clock.GetUtcNow().Add(DownloadGrant.Lifetime),
        };
        await using (var transaction = await unitOfWork.BeginTransactionAsync(schoolId, write: true, ct))
        {
            authorization.RequireAdmission(actor);
            authorization.RequireUnexpired(authority);
            grants.Add(grant);
            await transaction.CommitAsync(ct);
        }

        var url = $"{options.PublicOrigin.TrimEnd('/')}/api/v1/document-downloads/{grant.Id:D}?schoolId={schoolId:D}";
        return new(command.DocumentId, url, grant.ExpiresAt);
    }

    public async Task<DownloadContentDto> GetContentAsync(
        Guid schoolId,
        Guid grantId,
        DocumentActor actor,
        CancellationToken ct
    )
    {
        await authorization.AuthorizeAsync(schoolId, null, actor, administratorRequired: false, ct);
        DownloadGrant grant;
        FileObject file;
        DocumentVersion? version = null;
        TrainingDocument? document = null;
        TrainingContract? contract = null;
        await using (var read = await unitOfWork.BeginTransactionAsync(schoolId, write: false, ct))
        {
            grant = await grants.FindAsync(schoolId, grantId, ct) ?? throw new NotFoundException();
            if (!grant.IsUsableBy(actor.UserId, clock.GetUtcNow()))
            {
                throw new NotFoundException();
            }

            file = await files.FindAsync(schoolId, grant.FileId, ct) ?? throw new NotFoundException();
            if (file.ScanStatus != ScanStatus.Clean)
            {
                throw new UnprocessableEntityException(ErrorMessages.CleanFileRequired);
            }

            if (grant.VersionId is Guid versionId)
            {
                version = await FindVersionAsync(schoolId, versionId, ct);
                document = await FindDocumentAsync(schoolId, version.DocumentId, ct);
            }
            else
            {
                contract = await FindContractAsync(schoolId, grant.DocumentId, ct);
            }

            if (
                grant.SignedCopyId is Guid signedCopyId
                && !grant.Historical
                && !(await FindSignedCopyAsync(schoolId, signedCopyId, ct)).IsCurrent
            )
            {
                throw new ConflictException(ErrorMessages.SignedCopyChanged);
            }
        }

        var enrollmentId = document?.EnrollmentId ?? contract?.EnrollmentId ?? throw new NotFoundException();
        var authority = await authorization.AuthorizeAsync(
            schoolId,
            enrollmentId,
            actor,
            administratorRequired: false,
            ct
        );
        if (document is not null && version is not null)
        {
            await RequireReadableVersionAsync(grant, document, version, authority, actor, ct);
        }
        else if (contract is not null)
        {
            RequireReadableContract(grant, contract, authority);
        }

        var bytes = await content.ReadAsync(file, ct);
        authorization.RequireAdmission(actor);
        var now = clock.GetUtcNow();
        if (grant.HasExpired(now) || authority.ValidUntil <= now)
        {
            throw new ServiceUnavailableException(ErrorMessages.AdmissionExpired);
        }

        // Reading the file took time: the local state is checked once more before the bytes are given out.
        if (!grant.Historical && version is not null)
        {
            await RequireUnchangedVersionAsync(schoolId, version, ct);
        }

        if (!grant.Historical && contract is not null)
        {
            await RequireUnchangedContractAsync(grant, contract, ct);
        }

        var extension = file.MediaType == MediaTypes.Pdf ? ArtifactFormats.Pdf : ArtifactFormats.Docx;
        var suffix = grant.Historical ? HistoricalNameSuffix : "";
        return new(bytes, file.MediaType, $"{grant.DocumentId:D}{suffix}.{extension}");
    }

    private async Task<DownloadTarget> FindDocumentTargetAsync(
        RequestDownloadCommand command,
        TrainingDocument document,
        DocumentAuthority authority,
        CancellationToken ct
    )
    {
        if (!CanRead(authority, document.Kind, published: true))
        {
            throw new NotFoundException();
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(command.SchoolId, write: false, ct);
        var versionId = command.VersionId
            ?? document.CurrentVersionId
            ?? throw new UnprocessableEntityException(ErrorMessages.NoCurrentDocument);
        var version = await FindVersionAsync(command.SchoolId, versionId, ct);
        if (version.DocumentId != document.DocumentId)
        {
            throw new NotFoundException();
        }

        if (!command.Historical)
        {
            if (document.CurrentVersionId != version.DocumentVersionId || !version.IsPublished)
            {
                throw new UnprocessableEntityException(ErrorMessages.CurrentPublicationRequired);
            }
        }
        else if (!CanRead(authority, document.Kind, version.IsVisibleToReaders))
        {
            throw new NotFoundException();
        }

        var artifact = await artifacts.FindByVersionAsync(
            command.SchoolId,
            version.DocumentVersionId,
            command.Format,
            ct
        ) ?? throw new NotFoundException();
        return new(artifact.FileId, version.DocumentVersionId, SignedCopyId: null);
    }

    private async Task<DownloadTarget> FindContractTargetAsync(
        RequestDownloadCommand command,
        TrainingContract contract,
        DocumentAuthority authority,
        CancellationToken ct
    )
    {
        if (!authority.MayReadContracts)
        {
            throw new NotFoundException();
        }

        if (!command.Historical && contract.IsCancelled)
        {
            throw new UnprocessableEntityException(ErrorMessages.ContractCancelled);
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(command.SchoolId, write: false, ct);
        if (command.VersionId is Guid signedCopyId)
        {
            // A signed copy exists only as the PDF that was uploaded.
            var signedCopy = await FindSignedCopyAsync(command.SchoolId, signedCopyId, ct);
            if (
                signedCopy.ContractId != contract.ContractId
                || command.Format != ArtifactFormats.Pdf
                || !command.Historical && !signedCopy.IsCurrent
            )
            {
                throw new NotFoundException();
            }

            return new(signedCopy.FileId, VersionId: null, signedCopy.SignedCopyId);
        }

        var artifact = await artifacts.FindByContractAsync(command.SchoolId, contract.ContractId, command.Format, ct)
            ?? throw new NotFoundException();
        return new(artifact.FileId, VersionId: null, SignedCopyId: null);
    }

    private async Task RequireReadableVersionAsync(
        DownloadGrant grant,
        TrainingDocument document,
        DocumentVersion version,
        DocumentAuthority authority,
        DocumentActor actor,
        CancellationToken ct
    )
    {
        if (!CanRead(authority, document.Kind, version.IsVisibleToReaders))
        {
            throw new NotFoundException();
        }

        if (grant.Historical)
        {
            return;
        }

        if (document.CurrentVersionId != version.DocumentVersionId || !version.IsPublished)
        {
            throw new UnprocessableEntityException(ErrorMessages.CurrentPublicationRequired);
        }

        // A version published as ready is given out as the document in use only while its evidence is current.
        if (version.State == DocumentVersionState.PublishedReady)
        {
            await ownerDecisions.RequireCurrentAsync(document.SchoolId, version, actor, ct);
        }
    }

    private static void RequireReadableContract(
        DownloadGrant grant,
        TrainingContract contract,
        DocumentAuthority authority
    )
    {
        if (!authority.MayReadContracts)
        {
            throw new NotFoundException();
        }

        if (!grant.Historical && contract.IsCancelled)
        {
            throw new UnprocessableEntityException(ErrorMessages.ContractCancelled);
        }
    }

    private async Task RequireUnchangedVersionAsync(Guid schoolId, DocumentVersion version, CancellationToken ct)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(schoolId, write: false, ct);
        var document = await FindDocumentAsync(schoolId, version.DocumentId, ct);
        var current = await FindVersionAsync(schoolId, version.DocumentVersionId, ct);
        if (document.CurrentVersionId != version.DocumentVersionId || !current.IsPublished)
        {
            throw new ConflictException(ErrorMessages.DocumentChanged);
        }
    }

    private async Task RequireUnchangedContractAsync(
        DownloadGrant grant,
        TrainingContract contract,
        CancellationToken ct
    )
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(contract.SchoolId, write: false, ct);
        var current = await FindContractAsync(contract.SchoolId, contract.ContractId, ct);
        if (
            current.IsCancelled
            || grant.SignedCopyId is Guid signedCopyId
                && !(await FindSignedCopyAsync(contract.SchoolId, signedCopyId, ct)).IsCurrent
        )
        {
            throw new ConflictException(ErrorMessages.ContractChanged);
        }
    }

    private static bool CanRead(DocumentAuthority authority, DocumentKind kind, bool published)
    {
        return DocumentRules.CanRead(
            authority.Administrator,
            authority.Self,
            authority.AssignedTeacher,
            kind,
            published
        );
    }

    private async Task<TrainingDocument> FindDocumentAsync(Guid schoolId, Guid documentId, CancellationToken ct)
    {
        return await documents.FindAsync(schoolId, documentId, ct) ?? throw new NotFoundException();
    }

    private async Task<DocumentVersion> FindVersionAsync(Guid schoolId, Guid versionId, CancellationToken ct)
    {
        return await documents.FindVersionAsync(schoolId, versionId, ct) ?? throw new NotFoundException();
    }

    private async Task<TrainingContract> FindContractAsync(Guid schoolId, Guid contractId, CancellationToken ct)
    {
        return await contracts.FindAsync(schoolId, contractId, ct) ?? throw new NotFoundException();
    }

    private async Task<ContractSignedCopy> FindSignedCopyAsync(Guid schoolId, Guid signedCopyId, CancellationToken ct)
    {
        return await contracts.FindSignedCopyAsync(schoolId, signedCopyId, ct) ?? throw new NotFoundException();
    }
}
