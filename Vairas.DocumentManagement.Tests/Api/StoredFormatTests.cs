namespace Vairas.DocumentManagement.Tests.Api;

/// <summary>
/// What the service stores and later compares or returns byte for byte: the digest of a command, the saved answer
/// of a command, the words of the audit trail, the frozen basis of a rendered document, the question sent to
/// Learning Tracking and the fingerprint of a handled message. A deployed database holds these values, so their
/// form must not change. Every expected value is written out here and does not use the code of the service.
/// </summary>
[TestFixture, Category("Integration"), NonParallelizable]
public sealed class StoredFormatTests : IntegrationTestBase
{
    [Test]
    public async Task Template_commands_keep_the_form_of_their_stored_digests_answers_and_audit()
    {
        var create = Guid.NewGuid();
        var template = await Read<TemplateResponse>(
            CreateTemplate("PracticalJournal", "Pinned", create),
            HttpStatusCode.Created
        );
        var target = $"\"{template.TemplateId}\"";
        Assert.That(
            await DigestAsync(create),
            Is.EqualTo(Sha256(Canonical("CreateTemplate", "null", """{"kind":"PracticalJournal","name":"Pinned"}""")))
        );
        Assert.That(
            await StoredAnswerAsync(create),
            Is.EqualTo(
                $$$"""{"templateId":"{{{template.TemplateId}}}","schoolId":"{{{Env.School}}}","kind":"PracticalJournal","name":"Pinned","activeVersionId":null,"revision":1,"versions":[]}"""
            )
        );

        var rename = Guid.NewGuid();
        await Expect(HttpStatusCode.OK, RenameTemplate(template.TemplateId, "Renamed", 1, rename));
        Assert.That(
            await DigestAsync(rename),
            Is.EqualTo(Sha256(Canonical("RenameTemplate", target, """{"name":"Renamed","expectedRevision":1}""")))
        );

        var upload = Guid.NewGuid();
        var bytes = "DOCX template fixture"u8.ToArray();
        var sha = Convert.ToHexStringLower(SHA256.HashData(bytes));
        var file = await Read<FileResponse>(Upload("Template", bytes, upload), HttpStatusCode.Created);
        Assert.That(
            await DigestAsync(upload),
            Is.EqualTo(Sha256(Canonical("UploadFile", "null", $$$"""{"purpose":"Template","digest":"{{{sha}}}"}""")))
        );
        Assert.That(
            await StoredAnswerAsync(upload),
            Is.EqualTo(
                $$$"""{"fileId":"{{{file.FileId}}}","scanStatus":"Clean","sha256":"{{{sha}}}","byteLength":{{{bytes.Length}}}}"""
            )
        );

        var add = Guid.NewGuid();
        template = await Read<TemplateResponse>(
            AddVersion(template.TemplateId, file.FileId, 2, add),
            HttpStatusCode.Created
        );
        var version = template.Versions[0].TemplateVersionId;
        Assert.That(
            await DigestAsync(add),
            Is.EqualTo(
                Sha256(
                    Canonical(
                        "AddTemplateVersion",
                        target,
                        $$$"""{"fileId":"{{{file.FileId}}}","expectedRevision":2}"""
                    )
                )
            )
        );
        Assert.That(
            await StoredAnswerAsync(add),
            Is.EqualTo(
                $$$"""{"templateId":"{{{template.TemplateId}}}","schoolId":"{{{Env.School}}}","kind":"PracticalJournal","name":"Renamed","activeVersionId":null,"revision":3,"versions":[{"templateVersionId":"{{{version}}}","versionNo":1,"status":"Draft","fileId":"{{{file.FileId}}}"}]}"""
            )
        );

        var activate = Guid.NewGuid();
        await Expect(HttpStatusCode.OK, Activate(template.TemplateId, version, 3, "Use it.", activate));
        Assert.That(
            await DigestAsync(activate),
            Is.EqualTo(
                Sha256(
                    Canonical(
                        "Template:activate",
                        target,
                        $$$"""{"version":"{{{version}}}","request":{"expectedRevision":3,"reason":"Use it."}}"""
                    )
                )
            )
        );

        var archive = Guid.NewGuid();
        await Expect(HttpStatusCode.OK, Archive(template.TemplateId, version, 4, "Retire it.", archive));
        Assert.That(
            await DigestAsync(archive),
            Is.EqualTo(
                Sha256(
                    Canonical(
                        "Template:archive",
                        target,
                        $$$"""{"version":"{{{version}}}","request":{"expectedRevision":4,"reason":"Retire it."}}"""
                    )
                )
            )
        );

        Assert.That(
            await ColumnAsync(
                "SELECT operation||'/'||status||'/'||outcome_code FROM operation_receipt ORDER BY operation"
            ),
            Is.EqualTo(
                new[]
                {
                    "AddTemplateVersion/Succeeded/APPLIED",
                    "CreateTemplate/Succeeded/APPLIED",
                    "RenameTemplate/Succeeded/APPLIED",
                    "Template:activate/Succeeded/APPLIED",
                    "Template:archive/Succeeded/APPLIED",
                    "UploadFile/Succeeded/APPLIED",
                }
            )
        );
        Assert.That(
            await ColumnAsync(
                "SELECT action||'/'||coalesce(from_state,'-')||'/'||to_state||'/'||reason FROM state_event ORDER BY sequence_no"
            ),
            Is.EqualTo(
                new[]
                {
                    "Created/-/NoActiveVersion/Template created.",
                    "Renamed/-/NoActiveVersion/Template renamed.",
                    "VersionAdded/-/NoActiveVersion/Immutable template version uploaded.",
                    "VersionActivated/-/Active/Use it.",
                    "VersionArchived/-/NoActiveVersion/Retire it.",
                }
            )
        );
    }

