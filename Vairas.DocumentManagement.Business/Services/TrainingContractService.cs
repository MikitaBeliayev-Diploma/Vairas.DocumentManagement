namespace Vairas.DocumentManagement.Business.Services;

/// <summary>
/// Generated training contracts and their signed copies. A contract is read by the administrators of the school
/// and by the learner who is a party to it; anybody else is told that it does not exist.
/// </summary>
public sealed class TrainingContractService(
    IUnitOfWork unitOfWork,
    ITrainingContractRepository contracts,
    IFileObjectRepository files,
    IStateEventRepository events,
    IDocumentAuthorizationService authorization,
    IDocumentCommandJournal journal,
    IDocumentAuditService audit,
    TimeProvider clock
) : ITrainingContractService
{
    public async Task<ContractDto[]> ListContractsAsync(
        Guid schoolId,
        Guid enrollmentId,
        DocumentActor actor,
        CancellationToken ct
    )
    {
        var authority = await authorization.AuthorizeAsync(
            schoolId,
            enrollmentId,
            actor,
            administratorRequired: false,
            ct
        );
        if (!authority.MayReadContracts)
        {
            throw new NotFoundException();
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(schoolId, write: false, ct);
        var result = new List<ContractDto>();
        var found = await contracts.ListByEnrollmentAsync(schoolId, enrollmentId, ct);
        foreach (
            var contract in found.OrderBy(contract => contract.GeneratedAt).ThenBy(contract => contract.ContractId)
        )
        {
            result.Add(await ToDtoAsync(contract, ct));
        }

        return result.ToArray();
    }

    public async Task<ContractDto> GetContractAsync(
        Guid schoolId,
        Guid contractId,
        DocumentActor actor,
        CancellationToken ct
    )
    {
        await authorization.AuthorizeAsync(schoolId, null, actor, administratorRequired: false, ct);
        TrainingContract found;
        await using (var read = await unitOfWork.BeginTransactionAsync(schoolId, write: false, ct))
        {
            found = await FindContractAsync(schoolId, contractId, ct);
        }

        // Who may read the contract depends on its enrollment, which is known only after the contract is read.
        var authority = await authorization.AuthorizeAsync(
            schoolId,
            found.EnrollmentId,
            actor,
            administratorRequired: false,
            ct
        );
        if (!authority.MayReadContracts)
        {
            throw new NotFoundException();
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(schoolId, write: false, ct);
        return await ToDtoAsync(await FindContractAsync(schoolId, contractId, ct), ct);
    }

    public async Task<HistoryEntryDto[]> GetHistoryAsync(
        Guid schoolId,
        Guid contractId,
        DocumentActor actor,
        CancellationToken ct
    )
    {
        var contract = await GetContractAsync(schoolId, contractId, actor, ct);
        await authorization.AuthorizeAsync(schoolId, contract.EnrollmentId, actor, administratorRequired: false, ct);
        await using var transaction = await unitOfWork.BeginTransactionAsync(schoolId, write: false, ct);
        return (await events.ListByContractAsync(schoolId, contractId, ct)).ToHistory();
    }

    public async Task<CommandAnswer<ContractDto>> AttachSignedCopyAsync(
        AttachSignedCopyCommand command,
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
        DocumentCommandValidator.RequireText(command.Basis);
        if (command.DeclaredSignedAt > clock.GetUtcNow())
        {
            throw new BadRequestException(ErrorMessages.SigningDateInFuture);
        }

        var context = new DocumentCommandContext(
            command.SchoolId,
            command.OperationId,
            CommandNames.AttachSignedCopy,
            CommandFingerprint.Compute(command, actor.UserId),
            actor,
            authority
        );

        await using var transaction = await unitOfWork.BeginTransactionAsync(command.SchoolId, write: true, ct);
        var saved = await journal.FindSavedAnswerAsync<ContractDto>(context, ct);
        if (saved is not null)
        {
            return saved;
        }

        var receipt = await journal.OpenAsync(context, ct);
        var contract = await FindContractAsync(command.SchoolId, command.ContractId, ct);
        DocumentCommandValidator.RequireRevision(contract.Revision, command.ExpectedRevision);
        if (contract.IsCancelled)
        {
            throw new UnprocessableEntityException(ErrorMessages.ContractCancelled);
        }

        var file = await files.FindAsync(command.SchoolId, command.FileId, ct) ?? throw new NotFoundException();
        DocumentCommandValidator.RequireUsable(file, FilePurpose.SignedCopy);
        var copies = await contracts.ListSignedCopiesAsync(command.SchoolId, command.ContractId, ct);
        foreach (var current in copies.Where(copy => copy.IsCurrent))
        {
            current.Supersede();
        }

        // A contract has at most one current copy, and the database checks it on every save: the earlier copy has
        // to stop being current there before the new one is added.
        await unitOfWork.SaveChangesAsync(ct);
        var signedCopy = new ContractSignedCopy
        {
            SignedCopyId = Guid.NewGuid(),
            SchoolId = command.SchoolId,
            ContractId = command.ContractId,
            CopyNo = copies.Count == 0 ? 1 : copies.Max(copy => copy.CopyNo) + 1,
            FileId = command.FileId,
            IsCurrent = true,
            DeclaredSignedAt = command.DeclaredSignedAt.ToUniversalTime(),
            RecordedAt = clock.GetUtcNow(),
            RecordedBy = actor.UserId,
            Basis = command.Basis,
        };
        contracts.AddSignedCopy(signedCopy);
        var previousStatus = contract.Status;
        contract.RecordSignedCopy();
        await audit.RecordContractAsync(
            contract,
            copies.Count == 0 ? AuditActions.SignedCopyAttached : AuditActions.SignedCopyReplaced,
            previousStatus,
            signedCopy.SignedCopyId,
            receipt,
            command.Basis,
            ct
        );
        receipt.ContractId = contract.ContractId;
        return await journal.CompleteAsync(transaction, receipt, await ToDtoAsync(contract, ct), ct);
    }

    public async Task<CommandAnswer<ContractDto>> CancelContractAsync(
        CancelContractCommand command,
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
        DocumentCommandValidator.RequireText(command.Reason);
        var context = new DocumentCommandContext(
            command.SchoolId,
            command.OperationId,
            CommandNames.CancelContract,
            CommandFingerprint.Compute(command, actor.UserId),
            actor,
            authority
        );

        await using var transaction = await unitOfWork.BeginTransactionAsync(command.SchoolId, write: true, ct);
        var saved = await journal.FindSavedAnswerAsync<ContractDto>(context, ct);
        if (saved is not null)
        {
            return saved;
        }

        var receipt = await journal.OpenAsync(context, ct);
        var contract = await FindContractAsync(command.SchoolId, command.ContractId, ct);
        DocumentCommandValidator.RequireRevision(contract.Revision, command.ExpectedRevision);
        if (contract.IsCancelled)
        {
            throw new UnprocessableEntityException(ErrorMessages.ContractCancelled);
        }

        var previousStatus = contract.Status;
        contract.Cancel();
        await audit.RecordContractAsync(
            contract,
            AuditActions.Cancelled,
            previousStatus,
            signedCopyId: null,
            receipt,
            command.Reason,
            ct
        );
        receipt.ContractId = contract.ContractId;
        return await journal.CompleteAsync(transaction, receipt, await ToDtoAsync(contract, ct), ct);
    }

    private async Task<ContractDto> ToDtoAsync(TrainingContract contract, CancellationToken ct)
    {
        return contract.ToDto(await contracts.ListSignedCopiesAsync(contract.SchoolId, contract.ContractId, ct));
    }

    private async Task<TrainingContract> FindContractAsync(Guid schoolId, Guid contractId, CancellationToken ct)
    {
        return await contracts.FindAsync(schoolId, contractId, ct) ?? throw new NotFoundException();
    }
}
