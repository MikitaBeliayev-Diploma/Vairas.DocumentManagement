namespace Vairas.DocumentManagement.Mappings;

public static class HistoryMappings
{
    public static HistoryResponse ToResponse(this HistoryEntryDto entry)
    {
        return new(
            entry.EventId,
            entry.Action,
            entry.SequenceNo,
            entry.FromState,
            entry.ToState,
            entry.ActorId,
            entry.OccurredAt,
            entry.Reason
        );
    }
}
