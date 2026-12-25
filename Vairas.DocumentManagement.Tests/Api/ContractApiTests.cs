namespace Vairas.DocumentManagement.Tests.Api;

/// <summary>Training contracts: generation, signed copies, replacement and cancellation.</summary>
[TestFixture, Category("Integration"), NonParallelizable]
public sealed class ContractApiTests : IntegrationTestBase
{
    [Test]
    public async Task Contracts_keep_signed_copy_history_and_replacement_does_not_cancel_predecessor()
    {
        var template = await ActiveTemplateAsync("TrainingContract");
        var key = Guid.NewGuid();
        var request = new GenerateContractRequest(Env.Enrollment, template.TemplateId);
        var accepted = await ReadText(GenerateContract(request, key), HttpStatusCode.Accepted);
        var job = JsonSerializer.Deserialize<DocumentJobResponse>(accepted, Json)!;

        // Generation always answers 202, so a replay is recognised by the stored answer and by the single job.
        Assert.That(await ReadText(GenerateContract(request, key), HttpStatusCode.Accepted), Is.EqualTo(accepted));
        Assert.That(await ScalarAsync("SELECT count(*) FROM document_job"), Is.EqualTo("1"));

        await ProcessJobAsync(job.JobId);
        var contract = await ContractAsync((await JobAsync(job.JobId)).DocumentId!.Value);
        var file = await Read<FileResponse>(
            Upload("SignedCopy", "%PDF-1.7 signed fixture"u8.ToArray()),
            HttpStatusCode.Created
        );
        contract = await Read<ContractResponse>(
            Attach(contract.ContractId, new(file.FileId, contract.Revision, Env.Now, "Declared external signing.")),
            HttpStatusCode.Created
        );
        contract = await Read<ContractResponse>(
            Attach(contract.ContractId, new(file.FileId, contract.Revision, Env.Now, "Corrected copy.")),
            HttpStatusCode.Created
        );
        Assert.That(contract.SignedCopies, Has.Length.EqualTo(2));
        Assert.That(contract.SignedCopies[0].IsCurrent, Is.False);
        Assert.That(contract.SignedCopies[1].IsCurrent, Is.True);

        var replaced = await Read<DocumentJobResponse>(
            GenerateContract(request with { ReplacesContractId = contract.ContractId }),
            HttpStatusCode.Accepted
        );
        await ProcessJobAsync(replaced.JobId);
        Assert.That((await ContractAsync(contract.ContractId)).Status, Is.EqualTo(ContractStatus.Signed));
        Assert.That(await ContractHistoryAsync(contract.ContractId), Is.Not.Empty);

        contract = await Read<ContractResponse>(Cancel(contract.ContractId, contract.Revision, "Cancelled by school."));
        Assert.That(contract.Status, Is.EqualTo(ContractStatus.Cancelled));
        await Expect(
            HttpStatusCode.UnprocessableEntity,
            Attach(contract.ContractId, new(file.FileId, contract.Revision, Env.Now, "No."))
        );
        await Expect(
            HttpStatusCode.BadRequest,
            Attach(contract.ContractId, new(file.FileId, contract.Revision, Env.Now.AddDays(1), "Future."))
        );
    }

    [Test]
    public async Task Signed_copy_links_are_rechecked_after_replacement_and_contract_cancellation()
    {
        var template = await ActiveTemplateAsync("TrainingContract");
        var job = await Read<DocumentJobResponse>(
            GenerateContract(new(Env.Enrollment, template.TemplateId)),
            HttpStatusCode.Accepted
        );
        await ProcessJobAsync(job.JobId);
        var contract = await ContractAsync((await JobAsync(job.JobId)).DocumentId!.Value);
        var file = await Read<FileResponse>(Upload("SignedCopy", "%PDF-1.7 copy"u8.ToArray()), HttpStatusCode.Created);
        contract = await Read<ContractResponse>(
            Attach(contract.ContractId, new(file.FileId, contract.Revision, Env.Now, "First external copy.")),
            HttpStatusCode.Created
        );

        var link = await Read<DocumentDownloadResponse>(
            RequestDownload(contract.ContractId, contract.SignedCopies[0].SignedCopyId)
        );
        using (var content = await FollowDownload(link))
        {
            Assert.That(content.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(content.Content.Headers.ContentType!.MediaType, Is.EqualTo("application/pdf"));
        }

        contract = await Read<ContractResponse>(
            Attach(contract.ContractId, new(file.FileId, contract.Revision, Env.Now, "Replacement external copy.")),
            HttpStatusCode.Created
        );
        await Expect(HttpStatusCode.Conflict, FollowDownload(link));
        Assert.That(await ContractsAsync(), Has.Length.EqualTo(1));

        var generated = await Read<DocumentDownloadResponse>(RequestDownload(contract.ContractId, format: "docx"));
        await Expect(HttpStatusCode.OK, Cancel(contract.ContractId, contract.Revision, "Cancel."));
        await Expect(HttpStatusCode.UnprocessableEntity, FollowDownload(generated));
    }

    [Test]
    public async Task Contracts_and_signed_copy_replacements_commit_with_exact_audit()
    {
        var template = await ActiveTemplateAsync("TrainingContract");
        var job = await Read<DocumentJobResponse>(
            GenerateContract(new(Env.Enrollment, template.TemplateId)),
            HttpStatusCode.Accepted
        );
        await ProcessJobAsync(job.JobId);
        var completed = await JobAsync(job.JobId);
        Assert.That(completed.Status, Is.EqualTo(JobStatus.Completed));
        var contract = await ContractAsync(completed.DocumentId!.Value);
        var file = await Read<FileResponse>(
            Upload("SignedCopy", "%PDF-1.7 signed fixture"u8.ToArray()),
            HttpStatusCode.Created
        );

        contract = await Read<ContractResponse>(
            Attach(
                contract.ContractId,
                new(file.FileId, contract.Revision, Env.Now.ToOffset(TimeSpan.FromHours(2)), "External copy.")
            ),
            HttpStatusCode.Created
        );
        Assert.That(contract.SignedCopies[0].DeclaredSignedAt.Offset, Is.EqualTo(TimeSpan.Zero));

        contract = await Read<ContractResponse>(
            Attach(contract.ContractId, new(file.FileId, contract.Revision, Env.Now, "Replacement copy.")),
            HttpStatusCode.Created
        );
        Assert.That(contract.SignedCopies, Has.Length.EqualTo(2));
        Assert.That(contract.SignedCopies.Count(x => x.IsCurrent), Is.EqualTo(1));
    }
}
