namespace Vairas.DocumentManagement.Business;

public static class DependencyInjection
{
    /// <summary>Registers the business services and the clock.</summary>
    public static IServiceCollection AddBusiness(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<IDocumentAuthorizationService, DocumentAuthorizationService>();
        services.AddScoped<IDocumentCommandJournal, DocumentCommandJournal>();
        services.AddScoped<IDocumentAuditService, DocumentAuditService>();
        services.AddScoped<IFileContentService, FileContentService>();
        services.AddScoped<IOwnerDecisionService, OwnerDecisionService>();
        services.AddScoped<IEvidenceInvalidationService, EvidenceInvalidationService>();
        services.AddScoped<IGeneratedDocumentRecorder, GeneratedDocumentRecorder>();
        services.AddScoped<IDocumentTemplateService, DocumentTemplateService>();
        services.AddScoped<IDocumentFileService, DocumentFileService>();
        services.AddScoped<ITrainingContractService, TrainingContractService>();
        services.AddScoped<IDocumentGenerationService, DocumentGenerationService>();
        services.AddScoped<IGenerationJobProcessor, GenerationJobProcessor>();
        services.AddScoped<ITrainingDocumentService, TrainingDocumentService>();
        services.AddScoped<IDocumentPublicationService, DocumentPublicationService>();
        services.AddScoped<IDocumentDownloadService, DocumentDownloadService>();
        return services;
    }
}
