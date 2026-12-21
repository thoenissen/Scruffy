using System;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;

using Discord;
using Discord.Rest;
using Discord.WebSocket;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Minio;
using Minio.AspNetCore;

using OpenTelemetry.Exporter;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

using Scruffy.Data.Entity;
using Scruffy.Data.Entity.Tables.CoreData;
using Scruffy.Data.Entity.Tables.Web;
using Scruffy.Services.Core;
using Scruffy.Services.Core.Localization;
using Scruffy.Services.GuildWars2.DpsReports;
using Scruffy.Services.Raid;
using Scruffy.Services.WebApi;
using Scruffy.WebApp.Components;
using Scruffy.WebApp.Components.Account;
using Scruffy.WebApp.Components.Services.DpsReports;
using Scruffy.WebApp.Services;

namespace Scruffy.WebApp;

/// <summary>
/// Main application
/// </summary>
public class Program
{
    #region Methods

    /// <summary>
    /// Main entry
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public static async Task Main()
    {
        var builder = WebApplication.CreateBuilder();

        builder.Services.AddHttpClient();
        builder.Services.AddRazorComponents()
                        .AddInteractiveServerComponents();
        builder.Services.AddCascadingAuthenticationState();
        builder.Services.AddScoped<IdentityRedirectManager>();
        builder.Services.AddScoped<AuthenticationStateProvider, IdentityRevalidatingAuthenticationStateProvider>();

        if (ConfigurationService.IsMaintenanceMode == false)
        {
            ConfigureOpenTelemetry(builder);

            builder.Services.AddMinio(options =>
                                      {
                                          options.Endpoint = ConfigurationService.GetEntry("SCRUFFY_MINIO_ENDPOINT")!;
                                          options.ConfigureClient(client =>
                                                                  {
                                                                      client.WithCredentials(ConfigurationService.GetEntry("SCRUFFY_MINIO_ACCESS_KEY")!,
                                                                                             ConfigurationService.GetEntry("SCRUFFY_MINIO_SECRET_KEY")!)
                                                                            .WithSSL(false)
                                                                            .WithRegion(ConfigurationService.GetEntry("SCRUFFY_MINIO_REGION"));
                                                                  });
                                      });

            var redisConnectionString = ConfigurationService.GetEntry("SCRUFFY_REDIS_CONNECTION_STRING");

            if (string.IsNullOrWhiteSpace(redisConnectionString) == false)
            {
                builder.Services.AddStackExchangeRedisCache(opts =>
                                                            {
                                                                opts.Configuration = redisConnectionString;
                                                                opts.InstanceName = "Scruffy.WebApp";
                                                            });
            }
        }

        builder.Services.AddHybridCache();

        builder.Services.AddTransient<RepositoryFactory>();
        builder.Services.AddTransient<DpsReportVisualizer>();
        builder.Services.AddTransient<DpsReportProcessor>();
        builder.Services.AddTransient<DpsReportsMetaImporter>();
        builder.Services.AddTransient<DpsReportReportGenerator>();
        builder.Services.AddTransient<RaidMessageBuilder>();
        builder.Services.AddTransient<RaidRolesService>();

        var discordBotBaseUrl = ConfigurationService.GetEntry("SCRUFFY_DISCORD_BOT_BASE_URL");

        if (string.IsNullOrWhiteSpace(discordBotBaseUrl) == false)
        {
            builder.Services.AddHttpClient("DiscordBot",
                                           client => client.BaseAddress = new Uri(discordBotBaseUrl));
        }

        builder.Services.AddTransient<DiscordBotConnector>();

        var locationService = new LocalizationService();

        builder.Services.AddSingleton(locationService);

        var discordClient = new DiscordSocketClient(new DiscordSocketConfig
                                                    {
                                                        GatewayIntents = GatewayIntents.AllUnprivileged
                                                    });

        await discordClient.LoginAsync(TokenType.Bot, ConfigurationService.GetEntry("SCRUFFY_DISCORD_TOKEN")!)
                           .ConfigureAwait(false);

        await discordClient.StartAsync()
                           .ConfigureAwait(false);

        builder.Services.AddSingleton(discordClient);
        builder.Services.AddSingleton<IDiscordClient>(discordClient);

        if (ConfigurationService.IsMaintenanceMode == false)
        {
            var persistenceDirectory = ConfigurationService.GetEntry("SCRUFFY_PERSISTENCE_DIRECTORY");

            if (string.IsNullOrWhiteSpace(persistenceDirectory) == false)
            {
                builder.Services.AddDataProtection()
                                .PersistKeysToFileSystem(new DirectoryInfo(persistenceDirectory))
                                .SetApplicationName("Scruffy.WebApp");
            }
        }

        ConfigureAuthentication(builder);

        builder.Services.AddDbContext<ScruffyDbContext>();
        builder.Services.AddQuickGridEntityFrameworkAdapter();
        builder.Services.AddDatabaseDeveloperPageExceptionFilter();
        builder.Services.AddIdentityCore<UserEntity>()
                        .AddRoles<RoleEntity>()
                        .AddEntityFrameworkStores<ScruffyDbContext>()
                        .AddSignInManager()
                        .AddDefaultTokenProviders();

        var app = builder.Build();

        await locationService.Initialize(app.Services)
                             .ConfigureAwait(false);

        ConfigureRequestPipeline(app);

        await app.RunAsync()
                 .ConfigureAwait(false);
    }

