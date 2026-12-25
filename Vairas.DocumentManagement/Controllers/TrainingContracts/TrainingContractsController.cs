namespace Vairas.DocumentManagement.Controllers.TrainingContracts;

[Authorize(Policy = AuthorizationPolicies.DocumentEntry), Route("api/v1")]
public sealed class TrainingContractsController(ITrainingContractService service, IDocumentActorFactory actors)
    : VairasApiBaseController
{
    /// <summary>Read a contract and retained signed-copy metadata.</summary>
    [HttpGet("enrollments/{enrollmentId:guid}/contracts", Name = "listEnrollmentContracts")]
    public async Task<ActionResult<ContractResponse[]>> List(Guid schoolId, Guid enrollmentId, CancellationToken ct)
    {
        var actor = await actors.CreateAsync(HttpContext, ct);
        var contracts = await service.ListContractsAsync(schoolId, enrollmentId, actor, ct);
        return Ok(contracts.Select(x => x.ToResponse()).ToArray());
    }

    /// <summary>Read a contract and retained signed-copy metadata.</summary>
    [HttpGet("schools/{schoolId:guid}/contracts/{contractId:guid}", Name = "getTrainingContract")]
    public async Task<ActionResult<ContractResponse>> Get(Guid schoolId, Guid contractId, CancellationToken ct)
    {
        var actor = await actors.CreateAsync(HttpContext, ct);
        var contract = await service.GetContractAsync(schoolId, contractId, actor, ct);
        return Ok(contract.ToResponse());
    }

    /// <summary>Register a Clean external signed PDF, retaining all previous copies.</summary>
    [
        HttpPost(
            "schools/{schoolId:guid}/contracts/{contractId:guid}/signed-copies",
            Name = "attachContractSignedCopy"
        ),
        ProducesResponseType<ContractResponse>(201)
    ]
    public async Task<ActionResult<ContractResponse>> AttachSignedCopy(
        Guid schoolId,
        Guid contractId,
        AttachSignedCopyRequest request,
        [FromHeader(Name = ApiConstants.IdempotencyKeyHeader)] string key,
        CancellationToken ct
    )
    {
        var operationId = RequireOperationId(key);
        var actor = await actors.CreateAsync(HttpContext, ct);
        var answer = await service.AttachSignedCopyAsync(
            request.ToCommand(schoolId, contractId, operationId),
            actor,
            ct
        );
        return CreatedOrReplayed(
            $"/api/v1/schools/{schoolId:D}/contracts/{contractId:D}",
            answer.Value.ToResponse(),
            answer.Replayed
        );
    }

    /// <summary>Cancel a contract with immutable audit and preserved files.</summary>
    [HttpPost("schools/{schoolId:guid}/contracts/{contractId:guid}/cancel", Name = "cancelTrainingContract")]
    public async Task<ActionResult<ContractResponse>> Cancel(
        Guid schoolId,
        Guid contractId,
        RevisionRequest request,
        [FromHeader(Name = ApiConstants.IdempotencyKeyHeader)] string key,
        CancellationToken ct
    )
    {
        var operationId = RequireOperationId(key);
        var actor = await actors.CreateAsync(HttpContext, ct);
        var command = request.ToCancelContractCommand(schoolId, contractId, operationId);
        var answer = await service.CancelContractAsync(command, actor, ct);
        return Ok(answer.Value.ToResponse());
    }

    /// <summary>Read scoped contract lifecycle history.</summary>
    [HttpGet("schools/{schoolId:guid}/contracts/{contractId:guid}/history", Name = "getTrainingContractHistory")]
    public async Task<ActionResult<HistoryResponse[]>> GetHistory(Guid schoolId, Guid contractId, CancellationToken ct)
    {
        var actor = await actors.CreateAsync(HttpContext, ct);
        var history = await service.GetHistoryAsync(schoolId, contractId, actor, ct);
        return Ok(history.Select(x => x.ToResponse()).ToArray());
    }
}
