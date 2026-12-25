namespace Vairas.DocumentManagement.Tests.Integrations;

/// <summary>The inbox worker: it survives a broker it cannot reach and trusts only a consistent message envelope.</summary>
[TestFixture, Category("Unit")]
public sealed class DocumentInboxWorkerTests
{
    [Test]
    public async Task Broker_bootstrap_failure_is_retried_without_faulting_the_host()
    {
        using var provider = new ServiceCollection().BuildServiceProvider();
        var failed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var logger = new Mock<ILogger<DocumentInboxWorker>>();
        logger.Setup(x => x.IsEnabled(It.IsAny<LogLevel>())).Returns(true);
        logger
            .Setup(x =>
                x.Log(
                    LogLevel.Error,
                    It.IsAny<EventId>(),
                    It.IsAny<It.IsAnyType>(),
                    It.IsAny<Exception?>(),
                    (Func<It.IsAnyType, Exception?, string>)It.IsAny<object>()
                )
            )
            .Callback(() => failed.TrySetResult());
        using var worker = new DocumentInboxWorker(
            provider.GetRequiredService<IServiceScopeFactory>(),
            Microsoft.Extensions.Options.Options.Create(
                new DocumentBusOptions { Enabled = true, ConnectionString = "invalid-test-configuration" }
            ),
            logger.Object
        );

        await worker.StartAsync(default);
        await failed.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.That(worker.ExecuteTask!.IsFaulted, Is.False);
        await worker.StopAsync(default);
    }

    [Test]
    public void Broker_envelope_is_bound_to_producer_event_identity_and_revision()
    {
        var id = Guid.NewGuid();
        var enrollment = Guid.NewGuid();
        var school = Guid.NewGuid();
        var headers = new Dictionary<string, object>
        {
            ["eventId"] = id.ToString("D"),
            ["eventType"] = "TrainingEvidenceInvalidated",
            ["producer"] = "learning",
            ["eventVersion"] = 1,
            ["aggregateId"] = enrollment.ToString("D"),
            ["aggregateVersion"] = 3L,
            ["occurredAt"] = "2026-11-24T12:00:00Z",
            ["correlationId"] = "contract-fixture",
        };
        var body = BinaryData.FromString(
            StoredJson.Serialize(
                new
                {
                    schoolId = school,
                    enrollmentId = enrollment,
                    dependencyRevision = 3,
                    reason = "REVISED",
                }
            )
        );
        var valid = ServiceBusModelFactory.ServiceBusReceivedMessage(
            body,
            messageId: id.ToString("D"),
            subject: "TrainingEvidenceInvalidated",
            properties: headers
        );
        Assert.That(DocumentInboxWorker.Decode(valid, "learning").EnrollmentId, Is.EqualTo(enrollment));
        Assert.Catch<VairasBaseException>(() => DocumentInboxWorker.Decode(valid, "school"));
        var conflict = ServiceBusModelFactory.ServiceBusReceivedMessage(
            body,
            messageId: Guid.NewGuid().ToString("D"),
            subject: "TrainingEvidenceInvalidated",
            properties: headers
        );
        Assert.Catch<VairasBaseException>(() => DocumentInboxWorker.Decode(conflict, "learning"));
    }
}
