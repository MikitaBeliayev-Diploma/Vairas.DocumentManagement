namespace Vairas.DocumentManagement.Configuration;

public static class AuthorizationConfiguration
{
    public static IServiceCollection AddEntryAuthorization(this IServiceCollection services)
    {
        services.AddAuthorization(options =>
        {
            options.AddPolicy(AuthorizationPolicies.DocumentEntry, policy =>
                policy.AddRequirements(new DocumentEntryRequirement())
            );
            foreach (var scope in AuthorizationPolicies.WorkloadScopes)
            {
                options.AddPolicy(scope, policy => policy.AddRequirements(new DocumentEntryRequirement(scope)));
            }
        });
        services.AddScoped<IAuthorizationHandler, DocumentEntryAuthorizationHandler>();
        services.AddScoped<IDocumentActorFactory, DocumentActorFactory>();
        return services;
    }
}
