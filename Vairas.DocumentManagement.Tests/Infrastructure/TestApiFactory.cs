namespace Vairas.DocumentManagement.Tests.Infrastructure;

/// <summary>
/// The service under test with its own registrations. Only the edges are replaced: the database is the test
/// database, outgoing HTTP goes to <see cref="DependencyServer"/>, and the file storage, the malware scanner, the
/// renderer and the clock are the ones of the test.
/// </summary>
public sealed class TestApiFactory(
    TestDatabase database,
    DependencyServer dependencies,
    ServerLog serverLog,
    TimeProvider clock,
    IPrivateFiles files,
    IFileScanner scanner,
    IDocumentRenderer renderer
) : WebApplicationFactory<Program>
{
    /// <summary>The address the service puts into download links. The test client answers on it.</summary>
    public const string PublicOrigin = "https://localhost";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        // The connection strings are needed before the host is built, so they are given as host settings.
        builder.UseSetting("ConnectionStrings:DocumentManagement", database.RuntimeConnection);
        builder.UseSetting("ConnectionStrings:Delivery", database.DeliveryConnection);
        builder.ConfigureAppConfiguration(
            (_, configuration) =>
                configuration.AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["Dependencies:AuthBaseUrl"] = DependencyServer.AuthenticationUrl + "/",
                        ["Dependencies:UserManagementBaseUrl"] = DependencyServer.UserManagementUrl + "/",
                        ["Dependencies:SchoolBaseUrl"] = DependencyServer.SchoolManagementUrl + "/",
                        ["Dependencies:LearningBaseUrl"] = DependencyServer.LearningTrackingUrl + "/",
                        ["Dependencies:ClientId"] = DependencyServer.ClientId,
                        ["Dependencies:ClientSecret"] = DependencyServer.ClientSecret,
                        ["Authentication:Authority"] = DependencyServer.AuthenticationUrl,
                        ["Authentication:Issuer"] = DependencyServer.AuthenticationUrl,
                        ["Documents:PublicOrigin"] = PublicOrigin,
                        ["Documents:WorkersEnabled"] = "false",
                    }
                )
        );
        builder.ConfigureLogging(logging => logging.AddProvider(serverLog));
        builder.ConfigureTestServices(services =>
        {
            // The addresses above stay HTTPS, as the settings require. The requests never reach a network: the
            // dependency server is the transport of the outgoing client and of the token metadata download.
            services.AddHttpClient("dependencies").ConfigurePrimaryHttpMessageHandler(dependencies.CreateHandler);
            foreach (var scheme in new[] { "User", "Workload" })
            {
                services.Configure<JwtBearerOptions>(scheme, bearer =>
                    bearer.BackchannelHttpHandler = dependencies.CreateHandler()
                );
            }

            services.RemoveAll<TimeProvider>();
            services.AddSingleton(clock);
            services.RemoveAll<IPrivateFiles>();
            services.AddSingleton(files);
            services.RemoveAll<IFileScanner>();
            services.AddSingleton(scanner);
            services.RemoveAll<IDocumentRenderer>();
            services.AddSingleton(renderer);
        });
    }
}
