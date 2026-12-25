namespace Vairas.DocumentManagement.Business.Interfaces;

public interface IDocumentTemplateService
{
    Task<TemplateDto[]> ListTemplatesAsync(Guid schoolId, DocumentActor actor, CancellationToken ct);
    Task<TemplateDto> GetTemplateAsync(Guid schoolId, Guid templateId, DocumentActor actor, CancellationToken ct);
    Task<CommandAnswer<TemplateDto>> CreateTemplateAsync(
        CreateTemplateCommand command,
        DocumentActor actor,
        CancellationToken ct
    );
    Task<CommandAnswer<TemplateDto>> RenameTemplateAsync(
        RenameTemplateCommand command,
        DocumentActor actor,
        CancellationToken ct
    );
    Task<CommandAnswer<TemplateDto>> AddVersionAsync(
        AddTemplateVersionCommand command,
        DocumentActor actor,
        CancellationToken ct
    );
    Task<CommandAnswer<TemplateDto>> ActivateVersionAsync(
        ChangeTemplateVersionCommand command,
        DocumentActor actor,
        CancellationToken ct
    );
    Task<CommandAnswer<TemplateDto>> ArchiveVersionAsync(
        ChangeTemplateVersionCommand command,
        DocumentActor actor,
        CancellationToken ct
    );
}
