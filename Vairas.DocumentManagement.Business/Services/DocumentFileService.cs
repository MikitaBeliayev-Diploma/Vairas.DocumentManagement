namespace Vairas.DocumentManagement.Business.Services;

/// <summary>Uploads of administrators: DOCX templates and scans of signed contracts.</summary>
public sealed class DocumentFileService(
    IUnitOfWork unitOfWork,
    IFileObjectRepository files,
    IDocumentAuthorizationService authorization,
    IDocumentCommandJournal journal,
    IFileContentService content,
    IDocumentRenderer renderer,
    DocumentOptions options
) : IDocumentFileService
{
    public async Task<FileDto> GetFileAsync(Guid schoolId, Guid fileId, DocumentActor actor, CancellationToken ct)
    {
        await authorization.AuthorizeAsync(schoolId, null, actor, administratorRequired: true, ct);
        await using var transaction = await unitOfWork.BeginTransactionAsync(schoolId, write: false, ct);
        var file = await files.FindAsync(schoolId, fileId, ct) ?? throw new NotFoundException();
        return file.ToDto();
    }

    public async Task<CommandAnswer<FileDto>> UploadFileAsync(
        UploadFileCommand command,
        DocumentActor actor,
        CancellationToken ct
    )
    {
        var authority = await authorization.AuthorizeAsync(
            command.SchoolId,
            null,
            actor,
            administratorRequired: true,
            ct
        );
        var purpose = ParseUploadPurpose(command.Purpose);
        if (command.Content.LongLength is 0 || command.Content.LongLength > options.MaxUploadBytes)
        {
            throw new BadRequestException(ErrorMessages.UploadNotValid);
        }

        var fingerprint = CommandFingerprint.Compute(command, actor.UserId);
        var context = new DocumentCommandContext(
            command.SchoolId,
            command.OperationId,
            CommandNames.UploadFile,
            fingerprint,
            actor,
            authority
        );
        await using (var read = await unitOfWork.BeginTransactionAsync(command.SchoolId, write: false, ct))
        {
            var earlier = await journal.FindSavedAnswerAsync<FileDto>(context, ct);
            if (earlier is not null)
            {
                return earlier;
            }
        }

        if (purpose == FilePurpose.Template)
        {
            // The kind is not known yet: the file becomes a version of some template only later.
            renderer.ValidateTemplate(command.Content, kind: null);
        }
        else if (!command.Content.AsSpan().StartsWith("%PDF-"u8))
        {
            throw new BadRequestException(ErrorMessages.PdfRequired);
        }

        var file = await content.SaveAsync(
            command.SchoolId,
            actor.UserId,
            purpose,
            command.Content,
            purpose == FilePurpose.Template ? MediaTypes.Docx : MediaTypes.Pdf,
            ct
        );

        // Storing and scanning took time: the session and the authority are confirmed again before the answer.
        actor = await authorization.ReadmitAsync(actor, ct);
        authority = await authorization.AuthorizeAsync(command.SchoolId, null, actor, administratorRequired: true, ct);
        context = context with { Actor = actor, Authority = authority };

        await using var transaction = await unitOfWork.BeginTransactionAsync(command.SchoolId, write: true, ct);
        var saved = await journal.FindSavedAnswerAsync<FileDto>(context, ct);
        if (saved is not null)
        {
            return saved;
        }

        var receipt = await journal.OpenAsync(context, ct);
        return await journal.CompleteAsync(transaction, receipt, file.ToDto(), ct);
    }

    /// <summary>Only templates and signed copies are uploaded; the other purposes are files the service makes itself.</summary>
    private static FilePurpose ParseUploadPurpose(string purpose)
    {
        return
            DocumentCommandValidator.TryParseExact<FilePurpose>(purpose, out var parsed)
            && parsed is FilePurpose.Template or FilePurpose.SignedCopy
            ? parsed
            : throw new BadRequestException(ErrorMessages.UploadNotValid);
    }
}
