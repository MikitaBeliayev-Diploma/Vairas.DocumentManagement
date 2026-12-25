namespace Vairas.DocumentManagement.Workers;

/// <summary>
/// Receives the events of Learning Tracking and School Management that can make generated documents out of date.
/// </summary>
public sealed class DocumentInboxWorker(
    IServiceScopeFactory scopes,
    IOptions<DocumentBusOptions> optionsSettings,
    ILogger<DocumentInboxWorker> logger
) : BackgroundService
{
    private const int LargestBodyBytes = 65536;
    private const int DeepestBody = 16;
    private const int ConcurrentMessages = 4;

    /// <summary>The longest wait, in seconds, before a message that failed is given back to the broker.</summary>
    private const int LongestRetryDelaySeconds = 30;

    private static readonly TimeSpan ReconnectDelay = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan LongestLockRenewal = TimeSpan.FromMinutes(5);

    // The properties of the message envelope and the fields of its body.
    private const string EventIdProperty = "eventId";
    private const string EventTypeProperty = "eventType";
    private const string ProducerProperty = "producer";
    private const string EventVersionProperty = "eventVersion";
    private const string AggregateIdProperty = "aggregateId";
    private const string AggregateVersionProperty = "aggregateVersion";
    private const string OccurredAtProperty = "occurredAt";
    private const string CorrelationIdProperty = "correlationId";
    private const string SchoolIdField = "schoolId";
    private const string EnrollmentIdField = "enrollmentId";
    private const string DependencyRevisionField = "dependencyRevision";

    private readonly DocumentBusOptions options = optionsSettings.Value;

    /// <summary>
    /// Reads a message into a <see cref="SourceEvent"/>. The envelope has to agree with itself and with the body:
    /// the message ID is the event ID, the subject is the event type, the producer is the one the topic belongs to,
    /// and the aggregate and its revision are those the body names.
    /// </summary>
    public static SourceEvent Decode(ServiceBusReceivedMessage message, string producer)
    {
        string Read(string property)
        {
            return message.ApplicationProperties.TryGetValue(property, out var value)
                ? Convert.ToString(value, CultureInfo.InvariantCulture) ?? ""
                : "";
        }

        if (
            message.Body.ToMemory().Length > LargestBodyBytes
            || !Guid.TryParse(Read(EventIdProperty), out var eventId)
            || message.MessageId != eventId.ToString("D")
            || message.Subject != Read(EventTypeProperty)
            || Read(ProducerProperty) != producer
            || !int.TryParse(Read(EventVersionProperty), out var eventVersion)
            || !Guid.TryParse(Read(AggregateIdProperty), out var aggregateId)
            || !long.TryParse(Read(AggregateVersionProperty), out var aggregateVersion)
            || !DateTimeOffset.TryParse(
                Read(OccurredAtProperty),
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out var occurredAt
            )
        )
        {
            throw new BadRequestException(ErrorMessages.EventEnvelopeNotValid);
        }

        using var body = JsonDocument.Parse(
            message.Body.ToString(),
            new JsonDocumentOptions { MaxDepth = DeepestBody }
        );
        var schoolId = body.RootElement.GetProperty(SchoolIdField).GetGuid();
        var enrollmentId = body.RootElement.GetProperty(EnrollmentIdField).GetGuid();
        var invalidatesEvidence = message.Subject == SourceEvents.TrainingEvidenceInvalidated;
        if ((producer == SourceEvents.SchoolProducer || invalidatesEvidence) && aggregateId != enrollmentId)
        {
            throw new BadRequestException(ErrorMessages.EventAggregateNotValid);
        }

        if (invalidatesEvidence && body.RootElement.GetProperty(DependencyRevisionField).GetInt64() != aggregateVersion)
        {
            throw new BadRequestException(ErrorMessages.EventRevisionNotValid);
        }

        return new(
            eventId,
            producer,
            message.Subject,
            eventVersion,
            schoolId,
            enrollmentId,
            aggregateId,
            aggregateVersion,
            message.Body.ToString(),
            Read(CorrelationIdProperty),
            occurredAt
        );
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Enabled)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ReceiveAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception e)
            {
                logger.LogError(e, "Document broker connection deferred");
            }

            try
            {
                await Task.Delay(ReconnectDelay, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    /// <summary>Listens to both topics until the service stops or the connection fails.</summary>
    private async Task ReceiveAsync(CancellationToken ct)
    {
        await using var client = new ServiceBusClient(options.ConnectionString);
        var processors = new List<ServiceBusProcessor>();
        try
        {
            (string Topic, string Producer)[] sources =
            [
                (options.LearningTopic, SourceEvents.LearningProducer),
                (options.SchoolTopic, SourceEvents.SchoolProducer),
            ];
            foreach (var (topic, producer) in sources)
            {
                var processor = client.CreateProcessor(
                    topic,
                    options.Subscription,
                    new()
                    {
                        AutoCompleteMessages = false,
                        MaxConcurrentCalls = ConcurrentMessages,
                        MaxAutoLockRenewalDuration = LongestLockRenewal,
                    }
                );
                processor.ProcessMessageAsync += args => HandleAsync(args, producer);
                processor.ProcessErrorAsync += error =>
                {
                    logger.LogWarning(error.Exception, "Document broker unavailable");
                    return Task.CompletedTask;
                };
                processors.Add(processor);
                await processor.StartProcessingAsync(ct);
            }

            await Task.Delay(Timeout.InfiniteTimeSpan, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // The service is stopping.
        }
        finally
        {
            foreach (var processor in processors)
            {
                await processor.DisposeAsync();
            }
        }
    }

    /// <summary>
    /// Consumes one message. A message that can never be accepted, or that failed too many times, goes to the
    /// dead-letter queue; any other failure gives it back to the broker after a growing wait.
    /// </summary>
    private async Task HandleAsync(ProcessMessageEventArgs args, string producer)
    {
        var ct = args.CancellationToken;
        try
        {
            var message = Decode(args.Message, producer);
            using var logScope = logger.BeginScope(
                new Dictionary<string, object>
                {
                    [CorrelationMiddleware.ItemKey] = message.CorrelationId,
                    [TelemetryConstants.EventIdScope] = message.EventId,
                }
            );
            using var scope = scopes.CreateScope();
            await scope.ServiceProvider.GetRequiredService<IEvidenceInvalidationService>().ConsumeAsync(message, ct);
            await args.CompleteMessageAsync(args.Message, ct);
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(e, "Document event deferred");
            var rejected =
                e is JsonException or KeyNotFoundException or FormatException
                || e is BadRequestException or ConflictException or UnprocessableEntityException;
            if (rejected || args.Message.DeliveryCount >= options.MaxDeliveryCount)
            {
                await args.DeadLetterMessageAsync(
                    args.Message,
                    IntegrationConstants.EventRejectedReason,
                    IntegrationConstants.EventRejectedDescription,
                    ct
                );
            }
            else
            {
                var delaySeconds = Math.Min(LongestRetryDelaySeconds, Math.Pow(2, args.Message.DeliveryCount));
                await Task.Delay(TimeSpan.FromSeconds(delaySeconds), ct);
                await args.AbandonMessageAsync(args.Message, cancellationToken: ct);
            }
        }
    }
}
