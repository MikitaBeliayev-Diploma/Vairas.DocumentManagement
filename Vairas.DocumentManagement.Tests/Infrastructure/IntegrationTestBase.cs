namespace Vairas.DocumentManagement.Tests.Infrastructure;

/// <summary>
/// An integration test calls the API over HTTP against the shared PostgreSQL database. Every test starts from
/// empty tables, neighbour services that agree to everything and a new school with a new administrator and one
/// enrollment. Background work is run step by step, as the worker runs it.
/// </summary>
public abstract class IntegrationTestBase
{
    protected static readonly JsonSerializerOptions Json = StoredJson.Options;

    protected TestEnvironment Env { get; private set; } = null!;

    protected string Templates
    {
        get { return $"/api/v1/schools/{Env.School}/document-templates"; }
    }

    /// <summary>The query that names the school on the routes that have no school in the path.</summary>
    protected string Scope
    {
        get { return $"?schoolId={Env.School}"; }
    }

    [OneTimeSetUp]
    public async Task Start()
    {
        Env = await SharedTestEnvironment.GetAsync();
    }

    [SetUp]
    public Task Reset()
    {
        return Env.ResetAsync();
    }

    [TearDown]
    public void ShowServerLog()
    {
        Env.ServerLog.WriteIfTestFailed();
    }

    protected async Task<HttpResponseMessage> Send(
        HttpMethod method,
        string path,
        object? body = null,
        Guid? key = null,
        string? token = null
    )
    {
        using var request = new HttpRequestMessage(method, path);
        if (body is HttpContent content)
        {
            request.Content = content;
        }
        else if (body is not null)
        {
            request.Content = JsonContent.Create(body, options: Json);
        }

        if (key is not null)
        {
            request.Headers.Add("Idempotency-Key", key.Value.ToString("D"));
        }

        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        request.Headers.Add("X-Correlation-ID", "integration-document");
        return await Env.Client.SendAsync(request);
    }

    /// <summary>Sends a request without any token.</summary>
    protected async Task<HttpResponseMessage> SendAnonymous(HttpMethod method, string path)
    {
        using var client = Env.Factory.CreateClient(
            new WebApplicationFactoryClientOptions { BaseAddress = new Uri(TestApiFactory.PublicOrigin) }
        );
        using var request = new HttpRequestMessage(method, path);
        return await client.SendAsync(request);
    }

    /// <summary>Sends a command with a new idempotency key unless the test gives one.</summary>
    protected Task<HttpResponseMessage> Command(
        HttpMethod method,
        string path,
        object body,
        Guid? key = null,
        string? token = null
    )
    {
        return Send(method, path, body, key ?? Guid.NewGuid(), token);
    }

    /// <summary>Checks the status of the response and returns its body.</summary>
    protected static async Task<string> ReadText(
        Task<HttpResponseMessage> request,
        HttpStatusCode expected = HttpStatusCode.OK
    )
    {
        using var response = await request;
        var text = await response.Content.ReadAsStringAsync();
        Assert.That(response.StatusCode, Is.EqualTo(expected), text);
        return text;
    }

    protected static async Task<T> Read<T>(
        Task<HttpResponseMessage> request,
        HttpStatusCode expected = HttpStatusCode.OK
    )
    {
        return JsonSerializer.Deserialize<T>(await ReadText(request, expected), Json)!;
    }

    protected static async Task Expect(HttpStatusCode expected, Task<HttpResponseMessage> request)
    {
        await ReadText(request, expected);
    }

    /// <summary>Checks the status of a refused request and returns the code of the problem.</summary>
    protected static async Task<string?> ProblemCode(HttpStatusCode expected, Task<HttpResponseMessage> request)
    {
        using var problem = JsonDocument.Parse(await ReadText(request, expected));
        return problem.RootElement.GetProperty("code").GetString();
    }

    protected Task<HttpResponseMessage> CreateTemplate(string kind, string name, Guid? key = null, string? token = null)
    {
        return Command(HttpMethod.Post, Templates, new CreateTemplateRequest(kind, name), key, token);
    }

