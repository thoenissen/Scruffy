using Amazon.Runtime;
using Amazon.S3;

using Microsoft.Extensions.DependencyInjection;

using Scruffy.Services.Core;

namespace Scruffy.Services.GuildWars2.DpsReports;

/// <summary>
/// Registration of the <see cref="DpsReportCache"/> and its storage client
/// </summary>
public static class DpsReportCacheRegistration
{
    #region Methods

    /// <summary>
    /// Adds the <see cref="DpsReportCache"/>. In maintenance mode, there is no storage client and nothing is cached.
    /// </summary>
    /// <param name="services">Services</param>
    public static void AddDpsReportCache(this IServiceCollection services)
    {
        if (ConfigurationService.IsMaintenanceMode == false)
        {
            services.AddSingleton(_ => CreateClient(ConfigurationService.GetEntry("SCRUFFY_MINIO_ENDPOINT"),
                                                    ConfigurationService.GetEntry("SCRUFFY_MINIO_ACCESS_KEY"),
                                                    ConfigurationService.GetEntry("SCRUFFY_MINIO_SECRET_KEY"),
                                                    ConfigurationService.GetEntry("SCRUFFY_MINIO_REGION")));
        }

        // The client is resolved on access, because creating it fails with incomplete settings
        services.AddSingleton(provider => new DpsReportCache(provider.GetService<IAmazonS3>));
    }

    /// <summary>
    /// Creates the storage client
    /// </summary>
    /// <param name="endpoint">Host and port of the storage server, without a scheme</param>
    /// <param name="accessKey">Access key</param>
    /// <param name="secretKey">Secret key</param>
    /// <param name="region">Region</param>
    /// <returns>Client</returns>
    /// <exception cref="ArgumentException">A setting is missing</exception>
    public static IAmazonS3 CreateClient(string endpoint, string accessKey, string secretKey, string region)
    {
        // The SDK accepts empty values and would replace some of them with settings of the host
        ArgumentException.ThrowIfNullOrWhiteSpace(endpoint);
        ArgumentException.ThrowIfNullOrWhiteSpace(accessKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(secretKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(region);

        var config = new AmazonS3Config
                     {
                         ServiceURL = $"http://{endpoint}",
                         ForcePathStyle = true,
                         AuthenticationRegion = region,

                         // Not every S3-compatible server supports the default checksums
                         RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
                         ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,

                         // Without the storage, the reports are loaded from dps.report, so do not wait for it. By default, there is no timeout.
                         MaxErrorRetry = 0,
                         Timeout = TimeSpan.FromSeconds(30),

                         // Otherwise, these are read from the environment and the AWS profile of the host
                         DefaultConfigurationMode = DefaultConfigurationMode.Standard,
                         UseDualstackEndpoint = false,
                         UseFIPSEndpoint = false
                     };

        return new AmazonS3Client(new BasicAWSCredentials(accessKey, secretKey), config);
    }

    #endregion // Methods
}