    [Test]
    public async Task Contract_commands_keep_the_form_of_their_stored_digests_answers_basis_and_audit()
    {
        var template = await ActiveTemplateAsync("TrainingContract");
        var enrollment = $"\"{Env.Enrollment}\"";
        var generate = Guid.NewGuid();
        await Expect(HttpStatusCode.Accepted, GenerateContract(new(Env.Enrollment, template.TemplateId), generate));
        Assert.That(
            await DigestAsync(generate),
            Is.EqualTo(
                Sha256(
                    Canonical(
                        "GenerateContract",
                        enrollment,
                        $$$"""{"enrollmentId":"{{{Env.Enrollment}}}","templateId":"{{{template.TemplateId}}}","replacesContractId":null}"""
                    )
                )
            )
        );
        Assert.That(
            await StoredAnswerAsync(generate),
            Is.EqualTo(
                $$$"""{"jobId":"{{{generate}}}","status":"Pending","documentId":null,"ready":false,"missingItems":[],"sourceSnapshotVersion":"","documentState":null,"errorCode":null}"""
            )
        );
        Assert.That(await ReceiptAsync(generate), Is.EqualTo("GenerateContract/Pending/"));

        await ProcessJobAsync(generate);
        Assert.That(await ReceiptAsync(generate), Is.EqualTo("GenerateContract/Succeeded/GENERATED"));
        var contract = await ContractAsync((await JobAsync(generate)).DocumentId!.Value);
        var target = $"\"{contract.ContractId}\"";
        Assert.That(
            await StoredFileAsync(
                $"SELECT f.storage_key FROM training_contract c JOIN file_object f ON f.file_id=c.basis_file_id WHERE c.contract_id='{contract.ContractId}'"
            ),
            Is.EqualTo(
                $$$"""{"schemaVersion":"document-basis-v1","kind":"TrainingContract","schoolId":"{{{Env.School}}}","enrollmentId":"{{{Env.Enrollment}}}","studentId":"{{{Env.Dependencies.Student}}}","schoolName":"Synthetic School","category":"B","studentName":"Synthetic Learner","schoolRevision":1,"enrollmentRevision":1,"profileRevision":1,"templateVersionId":"{{{template.ActiveVersionId}}}","generatedAt":"{{{Stamp(Env.Now)}}}","evidence":null,"generationId":"{{{generate}}}"}"""
            )
        );

        var file = await Read<FileResponse>(
            Upload("SignedCopy", "%PDF-1.7 signed fixture"u8.ToArray()),
            HttpStatusCode.Created
        );
        var attach = Guid.NewGuid();
        var signedAt = Env.Now.AddHours(-1).ToOffset(TimeSpan.FromHours(2));
        contract = await Read<ContractResponse>(
            Attach(contract.ContractId, new(file.FileId, 1, signedAt, "Signed on paper."), attach),
            HttpStatusCode.Created
        );
        Assert.That(
            await DigestAsync(attach),
            Is.EqualTo(
                Sha256(
                    Canonical(
                        "AttachSignedCopy",
                        target,
                        $$$"""{"fileId":"{{{file.FileId}}}","expectedRevision":1,"declaredSignedAt":"{{{Stamp(signedAt)}}}","basis":"Signed on paper."}"""
                    )
                )
            )
        );
        Assert.That(
            await StoredAnswerAsync(attach),
            Is.EqualTo(
                $$$"""{"contractId":"{{{contract.ContractId}}}","enrollmentId":"{{{Env.Enrollment}}}","studentId":"{{{Env.Dependencies.Student}}}","templateVersionId":"{{{template.ActiveVersionId}}}","status":"Signed","revision":2,"replacesContractId":null,"signedCopies":[{"signedCopyId":"{{{contract.SignedCopies[0].SignedCopyId}}}","copyNo":1,"fileId":"{{{file.FileId}}}","isCurrent":true,"declaredSignedAt":"{{{Stamp(signedAt.ToUniversalTime())}}}","recordedAt":"{{{Stamp(Env.Now)}}}","basis":"Signed on paper."}]}"""
            )
        );

        var cancel = Guid.NewGuid();
        await Expect(HttpStatusCode.OK, Cancel(contract.ContractId, 2, "Ended.", cancel));
        Assert.That(
            await DigestAsync(cancel),
            Is.EqualTo(Sha256(Canonical("CancelContract", target, """{"expectedRevision":2,"reason":"Ended."}""")))
        );
        Assert.That(
            await ColumnAsync(
                "SELECT action||'/'||coalesce(from_state,'-')||'/'||to_state||'/'||reason FROM state_event WHERE contract_id IS NOT NULL ORDER BY sequence_no"
            ),
            Is.EqualTo(
                new[]
                {
                    "Generated/-/Generated/Contract generated from frozen owner projections.",
                    "SignedCopyAttached/Generated/Signed/Signed on paper.",
                    "Cancelled/Signed/Cancelled/Ended.",
                }
            )
        );
    }

