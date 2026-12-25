namespace Vairas.DocumentManagement.Controllers.DocumentTemplates.Requests;

/// <summary>Create a school-owned typed template.</summary>
public sealed record CreateTemplateRequest(string Kind, string Name);
