namespace Vairas.DocumentManagement.Business.Models;

/// <summary>One fact of the training of an enrollment, with the version of the record it was taken from.</summary>
public sealed record EvidenceRow(
    string Kind,
    Guid ItemId,
    Guid? LessonId,
    string State,
    int CreditedMinutes,
    DateTimeOffset? ActualStart,
    DateTimeOffset? ActualEnd,
    decimal? DistanceKm,
    string[] Topics,
    string[] Confirmations,
    string? Outcome,
    int? Mark,
    DateTimeOffset? AssessedAt = null,
    Guid? FactVersionId = null,
    Guid? SourceSnapshotId = null
);
