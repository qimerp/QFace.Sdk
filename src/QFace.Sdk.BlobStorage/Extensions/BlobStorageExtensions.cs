using Amazon;
using Amazon.Runtime;
using Amazon.S3;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using QFace.Sdk.BlobStorage.Models;

namespace QFace.Sdk.BlobStorage.Extensions;

public static class BlobStorageExtensions
{
    public static IServiceCollection AddBlobStorageServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<BlobStorageOptions>(configuration.GetSection("BlobStorage"));
        services.AddSingleton<BlobStorageServicesMarker>();

        services.AddSingleton<IAmazonS3>(sp => CreateS3Client(sp));
        services.AddScoped<IImageResizeService, ImageResizeService>();
        services.AddScoped<IFileUploadService, FileUploadService>();

        return services;
    }

    private static IAmazonS3 CreateS3Client(IServiceProvider serviceProvider)
    {
        var options = serviceProvider.GetRequiredService<IOptions<BlobStorageOptions>>().Value;
        var loggerFactory = serviceProvider.GetRequiredService<ILoggerFactory>();
        var logger = loggerFactory.CreateLogger("BlobStorageExtensions");

        try
        {
            logger.LogInformation("Configuring blob storage services...");

            var serviceUrl = options.ServiceURL;
            var accessKey = options.Credentials?.AccessKey;
            var secretKey = options.Credentials?.SecretKey;
            var region = options.Region ?? "us-east-1";
            var provider = ParseProviderType(options.Provider ?? "DigitalOcean", logger);

            // DigitalOcean uses virtual-hosted style; R2/MinIO/Generic need path-style.
            var isDigitalOcean = provider == S3Provider.DigitalOcean ||
                (!string.IsNullOrEmpty(serviceUrl) &&
                 serviceUrl.Contains("digitaloceanspaces.com", StringComparison.OrdinalIgnoreCase));
            var isCloudflareR2 = provider == S3Provider.CloudflareR2
                || (!string.IsNullOrEmpty(serviceUrl)
                    && serviceUrl.Contains("r2.cloudflarestorage.com", StringComparison.OrdinalIgnoreCase));
            var forcePathStyle = isCloudflareR2
                || (!isDigitalOcean && (options.ForcePathStyle || provider is S3Provider.MinIO or S3Provider.Generic));

            // R2 rejects SigV2; older AWSSDK builds fall back to V2 on custom endpoints unless this is set.
            AWSConfigsS3.UseSignatureVersion4 = true;

            logger.LogInformation("Blob Storage Configuration: Provider={Provider}, ServiceURL={ServiceUrl}, Region={Region}, ForcePathStyle={ForcePathStyle}, IsDigitalOcean={IsDigitalOcean}",
                provider, serviceUrl, region, forcePathStyle, isDigitalOcean);

            AWSCredentials credentials = null;
            if (!string.IsNullOrEmpty(accessKey) && !string.IsNullOrEmpty(secretKey))
            {
                credentials = new BasicAWSCredentials(accessKey, secretKey);
                logger.LogInformation("Using BasicAWSCredentials with provided access and secret keys");
            }

            // For R2 set ServiceURL + AuthenticationRegion only; adding RegionEndpoint makes older AWSSDK presign with SigV2 (R2 401).
            var clientConfig = new AmazonS3Config
            {
                ForcePathStyle = forcePathStyle,
                SignatureVersion = "4",
                SignatureMethod = SigningAlgorithm.HmacSHA256,
                AuthenticationRegion = region
            };
            if (!isCloudflareR2)
                clientConfig.RegionEndpoint = RegionEndpoint.GetBySystemName(region);

            if (!string.IsNullOrEmpty(serviceUrl))
            {
                clientConfig.ServiceURL = serviceUrl;

                if (isDigitalOcean && Uri.TryCreate(serviceUrl, UriKind.Absolute, out var uri))
                {
                    if (uri.Scheme == "http")
                    {
                        var builder = new UriBuilder(uri) { Scheme = "https" };
                        clientConfig.ServiceURL = builder.Uri.ToString();
                        logger.LogInformation("Converted Digital Ocean service URL to HTTPS: {ServiceUrl}", clientConfig.ServiceURL);
                    }
                }

                logger.LogInformation("Using custom service URL: {ServiceUrl}", clientConfig.ServiceURL);
            }
            else
            {
                switch (provider)
                {
                    case S3Provider.DigitalOcean:
                        clientConfig.ServiceURL = $"https://{region}.digitaloceanspaces.com";
                        break;
                    case S3Provider.Backblaze:
                        clientConfig.ServiceURL = "https://s3.us-west-001.backblazeb2.com";
                        break;
                    case S3Provider.Wasabi:
                        clientConfig.ServiceURL = $"https://s3.{region}.wasabisys.com";
                        break;
                    case S3Provider.MinIO:
                        throw new ArgumentException("ServiceURL is required for MinIO provider");
                    case S3Provider.CloudflareR2:
                        throw new ArgumentException("ServiceURL is required for Cloudflare R2 provider");
                    case S3Provider.AWS:
                        break;
                    case S3Provider.Generic when string.IsNullOrEmpty(serviceUrl):
                        throw new ArgumentException("ServiceURL is required for Generic S3 provider");
                    default:
                        throw new ArgumentOutOfRangeException();
                }

                logger.LogInformation("Using provider-specific service URL: {ServiceUrl}", clientConfig.ServiceURL);
            }

            if (credentials != null)
            {
                logger.LogInformation("Creating S3 client with custom credentials");
                return new AmazonS3Client(credentials, clientConfig);
            }

            logger.LogInformation("Creating S3 client with default credentials");
            return new AmazonS3Client(clientConfig);

        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error configuring blob storage services");
            throw;
        }
    }

    private static S3Provider ParseProviderType(string providerString, ILogger logger)
    {
        if (string.Equals(providerString, "Cloudflare", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(providerString, "R2", StringComparison.OrdinalIgnoreCase))
        {
            return S3Provider.CloudflareR2;
        }

        if (Enum.TryParse<S3Provider>(providerString, true, out var provider))
        {
            return provider;
        }

        logger.LogWarning("Unknown S3 provider '{Provider}', defaulting to DigitalOcean", providerString);
        return S3Provider.DigitalOcean;
    }
}

/// <summary>Marker proving AddBlobStorageServices ran before AddTemplateServices.</summary>
public sealed class BlobStorageServicesMarker { }