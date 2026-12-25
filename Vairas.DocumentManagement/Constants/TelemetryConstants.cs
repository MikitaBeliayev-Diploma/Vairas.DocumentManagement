namespace Vairas.DocumentManagement.Constants;

/// <summary>Names under which the host reports traces and log scopes.</summary>
public static class TelemetryConstants
{
    public const string ServiceName = "Vairas.DocumentManagement";
    public const string ServiceBusSource = "Azure.Messaging.ServiceBus.*";

    /// <summary>Makes the Service Bus client report its spans, so that they join the trace of the operation.</summary>
    public const string ServiceBusActivitySwitch = "Azure.Experimental.EnableActivitySource";

    public const string EventIdScope = "EventId";
}
