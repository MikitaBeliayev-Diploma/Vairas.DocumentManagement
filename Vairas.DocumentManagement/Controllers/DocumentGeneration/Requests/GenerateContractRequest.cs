namespace Vairas.DocumentManagement.Controllers.DocumentGeneration.Requests;

/// <summary>Asynchronous contract generation using the template's exact active version.</summary>
public sealed record GenerateContractRequest(Guid EnrollmentId, Guid TemplateId, Guid? ReplacesContractId = null);
