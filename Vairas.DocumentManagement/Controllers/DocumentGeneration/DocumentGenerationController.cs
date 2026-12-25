namespace Vairas.DocumentManagement.Controllers.DocumentGeneration;

[Authorize(Policy = AuthorizationPolicies.DocumentEntry), Route("api/v1")]
public sealed class DocumentGenerationController(IDocumentGenerationService service, IDocumentActorFactory actors)
    : VairasApiBaseController
{
    /// <summary>Generate an immutable contract asynchronously from current authorized owner projections.</summary>
    [
        HttpPost("schools/{schoolId:guid}/contracts", Name = "generateTrainingContract"),
        ProducesResponseType<DocumentJobResponse>(202)
    ]
    public async Task<ActionResult<DocumentJobResponse>> GenerateContract(
        Guid schoolId,
        GenerateContractRequest request,
        [FromHeader(Name = ApiConstants.IdempotencyKeyHeader)] string key,
        CancellationToken ct
    )
    {
        var operationId = RequireOperationId(key);
        var actor = await actors.CreateAsync(HttpContext, ct);
        var answer = await service.RequestContractAsync(request.ToCommand(schoolId, operationId), actor, ct);
        return AcceptedJob(schoolId, answer.Value);
    }

    /// <summary>Generate a PracticalJournal Prepared version from exact Learning evidence.</summary>
    [
        HttpPost("enrollments/{enrollmentId:guid}/journals", Name = "generatePracticalJournal"),
        ProducesResponseType<DocumentJobResponse>(202)
    ]
    public async Task<ActionResult<DocumentJobResponse>> GenerateJournal(
        Guid schoolId,
        Guid enrollmentId,
        GenerateTrainingDocumentRequest request,
        [FromHeader(Name = ApiConstants.IdempotencyKeyHeader)] string key,
        CancellationToken ct
    )
    {
        var operationId = RequireOperationId(key);
        var actor = await actors.CreateAsync(HttpContext, ct);
        var command = request.ToCommand(schoolId, enrollmentId, DocumentKind.PracticalJournal, operationId);
        var answer = await service.RequestTrainingDocumentAsync(command, actor, ct);
        return AcceptedJob(schoolId, answer.Value);
    }

    /// <summary>Prepare an internal CompletionReport for explicit human review and publication.</summary>
    [
        HttpPost("enrollments/{enrollmentId:guid}/completion-reports", Name = "generateCompletionReport"),
        ProducesResponseType<DocumentJobResponse>(202)
    ]
    public async Task<ActionResult<DocumentJobResponse>> GenerateCompletionReport(
        Guid schoolId,
        Guid enrollmentId,
        GenerateTrainingDocumentRequest request,
        [FromHeader(Name = ApiConstants.IdempotencyKeyHeader)] string key,
        CancellationToken ct
    )
    {
        var operationId = RequireOperationId(key);
        var actor = await actors.CreateAsync(HttpContext, ct);
        var command = request.ToCommand(schoolId, enrollmentId, DocumentKind.CompletionReport, operationId);
        var answer = await service.RequestTrainingDocumentAsync(command, actor, ct);
        return AcceptedJob(schoolId, answer.Value);
    }

    /// <summary>Read durable generation progress separately from document readiness.</summary>
    [HttpGet("document-jobs/{jobId:guid}", Name = "getDocumentJob")]
    public async Task<ActionResult<DocumentJobResponse>> GetJob(Guid schoolId, Guid jobId, CancellationToken ct)
    {
        var actor = await actors.CreateAsync(HttpContext, ct);
        var job = await service.GetJobAsync(schoolId, jobId, actor, ct);
        return Ok(job.ToResponse());
    }

    /// <summary>Generation goes on after the answer; the Location header says where to follow it.</summary>
    private AcceptedResult AcceptedJob(Guid schoolId, DocumentJobDto job)
    {
        return Accepted($"/api/v1/document-jobs/{job.JobId:D}?schoolId={schoolId:D}", job.ToResponse());
    }
}
