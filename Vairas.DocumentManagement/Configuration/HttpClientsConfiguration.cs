namespace Vairas.DocumentManagement.Configuration;

public static class HttpClientsConfiguration
{
    /// <summary>
    /// Registers the typed clients of the services this one calls. They share one named client, so the timeout and
    /// the correlation header are configured once for every outgoing call, including token acquisition.
    /// </summary>
    public static IServiceCollection AddDependencyHttpClients(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddTransient<DependencyCorrelationHandler>();
        services.AddSingleton<IWorkloadTokenProvider, WorkloadTokenProvider>();
        services
            .AddHttpClient(IntegrationConstants.DependenciesClientName, http =>
                http.Timeout = IntegrationConstants.DependencyTimeout
            )
            // A redirect would send the bearer token to an address the service did not choose.
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false })
            .AddHttpMessageHandler<DependencyCorrelationHandler>()
            .AddTypedClient<AuthSessionClient>()
            .AddTypedClient<SelfProfileClient>()
            .AddTypedClient<IActorAdmissionClient, ActorAdmissionClient>()
            .AddTypedClient<ISchoolAuthorityClient, SchoolAuthorityClient>()
            .AddTypedClient<IUserProfileClient, UserProfileClient>()
            .AddTypedClient<ILearningEvidenceClient, LearningEvidenceClient>();
        return services;
    }
}
