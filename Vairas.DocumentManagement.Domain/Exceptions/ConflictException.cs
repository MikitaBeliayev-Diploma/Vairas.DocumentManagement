namespace Vairas.DocumentManagement.Domain.Exceptions;

/// <summary>The request conflicts with the stored state: a stale revision, changed evidence or a reused operation ID.</summary>
public sealed class ConflictException(string message = ErrorMessages.ResourceConflict, Exception? innerException = null)
    : VairasBaseException(message, innerException);
