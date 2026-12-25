namespace Vairas.DocumentManagement.Controllers.DocumentGeneration.Requests;

/// <summary>Asynchronous document generation from an exact owner snapshot; template is explicit when the catalogue is ambiguous.</summary>
public sealed record GenerateTrainingDocumentRequest(string SourceSnapshotVersion, Guid? TemplateId = null);
