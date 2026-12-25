namespace Vairas.DocumentManagement.Business.Models;

/// <summary>
/// A message of another service about an enrollment. Its body is only a hint: what actually changed is always asked
/// from Learning Tracking.
/// </summary>
public sealed record SourceEvent(
    Guid EventId,
    string Producer,
    string EventType,
    int EventVersion,
    Guid SchoolId,
    Guid EnrollmentId,
    Guid AggregateId,
    long AggregateVersion,
    string Payload,
    string CorrelationId,
    DateTimeOffset OccurredAt
);
