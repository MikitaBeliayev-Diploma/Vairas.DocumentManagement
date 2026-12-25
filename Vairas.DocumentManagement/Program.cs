if (await StartupCommands.TryRunOfflineAsync(args))
{
    return;
}

var builder = WebApplication.CreateBuilder(args);

builder.Logging.AddJsonLogging();

// A missing or blank connection string stops the service at startup, not at the first query.
var connectionString = builder.Configuration.GetConnectionString(ConfigurationConstants.ConnectionStringName);
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        $"Connection string '{ConfigurationConstants.ConnectionStringName}' is not configured."
    );
}

// The workers find their work with a database role of their own. A service that runs no workers never connects
// with it, so the second connection string is required only when the workers are on.
var deliveryConnectionString = builder.Configuration.GetConnectionString(
    ConfigurationConstants.DeliveryConnectionStringName
);
var workersEnabled = builder
    .Configuration.GetSection(ConfigurationConstants.DocumentsSection)
    .GetValue<bool>(nameof(DocumentOptions.WorkersEnabled));
if (workersEnabled && string.IsNullOrWhiteSpace(deliveryConnectionString))
{
    throw new InvalidOperationException(
        $"Connection string '{ConfigurationConstants.DeliveryConnectionStringName}' is not configured; the workers need it."
    );
}

builder
    .Services.AddBusiness()
    .AddPersistence(connectionString, deliveryConnectionString ?? string.Empty)
    .AddApi(builder.Configuration);

var app = builder.Build();

if (await StartupCommands.TryRunWithHostAsync(app, args))
{
    return;
}

app.UseMiddleware<CorrelationMiddleware>();
app.UseExceptionHandler();
app.UseStatusCodePages(context =>
    context.HttpContext.WriteProblemAsync(
        context.HttpContext.Response.StatusCode,
        ApiErrorCodes.HttpError,
        ApiConstants.RequestNotCompletedTitle
    )
);
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.MapControllers();
app.MapServiceHealthChecks();
app.MapOpenApiDocument();

app.Run();

public partial class Program;
