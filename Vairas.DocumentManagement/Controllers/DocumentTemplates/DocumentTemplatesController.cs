namespace Vairas.DocumentManagement.Controllers.DocumentTemplates;

[Authorize(Policy = AuthorizationPolicies.DocumentEntry), Route("api/v1/schools/{schoolId:guid}/document-templates")]
public sealed class DocumentTemplatesController(IDocumentTemplateService service, IDocumentActorFactory actors)
    : VairasApiBaseController
{
    /// <summary>List school-owned templates and their retained versions.</summary>
    [HttpGet(Name = "listDocumentTemplates")]
    public async Task<ActionResult<TemplateResponse[]>> List(Guid schoolId, CancellationToken ct)
    {
        var actor = await actors.CreateAsync(HttpContext, ct);
        var templates = await service.ListTemplatesAsync(schoolId, actor, ct);
        return Ok(templates.Select(x => x.ToResponse()).ToArray());
    }

    /// <summary>Read one school-owned template.</summary>
    [HttpGet("{templateId:guid}", Name = "getDocumentTemplate")]
    public async Task<ActionResult<TemplateResponse>> Get(Guid schoolId, Guid templateId, CancellationToken ct)
    {
        var actor = await actors.CreateAsync(HttpContext, ct);
        var template = await service.GetTemplateAsync(schoolId, templateId, actor, ct);
        return Ok(template.ToResponse());
    }

    /// <summary>Create a typed template root without an active version.</summary>
    [HttpPost(Name = "createDocumentTemplate"), ProducesResponseType<TemplateResponse>(201)]
    public async Task<ActionResult<TemplateResponse>> Create(
        Guid schoolId,
        CreateTemplateRequest request,
        [FromHeader(Name = ApiConstants.IdempotencyKeyHeader)] string key,
        CancellationToken ct
    )
    {
        var operationId = RequireOperationId(key);
        var actor = await actors.CreateAsync(HttpContext, ct);
        var answer = await service.CreateTemplateAsync(request.ToCommand(schoolId, operationId), actor, ct);
        return CreatedOrReplayed(
            $"/api/v1/schools/{schoolId:D}/document-templates/{answer.Value.TemplateId:D}",
            answer.Value.ToResponse(),
            answer.Replayed
        );
    }

    /// <summary>Rename a template under exact parent revision.</summary>
    [HttpPut("{templateId:guid}", Name = "renameDocumentTemplate")]
    public async Task<ActionResult<TemplateResponse>> Rename(
        Guid schoolId,
        Guid templateId,
        RenameTemplateRequest request,
        [FromHeader(Name = ApiConstants.IdempotencyKeyHeader)] string key,
        CancellationToken ct
    )
    {
        var operationId = RequireOperationId(key);
        var actor = await actors.CreateAsync(HttpContext, ct);
        var answer = await service.RenameTemplateAsync(request.ToCommand(schoolId, templateId, operationId), actor, ct);
        return Ok(answer.Value.ToResponse());
    }

    /// <summary>Add an immutable Draft version from a Clean uploaded DOCX.</summary>
    [
        HttpPost("{templateId:guid}/versions", Name = "addDocumentTemplateVersion"),
        ProducesResponseType<TemplateResponse>(201)
    ]
    public async Task<ActionResult<TemplateResponse>> AddVersion(
        Guid schoolId,
        Guid templateId,
        AddTemplateVersionRequest request,
        [FromHeader(Name = ApiConstants.IdempotencyKeyHeader)] string key,
        CancellationToken ct
    )
    {
        var operationId = RequireOperationId(key);
        var actor = await actors.CreateAsync(HttpContext, ct);
        var answer = await service.AddVersionAsync(request.ToCommand(schoolId, templateId, operationId), actor, ct);
        return CreatedOrReplayed(
            $"/api/v1/schools/{schoolId:D}/document-templates/{templateId:D}",
            answer.Value.ToResponse(),
            answer.Replayed
        );
    }

    /// <summary>Activate an own Draft and archive the previous active template version atomically.</summary>
    [HttpPost("{templateId:guid}/versions/{versionId:guid}/activate", Name = "activateDocumentTemplateVersion")]
    public async Task<ActionResult<TemplateResponse>> Activate(
        Guid schoolId,
        Guid templateId,
        Guid versionId,
        RevisionRequest request,
        [FromHeader(Name = ApiConstants.IdempotencyKeyHeader)] string key,
        CancellationToken ct
    )
    {
        var operationId = RequireOperationId(key);
        var actor = await actors.CreateAsync(HttpContext, ct);
        var command = request.ToTemplateVersionCommand(schoolId, templateId, versionId, operationId);
        var answer = await service.ActivateVersionAsync(command, actor, ct);
        return Ok(answer.Value.ToResponse());
    }

    /// <summary>Archive a Draft or Active version without editing its bytes.</summary>
    [HttpPost("{templateId:guid}/versions/{versionId:guid}/archive", Name = "archiveDocumentTemplateVersion")]
    public async Task<ActionResult<TemplateResponse>> Archive(
        Guid schoolId,
        Guid templateId,
        Guid versionId,
        RevisionRequest request,
        [FromHeader(Name = ApiConstants.IdempotencyKeyHeader)] string key,
        CancellationToken ct
    )
    {
        var operationId = RequireOperationId(key);
        var actor = await actors.CreateAsync(HttpContext, ct);
        var command = request.ToTemplateVersionCommand(schoolId, templateId, versionId, operationId);
        var answer = await service.ArchiveVersionAsync(command, actor, ct);
        return Ok(answer.Value.ToResponse());
    }
}
