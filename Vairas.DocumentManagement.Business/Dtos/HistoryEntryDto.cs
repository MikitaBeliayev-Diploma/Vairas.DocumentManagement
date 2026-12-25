namespace Vairas.DocumentManagement.Business.Dtos;

/// <summary>One line of a history. It names no files and no storage keys.</summary>
public sealed record HistoryEntryDto(
    Guid EventId,
    string Action,
    long SequenceNo,
    string? FromState,
    string ToState,
    Guid ActorId,
    DateTimeOffset OccurredAt,
    string Reason
);
