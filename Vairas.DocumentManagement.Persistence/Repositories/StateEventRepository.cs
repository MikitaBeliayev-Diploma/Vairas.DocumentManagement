namespace Vairas.DocumentManagement.Persistence.Repositories;

public sealed class StateEventRepository(DocumentDbContext db) : IStateEventRepository
{
    public async Task<IReadOnlyList<StateEvent>> ListByContractAsync(
        Guid schoolId,
        Guid contractId,
        CancellationToken ct
    )
    {
        return await db.StateEvents.Where(x => x.SchoolId == schoolId && x.ContractId == contractId).ToArrayAsync(ct);
    }

    public async Task<IReadOnlyList<StateEvent>> ListByDocumentAsync(
        Guid schoolId,
        Guid documentId,
        IReadOnlyCollection<Guid> versionIds,
        bool everyDocumentEvent,
        CancellationToken ct
    )
    {
        var ids = versionIds.ToArray();
        // A line of the document names the selected version in its states, in the form the history writes it.
        var pointers = ids.Select(id => DocumentRules.Pointer(id)).ToArray();
        return await db
            .StateEvents.Where(x =>
                x.SchoolId == schoolId
                && (
                    x.DocumentVersionId != null && ids.Contains(x.DocumentVersionId.Value)
                    || x.DocumentId == documentId
                        && (
                            everyDocumentEvent
                            || pointers.Contains(x.ToState)
                            || x.FromState != null && pointers.Contains(x.FromState)
                        )
                )
            )
            .ToArrayAsync(ct);
    }

    public void Add(StateEvent stateEvent)
    {
        db.StateEvents.Add(stateEvent);
    }
}
