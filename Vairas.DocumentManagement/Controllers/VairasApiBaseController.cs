namespace Vairas.DocumentManagement.Controllers;

/// <summary>
/// Common HTTP-level contract for MVC controllers: automatic model validation (converted to the VALIDATION_FAILED
/// problem by ExceptionHandlingConfiguration), binding-source inference and the helpers the controllers share.
/// Authorization stays on each controller.
/// </summary>
[ApiController]
public abstract class VairasApiBaseController : ControllerBase
{
    /// <summary>
    /// Reads the operation ID from the <c>Idempotency-Key</c> header. The same ID with the same request returns the
    /// saved answer instead of repeating the command.
    /// </summary>
    protected static Guid RequireOperationId(string key)
    {
        if (!Guid.TryParse(key, out var operationId) || operationId == Guid.Empty)
        {
            throw new BadRequestException(ErrorMessages.IdempotencyKeyRequired);
        }

        return operationId;
    }

    /// <summary>A command that created a resource answers 201; its repetition returns the saved answer with 200.</summary>
    protected ActionResult<TResponse> CreatedOrReplayed<TResponse>(string location, TResponse response, bool replayed)
    {
        return replayed ? Ok(response) : Created(location, response);
    }
}
