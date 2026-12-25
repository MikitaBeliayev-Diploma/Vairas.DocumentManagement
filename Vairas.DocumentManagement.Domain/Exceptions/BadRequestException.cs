namespace Vairas.DocumentManagement.Domain.Exceptions;

/// <summary>The request is well-formed but its arguments are not acceptable.</summary>
public sealed class BadRequestException(
    string message = ErrorMessages.RequestNotValid,
    Exception? innerException = null
) : VairasBaseException(message, innerException);
