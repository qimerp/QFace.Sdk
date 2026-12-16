using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;

namespace QimErp.Shared.Common.Notifications;

public static partial class OutboundWebhookUrlValidator
{
    public const int DefaultMaxErrorBodyLength = 512;
    public static readonly TimeSpan DefaultRequestTimeout = TimeSpan.FromSeconds(10);
    public static readonly TimeSpan DefaultConnectTimeout = TimeSpan.FromSeconds(5);

    private const int MaxErrorReadBytes = 2048;

    public static IReadOnlyList<string> SlackAllowedHosts { get; } =
    [
        "hooks.slack.com",
        "hooks.gov.slack.com",
    ];

    public static IReadOnlyList<string> TeamsAllowedHosts { get; } =
    [
        "*.webhook.office.com",
        "*.logic.azure.com",
        "*.powerplatform.com",
    ];

    public static IReadOnlyList<string> DiscordAllowedHosts { get; } =
    [
        "discord.com",
        "discordapp.com",
    ];

    public static IReadOnlyList<string>? GetAllowedHosts(NotificationProviderId providerId) =>
        providerId switch
        {
            NotificationProviderId.Slack => SlackAllowedHosts,
            NotificationProviderId.MicrosoftTeams => TeamsAllowedHosts,
            NotificationProviderId.Discord => DiscordAllowedHosts,
            _ => null,
        };

    public static bool TryValidateForProvider(
        NotificationProviderId providerId,
        string? url,
        out Uri? validatedUri,
        out string? error) =>
        TryValidate(url, out validatedUri, out error, GetAllowedHosts(providerId));

