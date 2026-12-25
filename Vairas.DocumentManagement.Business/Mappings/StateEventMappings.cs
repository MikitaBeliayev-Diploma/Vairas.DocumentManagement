namespace Vairas.DocumentManagement.Business.Mappings;

public static class StateEventMappings
{
    public static HistoryEntryDto ToDto(this StateEvent stateEvent)
    {
        return new(
            stateEvent.EventId,
            stateEvent.Action,
            stateEvent.SequenceNo,
            stateEvent.FromState,
            stateEvent.ToState,
            stateEvent.ActorId,
            stateEvent.OccurredAt,
            stateEvent.Reason
        );
    }

    /// <summary>A history is read in the order things happened.</summary>
    public static HistoryEntryDto[] ToHistory(this IEnumerable<StateEvent> stateEvents)
    {
        return stateEvents
            .OrderBy(stateEvent => stateEvent.OccurredAt)
            .ThenBy(stateEvent => stateEvent.EventId)
            .Select(stateEvent => stateEvent.ToDto())
            .ToArray();
    }
}