    [Test]
    public async Task Journal_commands_keep_the_form_of_their_stored_digests_answers_basis_and_audit()
    {
        var item = Guid.NewGuid();
        var lesson = Guid.NewGuid();
        var fact = Guid.NewGuid();
        var programme = Guid.NewGuid();
        var preparer = Guid.NewGuid();
        var evidence = Env.Dependencies.Evidence with
        {
            Status = "Incomplete",
            IsCurrent = false,
            Rows =
            [
                new(
                    "Practical",
                    item,
                    lesson,
                    "AwaitingConfirmation",
                    45,
                    Env.Now.AddHours(-2),
                    Env.Now.AddHours(-1),
                    12.5m,
                    ["Urban driving"],
                    ["Instructor Confirm"],
                    null,
                    null,
                    null,
                    fact
                ),
            ],
            Checks = [new("CONFIRMATION", "Student", "Unsatisfied", "Student confirmation is pending.")],
            ProgramVersionId = programme,
            RuleSources = [new("KET", "https://rules.example.test/ket", "2026-01", "Category B", null, null)],
            PreparedBy = preparer,
            ConfirmedTheoryMinutes = 600,
            ConfirmedPracticalMinutes = 1350,
        };
        Env.Dependencies.Evidence = evidence;
        var template = await ActiveTemplateAsync();
        var enrollment = $"\"{Env.Enrollment}\"";

        var generate = Guid.NewGuid();
        await Expect(
            HttpStatusCode.Accepted,
            Generate("PracticalJournal", new(evidence.SourceSnapshotVersion), generate)
        );
        Assert.That(
            await DigestAsync(generate),
            Is.EqualTo(
                Sha256(
                    Canonical(
                        "Generate:PracticalJournal",
                        enrollment,
                        $$$"""{"sourceSnapshotVersion":"{{{evidence.SourceSnapshotVersion}}}","templateId":null}"""
                    )
                )
            )
        );
        Assert.That(
            await ScalarAsync($"SELECT missing_items_json FROM document_job WHERE id='{generate}'"),
            Is.EqualTo("""["CONFIRMATION/Student: Student confirmation is pending."]""")
        );
        Assert.That(
            await StoredAnswerAsync(generate),
            Is.EqualTo(
                $$$"""{"jobId":"{{{generate}}}","status":"Pending","documentId":null,"ready":false,"missingItems":["CONFIRMATION/Student: Student confirmation is pending."],"sourceSnapshotVersion":"{{{evidence.SourceSnapshotVersion}}}","documentState":null,"errorCode":null}"""
            )
        );

        await ProcessJobAsync(generate);
        var document = await DocumentAsync((await JobAsync(generate)).DocumentId!.Value);
        var version = document.Versions[0].DocumentVersionId;
        var target = $"\"{document.DocumentId}\"";
        Assert.That(
            await StoredFileAsync(
                $"SELECT f.storage_key FROM document_version v JOIN file_object f ON f.file_id=v.basis_file_id WHERE v.document_version_id='{version}'"
            ),
            Is.EqualTo(
                $$$"""{"schemaVersion":"document-basis-v1","kind":"PracticalJournal","schoolId":"{{{Env.School}}}","enrollmentId":"{{{Env.Enrollment}}}","studentId":"{{{Env.Dependencies.Student}}}","schoolName":"Synthetic School","category":"B","studentName":"Synthetic Learner","schoolRevision":1,"enrollmentRevision":1,"profileRevision":1,"templateVersionId":"{{{template.ActiveVersionId}}}","generatedAt":"{{{Stamp(Env.Now)}}}","evidence":{"schoolId":"{{{Env.School}}}","enrollmentId":"{{{Env.Enrollment}}}","snapshotId":"{{{evidence.SnapshotId}}}","kind":"PracticalJournal","dependencyRevision":1,"currentDependencyRevision":1,"status":"Incomplete","isCurrent":false,"sourcesVerified":true,"sourceSnapshotVersion":"{{{evidence.SourceSnapshotVersion}}}","schemaVersion":"fixture-v1","preparedAt":"{{{Stamp(evidence.PreparedAt)}}}","rows":[{"kind":"Practical","itemId":"{{{item}}}","lessonId":"{{{lesson}}}","state":"AwaitingConfirmation","creditedMinutes":45,"actualStart":"{{{Stamp(Env.Now.AddHours(-2))}}}","actualEnd":"{{{Stamp(Env.Now.AddHours(-1))}}}","distanceKm":12.5,"topics":["Urban driving"],"confirmations":["Instructor Confirm"],"outcome":null,"mark":null,"assessedAt":null,"factVersionId":"{{{fact}}}","sourceSnapshotId":null}],"checks":[{"code":"CONFIRMATION","field":"Student","outcome":"Unsatisfied","explanation":"Student confirmation is pending."}],"programVersionId":"{{{programme}}}","checklistVersionId":null,"ruleSources":[{"code":"KET","sourceUri":"https://rules.example.test/ket","edition":"2026-01","applicability":"Category B","verifiedBy":null,"verifiedAt":null}],"preparedBy":"{{{preparer}}}","confirmedTheoryMinutes":600,"confirmedPracticalMinutes":1350},"generationId":"{{{generate}}}","preparedByName":"Synthetic Administrator"}"""
            )
        );

        var review = Guid.NewGuid();
        await Expect(
            HttpStatusCode.OK,
            ChangeVersion("review", document.DocumentId, version, new(1, 1, "Checked."), review)
        );
        Assert.That(
            await DigestAsync(review),
            Is.EqualTo(
                Sha256(
                    Canonical(
                        "Version:review",
                        target,
                        $$$"""{"version":"{{{version}}}","request":{"expectedRevision":1,"expectedVersionRevision":1,"reason":"Checked."}}"""
                    )
                )
            )
        );
        Assert.That(
            await StoredAnswerAsync(review),
            Is.EqualTo(
                $$$"""{"documentId":"{{{document.DocumentId}}}","enrollmentId":"{{{Env.Enrollment}}}","kind":"PracticalJournal","revision":2,"currentVersionId":null,"versions":[{"documentVersionId":"{{{version}}}","versionNo":1,"state":"Prepared","revision":1,"snapshotId":"{{{evidence.SnapshotId}}}","dependencyRevision":1,"evidenceStatus":"Incomplete","templateVersionId":"{{{template.ActiveVersionId}}}","reviewed":true}]}"""
            )
        );

        var publish = Guid.NewGuid();
        await Expect(
            HttpStatusCode.OK,
            Publish(document.DocumentId, version, new(2, 1, "Review", "Publish for review."), publish)
        );
        Assert.That(
            await DigestAsync(publish),
            Is.EqualTo(
                Sha256(
                    Canonical(
                        "Publish",
                        target,
                        $$$"""{"version":"{{{version}}}","request":{"expectedRevision":2,"expectedVersionRevision":1,"mode":"Review","reason":"Publish for review."}}"""
                    )
                )
            )
        );
        Assert.That(await ReceiptAsync(publish), Is.EqualTo("Publish/Succeeded/APPLIED"));

        var withdraw = Guid.NewGuid();
        await Expect(
            HttpStatusCode.OK,
            ChangeVersion("withdraw", document.DocumentId, version, new(3, 2, "Withdrawn."), withdraw)
        );
        Assert.That(
            await DigestAsync(withdraw),
            Is.EqualTo(
                Sha256(
                    Canonical(
                        "Version:withdraw",
                        target,
                        $$$"""{"version":"{{{version}}}","request":{"expectedRevision":3,"expectedVersionRevision":2,"reason":"Withdrawn."}}"""
                    )
                )
            )
        );

        Assert.That(
            await ColumnAsync(
                "SELECT action||'/'||coalesce(from_state,'-')||'/'||to_state||'/'||reason FROM state_event WHERE document_id IS NOT NULL ORDER BY sequence_no"
            ),
            Is.EqualTo(
                new[]
                {
                    "DocumentCreated/-/Unselected/New immutable document version prepared.",
                    "DocumentChanged/Unselected/Unselected/Reviewed: Checked.",
                    $"CurrentVersionSelected/Unselected/{version}/Publish for review.",
                    $"CurrentVersionCleared/{version}/Unselected/Withdrawn.",
                }
            )
        );
        Assert.That(
            await ColumnAsync(
                "SELECT action||'/'||coalesce(from_state,'-')||'/'||to_state||'/'||reason FROM state_event WHERE document_version_id IS NOT NULL ORDER BY sequence_no"
            ),
            Is.EqualTo(
                new[]
                {
                    "Prepared/-/Prepared/Exact evidence snapshot rendered.",
                    "PublishedReview/Prepared/PublishedReview/Publish for review.",
                    "Withdrawn/PublishedReview/Withdrawn/Withdrawn.",
                }
            )
        );
    }

