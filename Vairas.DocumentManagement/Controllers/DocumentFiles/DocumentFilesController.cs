namespace Vairas.DocumentManagement.Controllers.DocumentFiles;

[Authorize(Policy = AuthorizationPolicies.DocumentEntry), Route("api/v1/schools/{schoolId:guid}/document-files")]
public sealed class DocumentFilesController(
    IDocumentFileService service,
    IDocumentActorFactory actors,
    DocumentOptions options
) : VairasApiBaseController
{
    private const int BufferBytes = 65536;

    /// <summary>Upload a DOCX Template or PDF SignedCopy; Pending scans cannot be referenced.</summary>
    [
        HttpPost(Name = "uploadDocumentFile"),
        RequestSizeLimit(ApiConstants.MaxUploadRequestBytes),
        ProducesResponseType<FileResponse>(201)
    ]
    public async Task<ActionResult<FileResponse>> Upload(
        Guid schoolId,
        [FromQuery] string purpose,
        [FromForm] IFormFile file,
        [FromHeader(Name = ApiConstants.IdempotencyKeyHeader)] string key,
        CancellationToken ct
    )
    {
        var operationId = RequireOperationId(key);
        var actor = await actors.CreateAsync(HttpContext, ct);
        var command = new UploadFileCommand
        {
            SchoolId = schoolId,
            OperationId = operationId,
            Purpose = purpose,
            Content = await ReadContentAsync(file, ct),
        };
        var answer = await service.UploadFileAsync(command, actor, ct);
        return CreatedOrReplayed(
            $"/api/v1/schools/{schoolId:D}/document-files/{answer.Value.FileId:D}",
            answer.Value.ToResponse(),
            answer.Replayed
        );
    }

    /// <summary>Read an uploaded file's scan receipt without exposing Blob keys.</summary>
    [HttpGet("{fileId:guid}", Name = "getDocumentFileStatus")]
    public async Task<ActionResult<FileResponse>> GetStatus(Guid schoolId, Guid fileId, CancellationToken ct)
    {
        var actor = await actors.CreateAsync(HttpContext, ct);
        var file = await service.GetFileAsync(schoolId, fileId, actor, ct);
        return Ok(file.ToResponse());
    }

    /// <summary>
    /// Reads the uploaded file into memory. The declared length is checked first, and the bytes are counted while
    /// they are read, because the declared length is only what the client claims.
    /// </summary>
    private async Task<byte[]> ReadContentAsync(IFormFile file, CancellationToken ct)
    {
        if (file.Length is <= 0 || file.Length > options.MaxUploadBytes)
        {
            throw new BadRequestException(ErrorMessages.UploadSizeNotValid);
        }

        using var content = new MemoryStream();
        await using var input = file.OpenReadStream();
        var buffer = new byte[BufferBytes];
        int count;
        while ((count = await input.ReadAsync(buffer, ct)) > 0)
        {
            if (content.Length + count > options.MaxUploadBytes)
            {
                throw new BadRequestException(ErrorMessages.UploadSizeNotValid);
            }

            await content.WriteAsync(buffer.AsMemory(0, count), ct);
        }

        return content.ToArray();
    }
}
