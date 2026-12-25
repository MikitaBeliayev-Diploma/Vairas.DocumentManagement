namespace Vairas.DocumentManagement.Business.Interfaces;

/// <summary>
/// Keeps a receipt and the answer of every command, so a repeated command gets the saved answer and is not carried
/// out twice. All methods work inside the transaction the caller has opened.
/// </summary>
public interface IDocumentCommandJournal
{
    /// <summary>
    /// The saved answer of an earlier run of the command, or null when the command was not answered yet. Throws
    /// <see cref="ConflictException"/> when the operation ID was used for a different command.
    /// </summary>
    Task<CommandAnswer<T>?> FindSavedAnswerAsync<T>(DocumentCommandContext context, CancellationToken ct);

    /// <summary>
    /// Writes the receipt of a command that is carried out for the first time. Throws
    /// <see cref="ConflictException"/> when the same command is already being carried out.
    /// </summary>
    Task<OperationReceipt> OpenAsync(DocumentCommandContext context, CancellationToken ct);

    /// <summary>Saves the answer, marks the command as carried out and commits the transaction.</summary>
    Task<CommandAnswer<T>> CompleteAsync<T>(
        IUnitOfWorkTransaction transaction,
        OperationReceipt receipt,
        T answer,
        CancellationToken ct
    );

    /// <summary>
    /// Saves the answer and commits the transaction, leaving the receipt open: the command is accepted, and a
    /// worker decides later how it ends.
    /// </summary>
    Task<CommandAnswer<T>> AcceptAsync<T>(
        IUnitOfWorkTransaction transaction,
        OperationReceipt receipt,
        T answer,
        CancellationToken ct
    );

    /// <summary>Writes the receipt of something the service does on its own, without a user.</summary>
    Task<OperationReceipt> OpenSystemReceiptAsync(Guid schoolId, string commandName, CancellationToken ct);
}