    protected Task<HttpResponseMessage> RenameTemplate(Guid template, string name, long revision, Guid? key = null)
    {
        return Command(HttpMethod.Put, $"{Templates}/{template}", new RenameTemplateRequest(name, revision), key);
    }

    protected Task<HttpResponseMessage> Upload(string purpose, byte[] bytes, Guid? key = null)
    {
        var form = new MultipartFormDataContent { { new ByteArrayContent(bytes), "file", "upload.bin" } };
        return Send(
            HttpMethod.Post,
            $"/api/v1/schools/{Env.School}/document-files?purpose={purpose}",
            form,
            key ?? Guid.NewGuid()
        );
    }

    protected Task<HttpResponseMessage> AddVersion(Guid template, Guid file, long revision, Guid? key = null)
    {
        return Command(
            HttpMethod.Post,
            $"{Templates}/{template}/versions",
            new AddTemplateVersionRequest(file, revision),
            key
        );
    }

    protected Task<HttpResponseMessage> Activate(
        Guid template,
        Guid version,
        long revision,
        string reason,
        Guid? key = null
    )
    {
        return Command(
            HttpMethod.Post,
            $"{Templates}/{template}/versions/{version}/activate",
            new RevisionRequest(revision, reason),
            key
        );
    }

    protected Task<HttpResponseMessage> Archive(
        Guid template,
        Guid version,
        long revision,
        string reason,
        Guid? key = null
    )
    {
        return Command(
            HttpMethod.Post,
            $"{Templates}/{template}/versions/{version}/archive",
            new RevisionRequest(revision, reason),
            key
        );
    }

    protected Task<HttpResponseMessage> GenerateContract(GenerateContractRequest request, Guid? key = null)
    {
        return Command(HttpMethod.Post, $"/api/v1/schools/{Env.School}/contracts", request, key);
    }

    /// <summary>Asks for a practical journal or a completion report of the enrollment of the test.</summary>
    protected Task<HttpResponseMessage> Generate(string kind, GenerateTrainingDocumentRequest request, Guid? key = null)
    {
        var route = kind == "PracticalJournal" ? "journals" : "completion-reports";
        return Command(HttpMethod.Post, $"/api/v1/enrollments/{Env.Enrollment}/{route}{Scope}", request, key);
    }

    protected Task<HttpResponseMessage> Attach(Guid contract, AttachSignedCopyRequest request, Guid? key = null)
    {
        return Command(
            HttpMethod.Post,
            $"/api/v1/schools/{Env.School}/contracts/{contract}/signed-copies",
            request,
            key
        );
    }

    protected Task<HttpResponseMessage> Cancel(Guid contract, long revision, string reason, Guid? key = null)
    {
        return Command(
            HttpMethod.Post,
            $"/api/v1/schools/{Env.School}/contracts/{contract}/cancel",
            new RevisionRequest(revision, reason),
            key
        );
    }

    /// <summary>Sends one of the version commands: review, withdraw, select or clear.</summary>
    protected Task<HttpResponseMessage> ChangeVersion(
        string action,
        Guid document,
        Guid version,
        VersionCommandRequest request,
        Guid? key = null
    )
    {
        return Command(
            HttpMethod.Post,
            $"/api/v1/documents/{document}/versions/{version}/{action}{Scope}",
            request,
            key
        );
    }

    protected Task<HttpResponseMessage> Publish(Guid document, Guid version, PublishRequest request, Guid? key = null)
    {
        return Command(
            HttpMethod.Post,
            $"/api/v1/documents/{document}/versions/{version}/publish{Scope}",
            request,
            key
        );
    }

    /// <summary>Asks for a download link of a document or a contract.</summary>
    protected Task<HttpResponseMessage> RequestDownload(
        Guid document,
        Guid? version = null,
        bool historical = false,
        string format = "pdf",
        Guid? school = null
    )
    {
        var query = $"?schoolId={school ?? Env.School}&format={format}&historical={(historical ? "true" : "false")}";
        if (version is not null)
        {
            query += $"&versionId={version}";
        }

        return Send(HttpMethod.Get, $"/api/v1/documents/{document}/download{query}");
    }