    public static bool TryValidate(
        string? url,
        out Uri? validatedUri,
        out string? error,
        IReadOnlyCollection<string>? allowedHostPatterns = null)
    {
        validatedUri = null;
        error = null;

        if (string.IsNullOrWhiteSpace(url))
        {
            error = "Target URL is required.";
            return false;
        }

        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri))
        {
            error = "Target URL must be a valid absolute URL.";
            return false;
        }

        if (!uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            error = "Target URL must use the HTTPS scheme.";
            return false;
        }

        // KeepDelimiter catches empty userinfo such as "https://@example.com/".
        if (!string.IsNullOrEmpty(uri.UserInfo)
            || uri.GetComponents(UriComponents.KeepDelimiter | UriComponents.UserInfo, UriFormat.Unescaped).Length > 0)
        {
            error = "Target URL must not contain embedded credentials.";
            return false;
        }

        // IdnHost normalizes Unicode IDNA dot separators (e.g. U+3002, U+FF0E, U+FF61) into ASCII labels.
        var normalizedHost = NormalizeHost(uri.IdnHost);
        if (string.IsNullOrWhiteSpace(normalizedHost))
        {
            error = "Target URL must include a valid host.";
            return false;
        }

        if (IPAddress.TryParse(normalizedHost, out var literalIp))
        {
            if (!IsPublicIpAddress(literalIp))
            {
                error = "Target URL must not reference a private, loopback, or non-public IP address.";
                return false;
            }
        }
        else if (uri.HostNameType is UriHostNameType.IPv4 or UriHostNameType.IPv6)
        {
            error = "Target URL contains an unsupported IP literal.";
            return false;
        }
        else if (IsBlockedHostname(normalizedHost))
        {
            error = $"Target host '{normalizedHost}' is not allowed.";
            return false;
        }

        if (allowedHostPatterns is { Count: > 0 } && !IsHostAllowed(normalizedHost, allowedHostPatterns))
        {
            error = $"Target host '{normalizedHost}' is not allowed for this notification provider.";
            return false;
        }

        validatedUri = uri;
        return true;
    }

    public static bool IsHostAllowed(string? host, IReadOnlyCollection<string> allowedHostPatterns)
    {
        var normalizedHost = NormalizeHost(host);
        if (string.IsNullOrWhiteSpace(normalizedHost) || allowedHostPatterns.Count == 0)
        {
            return false;
        }

        foreach (var rawPattern in allowedHostPatterns)
        {
            var pattern = NormalizeHost(rawPattern);
            if (string.IsNullOrWhiteSpace(pattern))
            {
                continue;
            }

            if (pattern.StartsWith("*.", StringComparison.Ordinal))
            {
                var suffix = pattern[1..];
                if (normalizedHost.Length > suffix.Length
                    && normalizedHost.EndsWith(suffix, StringComparison.Ordinal))
                {
                    var prefix = normalizedHost[..^suffix.Length];
                    if (prefix.Length > 0 && !prefix.StartsWith('.') && !prefix.EndsWith('.'))
                    {
                        return true;
                    }
                }
            }
            else if (normalizedHost.Equals(pattern, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    public static bool IsPublicIpAddress(IPAddress? address)
    {
        if (address is null)
        {
            return false;
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6 && address.ScopeId != 0)
        {
            return false;
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = address.GetAddressBytes();
            if (b[0] == 0) return false;                                 // 0.0.0.0/8 unspecified
            if (b[0] == 10) return false;                                // 10.0.0.0/8 RFC1918
            if (b[0] == 100 && b[1] >= 64 && b[1] <= 127) return false;  // 100.64.0.0/10 CGNAT
            if (b[0] == 127) return false;                               // 127.0.0.0/8 loopback
            if (b[0] == 169 && b[1] == 254) return false;                // 169.254.0.0/16 link-local / cloud metadata
            if (b[0] == 172 && b[1] >= 16 && b[1] <= 31) return false;   // 172.16.0.0/12 RFC1918
            if (b[0] == 192 && b[1] == 0 && b[2] == 0) return false;     // 192.0.0.0/24 IETF protocol assignments
            if (b[0] == 192 && b[1] == 0 && b[2] == 2) return false;     // 192.0.2.0/24 TEST-NET-1
            if (b[0] == 192 && b[1] == 88 && b[2] == 99) return false;   // 192.88.99.0/24 6to4 relay anycast
            if (b[0] == 192 && b[1] == 168) return false;                // 192.168.0.0/16 RFC1918
            if (b[0] == 198 && (b[1] == 18 || b[1] == 19)) return false; // 198.18.0.0/15 benchmarking
            if (b[0] == 198 && b[1] == 51 && b[2] == 100) return false;  // 198.51.100.0/24 TEST-NET-2
            if (b[0] == 203 && b[1] == 0 && b[2] == 113) return false;   // 203.0.113.0/24 TEST-NET-3
            if (b[0] >= 224) return false;                               // 224.0.0.0/4 multicast + 240.0.0.0/4 reserved/broadcast
            return true;
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            var b = address.GetAddressBytes();
            if (IsAllZero(b)) return false;                                                 // :: unspecified
            if (IPAddress.IPv6Loopback.Equals(address)) return false;                       // ::1 loopback
            if (IsAllZero(b.AsSpan(0, 12))) return false;                                   // ::a.b.c.d deprecated IPv4-compatible
            if (IsAllZero(b.AsSpan(0, 8)) && b[8] == 0xff && b[9] == 0xff && b[10] == 0x00 && b[11] == 0x00)
                return false;                                                               // ::ffff:0:0:0/96 SIIT IPv4-translated
            if (b[0] == 0xfe && (b[1] & 0xc0) == 0x80) return false;                        // fe80::/10 link-local
            if (b[0] == 0xfe && (b[1] & 0xc0) == 0xc0) return false;                        // fec0::/10 site-local
            if ((b[0] & 0xfe) == 0xfc) return false;                                        // fc00::/7 ULA
            if (b[0] == 0xff) return false;                                                 // ff00::/8 multicast
            if (b[0] == 0x01 && b[1] == 0x00 && IsAllZero(b.AsSpan(2, 6))) return false;    // 100::/64 discard-only
            if (b[0] == 0x20 && b[1] == 0x01 && b[2] == 0x00 && b[3] == 0x00) return false; // 2001::/32 Teredo
            if (b[0] == 0x20 && b[1] == 0x01 && b[2] == 0x00 && b[3] == 0x02 && b[4] == 0x00 && b[5] == 0x00)
                return false;                                                               // 2001:2::/48 benchmarking
            if (b[0] == 0x20 && b[1] == 0x01 && b[2] == 0x00 && (b[3] & 0xf0) == 0x10)
                return false;                                                               // 2001:10::/28 ORCHID
            if (b[0] == 0x20 && b[1] == 0x01 && b[2] == 0x00 && (b[3] & 0xf0) == 0x20)
                return false;                                                               // 2001:20::/28 ORCHIDv2
            if (b[0] == 0x20 && b[1] == 0x01 && b[2] == 0x0d && b[3] == 0xb8) return false; // 2001:db8::/32 documentation
            if (b[0] == 0x3f && b[1] == 0xff && (b[2] & 0xf0) == 0x00) return false;        // 3fff::/20 documentation

            // 2002::/16 6to4 embeds an IPv4 address in bytes 2..5.
            if (b[0] == 0x20 && b[1] == 0x02)
            {
                return IsPublicIpAddress(new IPAddress(b.AsSpan(2, 4)));
            }

            // 64:ff9b::/96 well-known NAT64 embeds IPv4 in bytes 12..15.
            if (b[0] == 0x00 && b[1] == 0x64 && b[2] == 0xff && b[3] == 0x9b && IsAllZero(b.AsSpan(4, 8)))
            {
                return IsPublicIpAddress(new IPAddress(b.AsSpan(12, 4)));
            }

            // 64:ff9b:1::/48 local-use NAT64.
            if (b[0] == 0x00 && b[1] == 0x64 && b[2] == 0xff && b[3] == 0x9b && b[4] == 0x00 && b[5] == 0x01)
            {
                return false;
            }

            return true;
        }

        return false;
    }

    public static SocketsHttpHandler CreateHardenedSocketsHttpHandler(TimeSpan? connectTimeout = null) =>
        CreateHardenedSocketsHttpHandler(
            static (host, ct) => Dns.GetHostAddressesAsync(host, ct),
            connectTimeout);

    internal static SocketsHttpHandler CreateHardenedSocketsHttpHandler(
        Func<string, CancellationToken, Task<IPAddress[]>> dnsResolver,
        TimeSpan? connectTimeout = null)
    {
        var effectiveConnectTimeout = connectTimeout ?? DefaultConnectTimeout;

        return new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            UseProxy = false,
            ConnectTimeout = effectiveConnectTimeout,
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            ConnectCallback = async (context, cancellationToken) =>
            {
                var requestScheme = context.InitialRequestMessage.RequestUri?.Scheme;
                if (!string.Equals(requestScheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
                {
                    throw new HttpRequestException("Outbound webhook connections must use the HTTPS scheme.");
                }

                var host = context.DnsEndPoint.Host;
                var normalizedHost = NormalizeHost(host);
                if (string.IsNullOrWhiteSpace(normalizedHost))
                {
                    throw new HttpRequestException("Outbound connection host is missing.");
                }

                IPAddress[] addresses;
                if (IPAddress.TryParse(normalizedHost, out var literalIp))
                {
                    addresses = [literalIp];
                }
                else
                {
                    if (IsBlockedHostname(normalizedHost))
                    {
                        throw new HttpRequestException($"Outbound connection to host '{host}' is not allowed.");
                    }

                    addresses = await dnsResolver(normalizedHost, cancellationToken);
                }

                if (addresses.Length == 0)
                {
                    throw new HttpRequestException($"Could not resolve any IP addresses for host '{host}'.");
                }

                // Reject if ANY resolved address is non-public to defeat DNS rebinding and mixed-record bypasses.
                foreach (var address in addresses)
                {
                    if (!IsPublicIpAddress(address))
                    {
                        throw new HttpRequestException(
                            $"Outbound connection to non-public IP address for host '{host}' is not allowed.");
                    }
                }

                var perAttemptTimeout = addresses.Length > 1
                    ? TimeSpan.FromMilliseconds(
                        Math.Min(
                            effectiveConnectTimeout.TotalMilliseconds,
                            Math.Max(250, effectiveConnectTimeout.TotalMilliseconds / addresses.Length)))
                    : effectiveConnectTimeout;

                Exception? lastException = null;
                foreach (var address in addresses)
                {
                    var targetAddress = address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
                    var socket = new Socket(targetAddress.AddressFamily, SocketType.Stream, ProtocolType.Tcp);

                    try
                    {
                        socket.NoDelay = true;
                        using var attemptCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                        attemptCts.CancelAfter(perAttemptTimeout);

                        await socket.ConnectAsync(
                            new IPEndPoint(targetAddress, context.DnsEndPoint.Port),
                            attemptCts.Token);
                        return new NetworkStream(socket, ownsSocket: true);
                    }
                    catch (Exception ex)
                    {
                        socket.Dispose();
                        if (cancellationToken.IsCancellationRequested)
                        {
                            throw;
                        }

                        lastException = ex;
                    }
                }

                throw new HttpRequestException(
                    $"Failed to connect to outbound host '{host}'.",
                    lastException);
            },
        };
    }

    public static async Task<string> ReadSanitizedErrorBodyAsync(
        HttpContent content,
        CancellationToken cancellationToken = default,
        int maxLength = DefaultMaxErrorBodyLength)
    {
        await using var stream = await content.ReadAsStreamAsync(cancellationToken);
        var buffer = new byte[MaxErrorReadBytes];
        var totalRead = 0;

        while (totalRead < buffer.Length)
        {
            var read = await stream.ReadAsync(
                buffer.AsMemory(totalRead, buffer.Length - totalRead),
                cancellationToken);
            if (read == 0)
            {
                break;
            }

            totalRead += read;
        }

        if (totalRead == 0)
        {
            return string.Empty;
        }

        var raw = Encoding.UTF8.GetString(buffer, 0, totalRead);
        return SanitizeErrorBody(raw, maxLength);
    }

    public static string SanitizeErrorBody(string? rawBody, int maxLength = DefaultMaxErrorBodyLength)
    {
        if (string.IsNullOrWhiteSpace(rawBody) || maxLength <= 0)
        {
            return string.Empty;
        }

        var preTruncateLimit = Math.Max(maxLength * 4, MaxErrorReadBytes);
        var boundedInput = rawBody.Length > preTruncateLimit
            ? rawBody[..preTruncateLimit]
            : rawBody;

        var normalized = ControlCharsRegex().Replace(boundedInput, " ").Trim();
        normalized = SecretKeyValueRegex().Replace(normalized, "${key}[REDACTED]");
        normalized = AuthSchemeTokenRegex().Replace(normalized, "$1 [REDACTED]");

        if (normalized.Length <= maxLength)
        {
            return normalized;
        }

        if (maxLength <= 3)
        {
            return normalized[..maxLength];
        }

        return string.Concat(normalized.AsSpan(0, maxLength - 3), "...");
    }

    private static string NormalizeHost(string? host)
    {
        if (string.IsNullOrWhiteSpace(host))
        {
            return string.Empty;
        }

        var trimmed = host.Trim();
        if (trimmed.StartsWith('[') && trimmed.EndsWith(']') && trimmed.Length > 2)
        {
            trimmed = trimmed[1..^1];
        }

        return trimmed.TrimEnd('.').ToLowerInvariant();
    }

    private static bool IsBlockedHostname(string normalizedHost) =>
        !normalizedHost.Contains('.')
        || normalizedHost == "localhost"
        || normalizedHost.EndsWith(".localhost", StringComparison.Ordinal)
        || normalizedHost == "local"
        || normalizedHost.EndsWith(".local", StringComparison.Ordinal)
        || normalizedHost == "internal"
        || normalizedHost.EndsWith(".internal", StringComparison.Ordinal)
        || normalizedHost == "localdomain"
        || normalizedHost.EndsWith(".localdomain", StringComparison.Ordinal)
        || normalizedHost == "home.arpa"
        || normalizedHost.EndsWith(".home.arpa", StringComparison.Ordinal);

    private static bool IsAllZero(ReadOnlySpan<byte> bytes)
    {
        foreach (var value in bytes)
        {
            if (value != 0)
            {
                return false;
            }
        }

        return true;
    }

    [GeneratedRegex(@"[\r\n\t\x00-\x1F\x7F]+", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex ControlCharsRegex();

    [GeneratedRegex(@"\b(Bearer|Basic)\s+[A-Za-z0-9\-._~+/]+=*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex AuthSchemeTokenRegex();

    [GeneratedRegex(@"(?<key>\b(?:authorization|[A-Za-z0-9_-]{0,32}(?:api[_-]?key|secret|token|password))\b""?\s*[:=]\s*)(?:""(?:\\.|[^""\\])*""|(?:Bearer|Basic)\s+\S+|[^\s,;}\&]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex SecretKeyValueRegex();
}
