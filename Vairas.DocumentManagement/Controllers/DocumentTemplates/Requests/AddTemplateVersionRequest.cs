namespace Vairas.DocumentManagement.Controllers.DocumentTemplates.Requests;

/// <summary>Add a scanned file under exact template root revision.</summary>
public sealed record AddTemplateVersionRequest(Guid FileId, long ExpectedRevision);