    [Test]
    public async Task Ready_publication_keeps_the_form_of_its_digests_owner_question_and_system_receipts()
    {
        Env.Dependencies.Evidence = Env.Dependencies.Evidence with { Kind = "CompletionReport" };
        var evidence = Env.Dependencies.Evidence;
        var template = await ActiveTemplateAsync("CompletionReport");
        var generate = Guid.NewGuid();
        await Expect(
            HttpStatusCode.Accepted,
            Generate("CompletionReport", new(evidence.SourceSnapshotVersion, template.TemplateId), generate)
        );
        Assert.That(
            await DigestAsync(generate),
            Is.EqualTo(
                Sha256(
                    Canonical(
                        "Generate:CompletionReport",
                        $"\"{Env.Enrollment}\"",
                        $$$"""{"sourceSnapshotVersion":"{{{evidence.SourceSnapshotVersion}}}","templateId":"{{{template.TemplateId}}}"}"""
                    )
                )
            )
        );
        await ProcessJobAsync(generate);
        var document = await ReviewAsync(await DocumentAsync((await JobAsync(generate)).DocumentId!.Value));
        var version = document.Versions[0].DocumentVersionId;
        var target = $"\"{document.DocumentId}\"";

        var publish = Guid.NewGuid();
        await Expect(
            HttpStatusCode.Accepted,
            Publish(document.DocumentId, version, new(2, 1, "Ready", "Checked."), publish)
        );
        Assert.That(
            await DigestAsync(publish),
            Is.EqualTo(
                Sha256(
                    Canonical(
                        "Publish",
                        target,
                        $$$"""{"version":"{{{version}}}","request":{"expectedRevision":2,"expectedVersionRevision":1,"mode":"Ready","reason":"Checked."}}"""
                    )
                )
            )
        );
        Assert.That(await ReceiptAsync(publish), Is.EqualTo("Publish/Indeterminate/"));
        var artifacts = Sha256(
            "docx:"
                + Convert.ToHexStringLower(SHA256.HashData("DOCX fixture"u8))
                + ";pdf:"
                + Convert.ToHexStringLower(SHA256.HashData("%PDF-1.7 fixture"u8))
        );
        Assert.That(
            await ScalarAsync($"SELECT artifact_digest FROM publication_decision WHERE id='{publish}'"),
            Is.EqualTo(artifacts)
        );

        await ProcessPublicationAsync(publish);
        Assert.That(await ReceiptAsync(publish), Is.EqualTo("Publish/Succeeded/PUBLISHED_READY"));
        Assert.That(
            Env.Dependencies.Decisions[publish].Request,
            Is.EqualTo(
                $$$"""{"schoolId":"{{{Env.School}}}","enrollmentId":"{{{Env.Enrollment}}}","snapshotId":"{{{evidence.SnapshotId}}}","expectedDependencyRevision":1,"documentVersionId":"{{{version}}}","actorUserId":"{{{Env.Administrator}}}","kind":"CompletionReport","artifactDigest":"{{{artifacts}}}","purpose":"Publication","teacherId":null}"""
            )
        );

        var clear = Guid.NewGuid();
        await Expect(
            HttpStatusCode.OK,
            ChangeVersion("clear", document.DocumentId, version, new(4, 3, "Clear."), clear)
        );
        Assert.That(
            await DigestAsync(clear),
            Is.EqualTo(
                Sha256(
                    Canonical(
                        "Version:clear",
                        target,
                        $$$"""{"version":"{{{version}}}","request":{"expectedRevision":4,"expectedVersionRevision":3,"reason":"Clear."}}"""
                    )
                )
            )
        );

        var select = Guid.NewGuid();
        await Expect(
            HttpStatusCode.OK,
            ChangeVersion("select", document.DocumentId, version, new(5, 3, "Select."), select)
        );
        Assert.That(
            await DigestAsync(select),
            Is.EqualTo(
                Sha256(
                    Canonical(
                        "Version:select",
                        target,
                        $$$"""{"version":"{{{version}}}","request":{"expectedRevision":5,"expectedVersionRevision":3,"reason":"Select."}}"""
                    )
                )
            )
        );
        Assert.That(
            Env.Dependencies.Decisions.Values.Select(x => x.Request),
            Does.Contain(
                $$$"""{"schoolId":"{{{Env.School}}}","enrollmentId":"{{{Env.Enrollment}}}","snapshotId":"{{{evidence.SnapshotId}}}","expectedDependencyRevision":1,"documentVersionId":"{{{version}}}","actorUserId":"{{{Env.Administrator}}}","kind":"CompletionReport","artifactDigest":"{{{artifacts}}}","purpose":"CurrentUse","teacherId":null}"""
            )
        );

        Env.Dependencies.DependencyRevision = 2;
        await ReconcileAsync();
        var reconciled = (
            await ColumnAsync(
                "SELECT command_id||'/'||request_digest||'/'||status||'/'||outcome_code||'/'||actor_id FROM operation_receipt WHERE operation='ReconcileEvidence'"
            )
        )
            .Single()!
            .Split('/');
        Assert.That(reconciled[1], Is.EqualTo(Sha256("ReconcileEvidence" + reconciled[0])));
        Assert.That(reconciled[2..], Is.EqualTo(new[] { "Succeeded", "RECONCILED", Guid.Empty.ToString() }));
        Assert.That(
            await ColumnAsync(
                "SELECT action||'/'||coalesce(from_state,'-')||'/'||to_state||'/'||reason FROM state_event WHERE document_version_id IS NOT NULL ORDER BY sequence_no"
            ),
            Is.EqualTo(
                new[]
                {
                    "Prepared/-/Prepared/Exact evidence snapshot rendered.",
                    "PublicationRequested/Prepared/Indeterminate/Checked.",
                    "PublishedReady/Indeterminate/PublishedReady/Checked.",
                    "EvidenceInvalidated/PublishedReady/Stale/Owner dependency revision advanced.",
                }
            )
        );

        Env.Dependencies.DependencyRevision = 3;
        var message = new SourceEvent(
            Guid.NewGuid(),
            "learning",
            "PracticalRecordRevised",
            1,
            Env.School,
            Env.Enrollment,
            Env.Enrollment,
            5,
            """{"reason":"REVISED"}""",
            "pinned-correlation",
            Env.Now
        );
        await ConsumeAsync(message);
        Assert.That(
            await ScalarAsync($"SELECT fingerprint FROM inbox_message WHERE id='{message.EventId}'"),
            Is.EqualTo(
                Sha256(
                    $$$"""{"eventId":"{{{message.EventId}}}","producer":"learning","eventType":"PracticalRecordRevised","eventVersion":1,"schoolId":"{{{Env.School}}}","enrollmentId":"{{{Env.Enrollment}}}","aggregateId":"{{{Env.Enrollment}}}","aggregateVersion":5,"payload":"{\u0022reason\u0022:\u0022REVISED\u0022}","correlationId":"","occurredAt":"{{{Stamp(Env.Now)}}}"}"""
                )
            )
        );
        var handled = (
            await ColumnAsync(
                "SELECT command_id||'/'||request_digest||'/'||status||'/'||outcome_code FROM operation_receipt WHERE operation='ReconcileEvent'"
            )
        )
            .Single()!
            .Split('/');
        Assert.That(handled[1], Is.EqualTo(Sha256("ReconcileEvent" + handled[0])));
        Assert.That(handled[2..], Is.EqualTo(new[] { "Succeeded", "RECONCILED" }));
    }

