using System.Net;
using System.Text.RegularExpressions;
using Amazon.Runtime;
using Amazon.S3;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace QimErp.Shared.Common.Help;

public sealed class HelpRegistryReadOptions
{
    public const string SectionName = "HelpRegistry";

    private static readonly Regex BucketPattern = new("^[a-z0-9][a-z0-9-]{1,61}[a-z0-9]\\z", RegexOptions.Compiled);

    public string Bucket { get; set; } = string.Empty;
    public string ServiceUrl { get; set; } = string.Empty;
    public string AccessKey { get; set; } = string.Empty;
    public string SecretKey { get; set; } = string.Empty;
    public string ReleasePrefix { get; set; } = "releases/";
    public string PointerKey { get; set; } = "active.json";
    public int MaxObjectBytes { get; set; } = 2 * 1024 * 1024;

    public bool IsDedicatedBucketValid()
    {
        if (string.IsNullOrWhiteSpace(Bucket))
            return true;

        var trimmed = Bucket.Trim();
        return BucketPattern.IsMatch(trimmed) && trimmed is not ("qimerp-bucket" or "qface-standards");
    }

    public string NormalizedReleasePrefix
    {
        get
        {
            var clean = string.IsNullOrWhiteSpace(ReleasePrefix) ? "releases/" : ReleasePrefix.Trim().TrimStart('/');
            return clean.EndsWith('/') ? clean : clean + "/";
        }
    }

    public string NormalizedPointerKey =>
        string.IsNullOrWhiteSpace(PointerKey) ? "active.json" : PointerKey.Trim().TrimStart('/');
}

public sealed record HelpPublishedAsset(byte[] Bytes, string ContentType, bool IsImmutable);

public enum HelpReadStatus { Ok, InvalidPath, ForbiddenPath, NotConfigured, NotFound, TooLarge, Unavailable }

public sealed record HelpReadResult(HelpReadStatus Status, HelpPublishedAsset? Asset = null, string? ErrorMessage = null);

public interface IHelpRegistryReader
{
    Task<HelpReadResult> ReadPublishedAsync(string relativePath, CancellationToken ct = default);
}

/// <summary>Shared read-only Cloudflare R2 client for immutable help releases so any QimERP service can read R2 directly without cross-DB or cross-service calls.</summary>
public sealed class R2HelpRegistryReader : IHelpRegistryReader, IDisposable
{
    private readonly AmazonS3Client? _client;
    private readonly HelpRegistryReadOptions _options;
    private readonly string _bucket;

    public R2HelpRegistryReader(IOptions<HelpRegistryReadOptions> options)
    {
        _options = options.Value;
        _bucket = _options.Bucket.Trim();

        if (_options.IsDedicatedBucketValid()
            && !string.IsNullOrWhiteSpace(_bucket)
            && Uri.TryCreate(_options.ServiceUrl, UriKind.Absolute, out var endpoint)
            && endpoint.Scheme == Uri.UriSchemeHttps
            && endpoint.IsDefaultPort
            && endpoint.UserInfo.Length == 0
            && endpoint.PathAndQuery == "/"
            && endpoint.Fragment.Length == 0
            && !string.IsNullOrWhiteSpace(_options.AccessKey)
            && !string.IsNullOrWhiteSpace(_options.SecretKey))
        {
            _client = new AmazonS3Client(
                new BasicAWSCredentials(_options.AccessKey, _options.SecretKey),
                new AmazonS3Config
                {
                    ServiceURL = endpoint.AbsoluteUri,
                    AuthenticationRegion = "auto",
                    ForcePathStyle = true,
                    SignatureVersion = "4"
                });
        }
    }

    public async Task<HelpReadResult> ReadPublishedAsync(string relativePath, CancellationToken ct = default)
    {
        var key = (relativePath ?? string.Empty).Trim().TrimStart('/');
        if (string.IsNullOrWhiteSpace(key) || key.Contains("..", StringComparison.Ordinal))
            return new HelpReadResult(HelpReadStatus.InvalidPath, ErrorMessage: "Invalid help content path.");

        var isPointer = key == _options.NormalizedPointerKey;
        var isRelease = key.StartsWith(_options.NormalizedReleasePrefix, StringComparison.Ordinal);
        if (!isPointer && !isRelease)
            return new HelpReadResult(HelpReadStatus.ForbiddenPath, ErrorMessage: "Only published help releases are readable.");

        if (_client is null)
            return new HelpReadResult(HelpReadStatus.NotConfigured, ErrorMessage: "Help registry storage is not configured.");

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));

        try
        {
            using var response = await _client.GetObjectAsync(_bucket, key, timeout.Token);
            if (response.ContentLength > _options.MaxObjectBytes)
                return new HelpReadResult(HelpReadStatus.TooLarge, ErrorMessage: "Help object exceeds size limit.");

            using var body = new MemoryStream();
            var buffer = new byte[65536];
            int read;
            while ((read = await response.ResponseStream.ReadAsync(buffer, timeout.Token)) > 0)
            {
                if (body.Length + read > _options.MaxObjectBytes)
                    return new HelpReadResult(HelpReadStatus.TooLarge, ErrorMessage: "Help object exceeds size limit.");
                body.Write(buffer, 0, read);
            }

            return new HelpReadResult(
                HelpReadStatus.Ok,
                new HelpPublishedAsset(
                    body.ToArray(),
                    response.Headers.ContentType ?? "application/json; charset=utf-8",
                    isRelease));
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return new HelpReadResult(HelpReadStatus.NotFound, ErrorMessage: "Help content not found.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            return new HelpReadResult(HelpReadStatus.Unavailable, ErrorMessage: "Help content storage is temporarily unavailable.");
        }
    }

    public void Dispose() => _client?.Dispose();
}

public static class HelpRegistryReaderExtensions
{
    public static IServiceCollection AddHelpRegistryReader(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<HelpRegistryReadOptions>()
            .Bind(configuration.GetSection(HelpRegistryReadOptions.SectionName))
            .Validate(o => o.IsDedicatedBucketValid(), "HelpRegistry:Bucket must be a dedicated R2 bucket name (not qimerp-bucket or qface-standards).")
            .ValidateOnStart();
        services.AddSingleton<IHelpRegistryReader, R2HelpRegistryReader>();
        return services;
    }
}
