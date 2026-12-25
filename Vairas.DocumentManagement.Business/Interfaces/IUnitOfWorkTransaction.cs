namespace Vairas.DocumentManagement.Business.Interfaces;

/// <summary>Rolls back on disposal unless it was committed. What was read inside it is not reused afterwards.</summary>
public interface IUnitOfWorkTransaction : IAsyncDisposable
{
    /// <summary>Saves the changes that are not sent yet and makes the whole transaction permanent.</summary>
    Task CommitAsync(CancellationToken ct);
}
