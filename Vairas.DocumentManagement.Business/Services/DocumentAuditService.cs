namespace Vairas.DocumentManagement.Business.Services;

public sealed class DocumentAuditService(IUnitOfWork unitOfWork, IStateEventRepository events, TimeProvider clock)
    : IDocumentAuditService
{
    public Task RecordTemplateAsync(
        DocumentTemplate template,
        string action,
        Guid? versionId,
        OperationReceipt receipt,
        string reason,
        CancellationToken ct
    )
    {
        return AddAsync(
            template.SchoolId,
            action,
            previousState: null,
            template.HasActiveVersion ? TemplateStates.Active : TemplateStates.NoActiveVersion,
            template.Revision,
            receipt,
            reason,
            ct,
            templateId: template.TemplateId,
            templateVersionId: versionId
        );
    }

    public Task RecordContractAsync(
        TrainingContract contract,
        string action,
        ContractStatus? previousStatus,
        Guid? signedCopyId,
        OperationReceipt receipt,
        string reason,
        CancellationToken ct
    )
    {
        return AddAsync(
            contract.SchoolId,
            action,
            previousStatus?.ToString(),
            contract.Status.ToString(),
            contract.Revision,
            receipt,
            reason,
            ct,
            contractId: contract.ContractId,
            signedCopyId: signedCopyId
        );
    }

    public Task RecordVersionAsync(
        DocumentVersion version,
        string action,
        DocumentVersionState? previousState,
        OperationReceipt receipt,
        string reason,
        CancellationToken ct
    )
    {
        return AddAsync(
            version.SchoolId,
            action,
            previousState?.ToString(),
            version.State.ToString(),
            version.Revision,
            receipt,
            reason,
            ct,
            documentVersionId: version.DocumentVersionId
        );
    }

    public Task RecordDocumentAsync(
        TrainingDocument document,
        Guid? previousVersionId,
        bool created,
        OperationReceipt receipt,
        string reason,
        CancellationToken ct
    )
    {
        var action =
            created ? AuditActions.DocumentCreated
            : previousVersionId == document.CurrentVersionId ? AuditActions.DocumentChanged
            : document.CurrentVersionId is null ? AuditActions.CurrentVersionCleared
            : AuditActions.CurrentVersionSelected;
        return AddAsync(
            document.SchoolId,
            action,
            created ? null : DocumentRules.Pointer(previousVersionId),
            DocumentRules.Pointer(document.CurrentVersionId),
            document.Revision,
            receipt,
            reason,
            ct,
            documentId: document.DocumentId
        );
    }

    private async Task AddAsync(
        Guid schoolId,
        string action,
        string? previousState,
        string state,
        long sequenceNo,
        OperationReceipt receipt,
        string reason,
        CancellationToken ct,
        Guid? templateId = null,
        Guid? templateVersionId = null,
        Guid? contractId = null,
        Guid? signedCopyId = null,
        Guid? documentId = null,
        Guid? documentVersionId = null
    )
    {
        await unitOfWork.SaveChangesAsync(ct);
        events.Add(
            new StateEvent
            {
                EventId = Guid.NewGuid(),
                SchoolId = schoolId,
                TemplateId = templateId,
                TemplateVersionId = templateVersionId,
                ContractId = contractId,
                SignedCopyId = signedCopyId,
                DocumentId = documentId,
                DocumentVersionId = documentVersionId,
                Action = action,
                FromState = previousState,
                ToState = state,
                SequenceNo = sequenceNo,
                ActorId = receipt.ActorId,
                CommandId = receipt.CommandId,
                OccurredAt = clock.GetUtcNow(),
                Reason = reason,
            }
        );
        await unitOfWork.SaveChangesAsync(ct);
    }
}
