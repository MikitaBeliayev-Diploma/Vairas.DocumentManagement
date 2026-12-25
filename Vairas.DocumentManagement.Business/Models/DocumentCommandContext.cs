namespace Vairas.DocumentManagement.Business.Models;

/// <summary>
/// What identifies one command of one actor: the operation ID the client chose, the name of the command and the
/// fingerprint of what was asked. It is used to find a repetition of the command and to write its receipt.
/// </summary>
public sealed record DocumentCommandContext(
    Guid SchoolId,
    Guid OperationId,
    string CommandName,
    string Fingerprint,
    DocumentActor Actor,
    DocumentAuthority Authority
);