    private static string Sha256(string text)
    {
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }

    /// <summary>A time as the service writes it into JSON: whole seconds with the offset.</summary>
    private static string Stamp(DateTimeOffset time)
    {
        return time.ToString("yyyy-MM-ddTHH:mm:sszzz", System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>The text whose SHA-256 is stored as the digest of a command of the administrator.</summary>
    private string Canonical(string command, string target, string request)
    {
        return $$$"""{"command":"{{{command}}}","target":{{{target}}},"userId":"{{{Env.Administrator}}}","channel":"Web","request":{{{request}}}}""";
    }

    private Task<string> DigestAsync(Guid operation)
    {
        return ScalarAsync($"SELECT request_digest FROM operation_receipt WHERE command_id='{operation}'");
    }

    private Task<string> StoredAnswerAsync(Guid operation)
    {
        return ScalarAsync($"SELECT response_json FROM operation_outcome WHERE id='{operation}'");
    }

    private Task<string> ReceiptAsync(Guid operation)
    {
        return ScalarAsync(
            $"SELECT operation||'/'||status||'/'||coalesce(outcome_code,'') FROM operation_receipt WHERE command_id='{operation}'"
        );
    }

    /// <summary>The text of the stored file whose storage key the query returns.</summary>
    private async Task<string> StoredFileAsync(string storageKeyQuery)
    {
        return Encoding.UTF8.GetString(Env.StoredFiles[await ScalarAsync(storageKeyQuery)]);
    }
}
