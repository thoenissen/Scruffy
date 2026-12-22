using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using OpenTelemetry;
using OpenTelemetry.Exporter;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

using Scruffy.Data.Enumerations.General;

namespace Scruffy.Services.Core.Telemetry;

/// <summary>
/// Exports the logs, HTTP traces, and metrics of the process via OpenTelemetry. Start it only once per process.
/// </summary>
public sealed class TelemetryService : IDisposable
{
    #region Fields

    /// <summary>
    /// OpenTelemetry SDK or <c>null</c> if nothing is exported
    /// </summary>
    private readonly OpenTelemetrySdk _sdk;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="settings">Settings</param>
    public TelemetryService(TelemetrySettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.Endpoint)
            || string.IsNullOrWhiteSpace(settings.Instance))
        {
            return;
        }

        if (Uri.TryCreate(settings.Endpoint, UriKind.Absolute, out var endpoint) == false
            || (endpoint.Scheme != Uri.UriSchemeHttp && endpoint.Scheme != Uri.UriSchemeHttps))
        {
            LoggingService.AddServiceLogEntry(LogEntryLevel.Error, nameof(TelemetryService), "The OpenTelemetry endpoint is no valid http or https address. Nothing is exported.", null);

            return;
        }

        _sdk = OpenTelemetrySdk.Create(builder => Configure(builder, settings, endpoint));
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// Is the telemetry exported?
    /// </summary>
    public bool IsExporting => _sdk != null;

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Starts the telemetry and initializes the <see cref="LoggingService"/>
    /// </summary>
    /// <param name="serviceName">Name of the service</param>
    /// <returns>Telemetry, which exports the remaining data when it is disposed</returns>
    public static TelemetryService Start(string serviceName)
    {
        // Reading the configuration can already write log entries
        LoggingService.Initialize();

        var telemetry = new TelemetryService(TelemetrySettings.FromConfiguration(serviceName));

        LoggingService.Initialize(telemetry._sdk?.GetLoggerFactory().CreateLogger<LoggingService>());

        return telemetry;
    }

    /// <summary>
    /// Exports the log entries of a host as well
    /// </summary>
    /// <param name="builder">Logging builder of the host</param>
    public void AddTo(ILoggingBuilder builder)
    {
        if (_sdk != null)
        {
            builder.AddProvider(new TelemetryLoggerProvider(_sdk.GetLoggerFactory()));
        }
    }

    /// <summary>
    /// Configure OpenTelemetry
    /// </summary>
    /// <param name="builder">Builder</param>
    /// <param name="settings">Settings</param>
    /// <param name="endpoint">OTLP endpoint</param>
    private static void Configure(IOpenTelemetryBuilder builder, TelemetrySettings settings, Uri endpoint)
    {
        // The callers filter their log entries
        builder.Services.AddLogging(logging => logging.SetMinimumLevel(LogLevel.Trace));
        builder.Services.Configure<OpenTelemetryLoggerOptions>(options => options.IncludeFormattedMessage = true);

        // The redacting processors have to be added before the exporters
        builder.ConfigureResource(resource => ConfigureResource(resource, settings))
               .WithTracing(tracing => tracing.AddAspNetCoreInstrumentation()
                                              .AddHttpClientInstrumentation()
                                              .AddProcessor(new SecretRedactingActivityProcessor())
                                              .AddOtlpExporter(ConfigureExporter))
               .WithMetrics(metrics => metrics.AddAspNetCoreInstrumentation()
                                              .AddHttpClientInstrumentation()
                                              .AddOtlpExporter(ConfigureExporter))
               .WithLogging(logging => logging.AddProcessor(new SecretRedactingLogProcessor())
                                              .AddOtlpExporter(ConfigureExporter));

        void ConfigureExporter(OtlpExporterOptions options)
        {
            options.Endpoint = endpoint;
            options.Protocol = OtlpExportProtocol.Grpc;
        }
    }

    /// <summary>
    /// Configure the attributes which describe the service
    /// </summary>
    /// <param name="resource">Resource builder</param>
    /// <param name="settings">Settings</param>
    private static void ConfigureResource(ResourceBuilder resource, TelemetrySettings settings)
    {
        resource.AddService(settings.ServiceName, "Scruffy", settings.Version, false, settings.Instance);

        if (string.IsNullOrWhiteSpace(settings.Environment) == false)
        {
            resource.AddAttributes([new KeyValuePair<string, object>("deployment.environment.name", settings.Environment)]);
        }
    }

    #endregion // Methods

    #region IDisposable

    /// <inheritdoc/>
    public void Dispose()
    {
        _sdk?.Dispose();
    }

    #endregion // IDisposable
}