    /// <summary>Follows a download link. The identifier of the grant is the last segment of its path.</summary>
    protected Task<HttpResponseMessage> FollowDownload(DocumentDownloadResponse link, string? token = null)
    {
        return Send(HttpMethod.Get, link.DownloadUrl, token: token);
    }

    protected Task<TemplateResponse[]> TemplatesAsync()
    {
        return Read<TemplateResponse[]>(Send(HttpMethod.Get, Templates));
    }

    protected Task<TemplateResponse> TemplateAsync(Guid template)
    {
        return Read<TemplateResponse>(Send(HttpMethod.Get, $"{Templates}/{template}"));
    }

    protected Task<FileResponse> FileAsync(Guid file)
    {
        return Read<FileResponse>(Send(HttpMethod.Get, $"/api/v1/schools/{Env.School}/document-files/{file}"));
    }

    protected Task<DocumentJobResponse> JobAsync(Guid job)
    {
        return Read<DocumentJobResponse>(Send(HttpMethod.Get, $"/api/v1/document-jobs/{job}{Scope}"));
    }

    protected Task<ContractResponse> ContractAsync(Guid contract)
    {
        return Read<ContractResponse>(Send(HttpMethod.Get, $"/api/v1/schools/{Env.School}/contracts/{contract}"));
    }

    protected Task<ContractResponse[]> ContractsAsync()
    {
        return Read<ContractResponse[]>(Send(HttpMethod.Get, $"/api/v1/enrollments/{Env.Enrollment}/contracts{Scope}"));
    }

    protected Task<HttpResponseMessage> GetDocument(Guid document, Guid? school = null)
    {
        return Send(HttpMethod.Get, $"/api/v1/documents/{document}?schoolId={school ?? Env.School}");
    }

    protected Task<DocumentResponse> DocumentAsync(Guid document)
    {
        return Read<DocumentResponse>(GetDocument(document));
    }

    protected Task<DocumentResponse[]> DocumentsAsync()
    {
        return Read<DocumentResponse[]>(Send(HttpMethod.Get, $"/api/v1/enrollments/{Env.Enrollment}/documents{Scope}"));
    }

    protected Task<HistoryResponse[]> HistoryAsync(Guid document)
    {
        return Read<HistoryResponse[]>(Send(HttpMethod.Get, $"/api/v1/documents/{document}/history{Scope}"));
    }

    protected Task<HistoryResponse[]> ContractHistoryAsync(Guid contract)
    {
        return Read<HistoryResponse[]>(
            Send(HttpMethod.Get, $"/api/v1/schools/{Env.School}/contracts/{contract}/history")
        );
    }

    /// <summary>A template of the kind with one uploaded version, activated.</summary>
    protected async Task<TemplateResponse> ActiveTemplateAsync(string kind = "PracticalJournal")
    {
        var template = await Read<TemplateResponse>(CreateTemplate(kind, "Template " + kind), HttpStatusCode.Created);
        var file = await Read<FileResponse>(
            Upload("Template", "DOCX template fixture"u8.ToArray()),
            HttpStatusCode.Created
        );
        template = await Read<TemplateResponse>(
            AddVersion(template.TemplateId, file.FileId, template.Revision),
            HttpStatusCode.Created
        );
        return await Read<TemplateResponse>(
            Activate(
                template.TemplateId,
                template.Versions[0].TemplateVersionId,
                template.Revision,
                "Activate fixture."
            )
        );
    }

