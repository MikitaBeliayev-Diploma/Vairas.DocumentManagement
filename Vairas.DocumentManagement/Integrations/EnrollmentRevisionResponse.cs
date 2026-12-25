namespace Vairas.DocumentManagement.Integrations;

/// <summary>The reply of Learning Tracking with the current revision of the training evidence of an enrollment.</summary>
internal sealed record EnrollmentRevisionResponse(long DependencyRevision);
