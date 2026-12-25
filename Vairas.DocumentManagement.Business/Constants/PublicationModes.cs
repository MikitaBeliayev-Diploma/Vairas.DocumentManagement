namespace Vairas.DocumentManagement.Business.Constants;

/// <summary>How an administrator asks to publish a version.</summary>
public static class PublicationModes
{
    /// <summary>Ready for use: Learning Tracking has to confirm the evidence first.</summary>
    public const string Ready = "Ready";

    /// <summary>For review only: published at once, whatever the evidence lacks.</summary>
    public const string Review = "Review";
}
