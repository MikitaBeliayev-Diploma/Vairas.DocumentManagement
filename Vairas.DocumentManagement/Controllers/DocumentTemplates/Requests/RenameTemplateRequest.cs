namespace Vairas.DocumentManagement.Controllers.DocumentTemplates.Requests;

/// <summary>Rename while comparing the current root revision.</summary>
public sealed record RenameTemplateRequest(string Name, long ExpectedRevision);
