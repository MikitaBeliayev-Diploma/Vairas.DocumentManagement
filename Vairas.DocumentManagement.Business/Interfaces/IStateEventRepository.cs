namespace Vairas.DocumentManagement.Business.Interfaces;

public interface IStateEventRepository
{
    Task<IReadOnlyList<StateEvent>> ListByContractAsync(Guid schoolId, Guid contractId, CancellationToken ct);

    /// <summary>
    /// The history of a document and of the given versions. Unless every line of the document itself is asked for,
    /// only the lines that mention one of the given versions as the selected one are returned.
    /// </summary>
    Task<IReadOnlyList<StateEvent>> ListByDocumentAsync(
        Guid schoolId,
        Guid documentId,
        IReadOnlyCollection<Guid> versionIds,
        bool everyDocumentEvent,
        CancellationToken ct
    );
    void Add(StateEvent stateEvent);
}