    /// <summary>
    /// Configure the telemetry if an endpoint is configured
    /// </summary>
    /// <param name="builder">Application builder</param>
    private static void ConfigureOpenTelemetry(WebApplicationBuilder builder)
    {
        var openTelemetryEndpoint = ConfigurationService.GetEntry("SCRUFFY_OPENTELEMETRY_ENDPOINT");
        var openTelemetryInstance = ConfigurationService.GetEntry("SCRUFFY_OPENTELEMETRY_INSTANCE");

        if (string.IsNullOrWhiteSpace(openTelemetryEndpoint) == false
            && string.IsNullOrWhiteSpace(openTelemetryInstance) == false)
        {
            var resourceBuilder = ResourceBuilder.CreateDefault()
                                                 .AddService("Scruffy.WebApp", "Scruffy", Assembly.GetExecutingAssembly().GetName().Version!.ToString(), false, openTelemetryInstance);

            builder.Services.AddOpenTelemetry()
                            .WithTracing(tracerProviderBuilder =>
                                         {
                                             tracerProviderBuilder.SetResourceBuilder(resourceBuilder)
                                                                  .AddAspNetCoreInstrumentation()
                                                                  .AddHttpClientInstrumentation()
                                                                  .AddOtlpExporter(otlpOptions =>
                                                                                   {
                                                                                       otlpOptions.Endpoint = new Uri(openTelemetryEndpoint);
                                                                                       otlpOptions.Protocol = OtlpExportProtocol.Grpc;
                                                                                   });
                                         })
                            .WithMetrics(meterProviderBuilder =>
                                         {
                                             meterProviderBuilder.SetResourceBuilder(resourceBuilder)
                                                                 .AddAspNetCoreInstrumentation()
                                                                 .AddHttpClientInstrumentation()
                                                                 .AddOtlpExporter(otlpOptions =>
                                                                                  {
                                                                                      otlpOptions.Endpoint = new Uri(openTelemetryEndpoint);
                                                                                      otlpOptions.Protocol = OtlpExportProtocol.Grpc;
                                                                                  });
                                         })
                            .WithLogging(loggingProviderBuilder =>
                                         {
                                             loggingProviderBuilder.SetResourceBuilder(resourceBuilder)
                                                                   .AddOtlpExporter(otlpOptions =>
                                                                                    {
                                                                                        otlpOptions.Endpoint = new Uri(openTelemetryEndpoint);
                                                                                        otlpOptions.Protocol = OtlpExportProtocol.Grpc;
                                                                                    });
                                         });
        }
    }

    /// <summary>
    /// Configure the authentication
    /// </summary>
    /// <param name="builder">Application builder</param>
    private static void ConfigureAuthentication(WebApplicationBuilder builder)
    {
        builder.Services.AddAuthentication(options =>
                                           {
                                               options.DefaultScheme = IdentityConstants.ApplicationScheme;
                                               options.DefaultSignInScheme = IdentityConstants.ExternalScheme;
                                           })
                        .AddDiscord(options =>
                                    {
                                        options.ClientId = ConfigurationService.GetEntry("SCRUFFY_DISCORD_OAUTH_CLIENT_ID")!;
                                        options.ClientSecret = ConfigurationService.GetEntry("SCRUFFY_DISCORD_OAUTH_CLIENT_SECRET")!;

                                        if (ConfigurationService.IsMaintenanceMode)
                                        {
                                            options.CorrelationCookie.SameSite = SameSiteMode.Lax;
                                            options.CorrelationCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                                        }

                                        options.Events.OnRemoteFailure = context =>
                                                                         {
                                                                             context.Response.Redirect("/");
                                                                             context.HandleResponse();

                                                                             return Task.CompletedTask;
                                                                         };
                                    })
                        .AddIdentityCookies();
    }

    /// <summary>
    /// Configure the middleware and the endpoints
    /// </summary>
    /// <param name="app">Application</param>
    private static void ConfigureRequestPipeline(WebApplication app)
    {
        if (ConfigurationService.IsMaintenanceMode)
        {
            var forwardedHeadersOptions = new ForwardedHeadersOptions
                                          {
                                              ForwardedHeaders = ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost
                                          };

            forwardedHeadersOptions.KnownIPNetworks.Clear();
            forwardedHeadersOptions.KnownProxies.Clear();

            app.UseForwardedHeaders(forwardedHeadersOptions);
        }

        if (app.Environment.IsDevelopment() == false
            && ConfigurationService.IsMaintenanceMode == false)
        {
            app.UseHttpsRedirection();
        }

        app.UseRouting();
        app.MapStaticAssets();

        if (app.Environment.IsDevelopment())
        {
            app.UseMigrationsEndPoint();
        }
        else
        {
            app.UseExceptionHandler("/Error");
        }

        app.UseAuthentication();
        app.UseAuthorization();
        app.UseAntiforgery();
        app.MapRazorComponents<App>()
           .AddInteractiveServerRenderMode();
        app.MapAdditionalIdentityEndpoints();
    }

    #endregion // Methods
}