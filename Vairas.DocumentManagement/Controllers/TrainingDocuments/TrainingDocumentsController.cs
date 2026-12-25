namespace Vairas.DocumentManagement.Controllers.TrainingDocuments;

[Authorize(Policy = AuthorizationPolicies.DocumentEntry), Route("api/v1")]
public sealed class TrainingDocumentsController(
    ITrainingDocumentService service,
    IDocumentPublicationService publications,
    IDocumentActorFactory actors
) : VairasApiBaseController
{
    /// <summary>List documents within one currently authorized enrollment.</summary>
    [HttpGet("enrollments/{enrollmentId:guid}/documents", Name = "listEnrollmentDocuments")]
    public async Task<ActionResult<DocumentResponse[]>> List(Guid schoolId, Guid enrollmentId, CancellationToken ct)
    {
        var actor = await actors.CreateAsync(HttpContext, ct);
        var documents = await service.ListDocumentsAsync(schoolId, enrollmentId, actor, ct);
        return Ok(documents.Select(x => x.ToResponse()).ToArray());
    }

    /// <summary>Read visible document versions and the explicit current selection.</summary>
    [HttpGet("documents/{documentId:guid}", Name = "getTrainingDocument")]
    public async Task<ActionResult<DocumentResponse>> Get(Guid schoolId, Guid documentId, CancellationToken ct)
    {
        var actor = await actors.CreateAsync(HttpContext, ct);
        var document = await service.GetDocumentAsync(schoolId, documentId, actor, ct);
        return Ok(document.ToResponse());
    }

    /// <summary>Record administrator review of a Prepared version.</summary>
    [HttpPost("documents/{documentId:guid}/versions/{versionId:guid}/review", Name = "reviewTrainingDocument")]
    public async Task<ActionResult<DocumentResponse>> Review(
        Guid schoolId,
        Guid documentId,
        Guid versionId,
        VersionCommandRequest request,
        [FromHeader(Name = ApiConstants.IdempotencyKeyHeader)] string key,
        CancellationToken ct
    )
    {
        var operationId = RequireOperationId(key);
        var actor = await actors.CreateAsync(HttpContext, ct);
        var command = request.ToCommand(schoolId, documentId, versionId, operationId);
        var answer = await service.ReviewVersionAsync(command, actor, ct);
        return Ok(answer.Value.ToResponse());
    }

    /// <summary>Publish as explicit Review-only or request a durable Learning Ready decision.</summary>
    [
        HttpPost("documents/{documentId:guid}/versions/{versionId:guid}/publish", Name = "publishTrainingDocument"),
        ProducesResponseType<DocumentResponse>(202)
    ]
    public async Task<ActionResult<DocumentResponse>> Publish(
        Guid schoolId,
        Guid documentId,
        Guid versionId,
        PublishRequest request,
        [FromHeader(Name = ApiConstants.IdempotencyKeyHeader)] string key,
        CancellationToken ct
    )
    {
        var operationId = RequireOperationId(key);
        var actor = await actors.CreateAsync(HttpContext, ct);
        var command = request.ToCommand(schoolId, documentId, versionId, operationId);
        var answer = await publications.PublishVersionAsync(command, actor, ct);
        var response = answer.Value.ToResponse();
        // A Ready publication waits for the decision of Learning Tracking; the document shows when it is made.
        return request.Mode == PublicationModes.Ready
            ? Accepted($"/api/v1/documents/{documentId:D}?schoolId={schoolId:D}", response)
            : Ok(response);
    }

    /// <summary>Withdraw a version without deleting historical bytes.</summary>
    [HttpPost("documents/{documentId:guid}/versions/{versionId:guid}/withdraw", Name = "withdrawTrainingDocument")]
    public async Task<ActionResult<DocumentResponse>> Withdraw(
        Guid schoolId,
        Guid documentId,
        Guid versionId,
        VersionCommandRequest request,
        [FromHeader(Name = ApiConstants.IdempotencyKeyHeader)] string key,
        CancellationToken ct
    )
    {
        var operationId = RequireOperationId(key);
        var actor = await actors.CreateAsync(HttpContext, ct);
        var command = request.ToCommand(schoolId, documentId, versionId, operationId);
        var answer = await service.WithdrawVersionAsync(command, actor, ct);
        return Ok(answer.Value.ToResponse());
    }

    /// <summary>Select an eligible existing publication after current owner checks.</summary>
    [HttpPost("documents/{documentId:guid}/versions/{versionId:guid}/select", Name = "selectTrainingDocument")]
    public async Task<ActionResult<DocumentResponse>> Select(
        Guid schoolId,
        Guid documentId,
        Guid versionId,
        VersionCommandRequest request,
        [FromHeader(Name = ApiConstants.IdempotencyKeyHeader)] string key,
        CancellationToken ct
    )
    {
        var operationId = RequireOperationId(key);
        var actor = await actors.CreateAsync(HttpContext, ct);
        var command = request.ToCommand(schoolId, documentId, versionId, operationId);
        var answer = await service.SelectVersionAsync(command, actor, ct);
        return Ok(answer.Value.ToResponse());
    }

    /// <summary>Clear an explicit current selection without choosing an older fallback.</summary>
    [HttpPost("documents/{documentId:guid}/versions/{versionId:guid}/clear", Name = "clearTrainingDocument")]
    public async Task<ActionResult<DocumentResponse>> Clear(
        Guid schoolId,
        Guid documentId,
        Guid versionId,
        VersionCommandRequest request,
        [FromHeader(Name = ApiConstants.IdempotencyKeyHeader)] string key,
        CancellationToken ct
    )
    {
        var operationId = RequireOperationId(key);
        var actor = await actors.CreateAsync(HttpContext, ct);
        var command = request.ToCommand(schoolId, documentId, versionId, operationId);
        var answer = await service.ClearCurrentVersionAsync(command, actor, ct);
        return Ok(answer.Value.ToResponse());
    }

    /// <summary>Read scoped document lifecycle history.</summary>
    [HttpGet("documents/{documentId:guid}/history", Name = "getTrainingDocumentHistory")]
    public async Task<ActionResult<HistoryResponse[]>> GetHistory(Guid schoolId, Guid documentId, CancellationToken ct)
    {
        var actor = await actors.CreateAsync(HttpContext, ct);
        var history = await service.GetHistoryAsync(schoolId, documentId, actor, ct);
        return Ok(history.Select(x => x.ToResponse()).ToArray());
    }
}
