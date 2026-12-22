using System.Reflection;

namespace Scruffy.Services.Core.Telemetry;

/// <summary>
/// Settings of the telemetry export
/// </summary>
public sealed class TelemetrySettings
{
    #region Properties

    /// <summary>
    /// Name of the service
    /// </summary>
    public string ServiceName { get; init; }

    /// <summary>
    /// OTLP endpoint (gRPC)
    /// </summary>
    public string Endpoint { get; init; }

    /// <summary>
    /// Instance ID of the service
    /// </summary>
    public string Instance { get; init; }

    /// <summary>
    /// Deployment environment
    /// </summary>
    public string Environment { get; init; }

    /// <summary>
    /// Version of the service
    /// </summary>
    public string Version { get; init; } = Assembly.GetEntryAssembly()?.GetName().Version?.ToString();

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Reads the settings from the configuration. In maintenance mode, nothing is exported.
    /// </summary>
    /// <param name="serviceName">Name of the service</param>
    /// <returns>Settings</returns>
    public static TelemetrySettings FromConfiguration(string serviceName)
    {
        if (ConfigurationService.IsMaintenanceMode)
        {
            return new TelemetrySettings
                   {
                       ServiceName = serviceName
                   };
        }

        return new TelemetrySettings
               {
                   ServiceName = serviceName,
                   Endpoint = ConfigurationService.GetEntry("SCRUFFY_OPENTELEMETRY_ENDPOINT"),
                   Instance = ConfigurationService.GetEntry("SCRUFFY_OPENTELEMETRY_INSTANCE"),
                   Environment = ConfigurationService.GetEntry("SCRUFFY_ENVIRONMENT").ToLowerInvariant()
               };
    }

    #endregion // Methods
}