    /// <summary>
    /// Generates a journal or a report from the evidence Learning Tracking has now and returns the document with
    /// its new prepared version. Without <paramref name="template"/> a new active template of the kind is made.
    /// </summary>
    protected async Task<DocumentResponse> PreparedDocumentAsync(
        string kind = "PracticalJournal",
        Guid? template = null
    )
    {
        Env.Dependencies.Evidence = Env.Dependencies.Evidence with { Kind = kind };
        if (template is null)
        {
            await ActiveTemplateAsync(kind);
        }

        var accepted = await Read<DocumentJobResponse>(
            Generate(kind, new(Env.Dependencies.Evidence.SourceSnapshotVersion, template)),
            HttpStatusCode.Accepted
        );
        await ProcessJobAsync(accepted.JobId);
        var job = await JobAsync(accepted.JobId);
        Assert.That(job.Status, Is.EqualTo(JobStatus.Completed));
        return await DocumentAsync(job.DocumentId!.Value);
    }

    /// <summary>Records the review of the newest version of the document.</summary>
    protected Task<DocumentResponse> ReviewAsync(DocumentResponse document)
    {
        var version = document.Versions[^1];
        return Read<DocumentResponse>(
            ChangeVersion(
                "review",
                document.DocumentId,
                version.DocumentVersionId,
                new(document.Revision, version.Revision, "Checked fixture.")
            )
        );
    }

    /// <summary>
    /// Publishes the newest version of the document. A Ready publication also runs the worker step that asks
    /// Learning Tracking for its decision.
    /// </summary>
    protected async Task<DocumentResponse> PublishAsync(DocumentResponse document, string mode = "Ready")
    {
        var operation = Guid.NewGuid();
        var version = document.Versions[^1];
        await Expect(
            mode == "Ready" ? HttpStatusCode.Accepted : HttpStatusCode.OK,
            Publish(
                document.DocumentId,
                version.DocumentVersionId,
                new(document.Revision, version.Revision, mode, "Human reviewed fixture."),
                operation
            )
        );
        if (mode == "Ready")
        {
            await ProcessPublicationAsync(operation);
        }

        return await DocumentAsync(document.DocumentId);
    }

    /// <summary>Runs one generation attempt, as the background worker does for a due job.</summary>
    protected Task ProcessJobAsync(Guid job)
    {
        return RunWorkerStepAsync<IGenerationJobProcessor>(service => service.ProcessAsync(Env.School, job, default));
    }

    /// <summary>Runs one attempt to finish a Ready publication, as the background worker does.</summary>
    protected Task ProcessPublicationAsync(Guid operation)
    {
        return RunWorkerStepAsync<IDocumentPublicationService>(service =>
            service.ProcessPublicationAsync(Env.School, operation, default)
        );
    }

    /// <summary>Compares the stored evidence revision of the enrollment with Learning Tracking, as the worker does.</summary>
    protected Task ReconcileAsync()
    {
        return RunWorkerStepAsync<IEvidenceInvalidationService>(service =>
            service.ReconcileAsync(Env.School, Env.Enrollment, default)
        );
    }

    /// <summary>Scans one pending file, as the background worker does.</summary>
    protected Task ScanFileAsync(Guid file)
    {
        return RunWorkerStepAsync<IFileContentService>(service => service.ScanAsync(Env.School, file, default));
    }

    /// <summary>Handles one message of a neighbour service, as the inbox worker does after decoding it.</summary>
    protected Task ConsumeAsync(SourceEvent message)
    {
        return RunWorkerStepAsync<IEvidenceInvalidationService>(service => service.ConsumeAsync(message, default));
    }

    /// <summary>The first column of the rows a query returns, read as the owner of the schema.</summary>
    protected Task<List<string?>> ColumnAsync(string sql)
    {
        return TestDatabase.ColumnAsync(Env.Database.OwnerConnection, sql);
    }

    protected Task<string> ScalarAsync(string sql)
    {
        return TestDatabase.ScalarAsync(Env.Database.OwnerConnection, sql);
    }

    /// <summary>Runs one step of background work in a scope of its own, as the workers do.</summary>
    private async Task RunWorkerStepAsync<TService>(Func<TService, Task> step)
        where TService : notnull
    {
        await using var scope = Env.Factory.Services.CreateAsyncScope();
        await step(scope.ServiceProvider.GetRequiredService<TService>());
    }
}
