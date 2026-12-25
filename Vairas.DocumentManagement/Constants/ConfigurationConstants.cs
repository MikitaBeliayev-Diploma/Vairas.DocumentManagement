namespace Vairas.DocumentManagement.Constants;

/// <summary>Names of configuration sections, keys and environment variables read by the host.</summary>
public static class ConfigurationConstants
{
    public const string ConnectionStringName = "DocumentManagement";

    /// <summary>The connection of the database role that may only list the work waiting for the workers.</summary>
    public const string DeliveryConnectionStringName = "Delivery";

    public const string AuthenticationSection = "Authentication";
    public const string DependenciesSection = "Dependencies";
    public const string DocumentsSection = "Documents";
    public const string BlobSection = "Blob";
    public const string ServiceBusSection = "ServiceBus";
    public const string ScannerSection = "Scanner";
    public const string RendererSection = "Renderer";

    public const string OtlpEndpointKey = "OTEL_EXPORTER_OTLP_ENDPOINT";

    /// <summary>The connection of the migration role; read only by the <c>--migrate</c> and <c>--grant-runtime</c> commands.</summary>
    public const string MigrationConnectionVariable = "VAIRAS_MIGRATION_CONNECTION";

    /// <summary>Where the <c>--write-demo-templates</c> and <c>--render-fixtures</c> commands put their files.</summary>
    public const string ArtifactDirectoryVariable = "VAIRAS_ARTIFACT_DIRECTORY";

    public const string DemoVariable = "VAIRAS_DEMO";
    public const string DemoEnabledValue = "on";
    public const string DemoSchoolVariable = "VAIRAS_DEMO_SCHOOL";
    public const string DemoIdentityVariable = "VAIRAS_DEMO_IDENTITY";
    public const string DemoSessionVariable = "VAIRAS_DEMO_SESSION";
    public const string DemoUserVariable = "VAIRAS_DEMO_USER";
}
