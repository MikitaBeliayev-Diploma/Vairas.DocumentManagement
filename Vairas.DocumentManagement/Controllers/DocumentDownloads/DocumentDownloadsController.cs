namespace Vairas.DocumentManagement.Controllers.DocumentDownloads;

[Authorize(Policy = AuthorizationPolicies.DocumentEntry), Route("api/v1")]
public sealed class DocumentDownloadsController(IDocumentDownloadService service, IDocumentActorFactory actors)
    : VairasApiBaseController
{
    /// <summary>Issue a 60-second authenticated service URL for current or explicitly historical bytes.</summary>
    [HttpGet("documents/{documentId:guid}/download", Name = "getDocumentDownload")]
    public async Task<ActionResult<DocumentDownloadResponse>> RequestDownload(
        Guid schoolId,
        Guid documentId,
        Guid? versionId,
        bool historical,
        CancellationToken ct,
        string format = ApiConstants.DefaultDownloadFormat
    )
    {
        var actor = await actors.CreateAsync(HttpContext, ct);
        var command = new RequestDownloadCommand
        {
            SchoolId = schoolId,
            DocumentId = documentId,
            VersionId = versionId,
            Historical = historical,
            Format = format,
        };
        var download = await service.RequestDownloadAsync(command, actor, ct);
        return Ok(download.ToResponse());
    }

    /// <summary>Reauthorize and verify current evidence before delivering private file bytes.</summary>
    [
        HttpGet("document-downloads/{grantId:guid}", Name = "downloadDocumentContent"),
        Produces(MediaTypes.Pdf, MediaTypes.Docx)
    ]
    public async Task<IActionResult> GetContent(Guid schoolId, Guid grantId, CancellationToken ct)
    {
        var actor = await actors.CreateAsync(HttpContext, ct);
        var content = await service.GetContentAsync(schoolId, grantId, actor, ct);
        Response.Headers[ApiConstants.ContentTypeOptionsHeader] = ApiConstants.NoSniff;
        return File(content.Bytes, content.MediaType, content.Name, enableRangeProcessing: false);
    }
}
