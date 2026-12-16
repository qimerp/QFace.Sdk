using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using QimErp.Shared.Common.Notifications;
using QimErp.Shared.Common.Notifications.Extensions;
using QimErp.Shared.Common.Notifications.Models;
using QimErp.Shared.Common.Notifications.Providers;
using Xunit;

namespace QimErp.Shared.Common.Tests.Notifications;

public class OutboundWebhookUrlValidatorTests
{
    [Theory]
    [InlineData("https://hooks.example.com/events")]
    [InlineData("https://api.sms-provider.io:8443/v1/send")]
    [InlineData("https://93.184.216.34/webhook")]
    [InlineData("https://[2606:2800:220:1:248:1893:25c8:1946]/webhook")]
    public void TryValidate_ValidPublicHttpsUrl_Succeeds(string url)
    {
        var ok = OutboundWebhookUrlValidator.TryValidate(url, out var uri, out var error);

        ok.Should().BeTrue(error);
        uri.Should().NotBeNull();
        error.Should().BeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("/relative/path")]
    [InlineData("http://hooks.example.com/events")]
    [InlineData("ftp://hooks.example.com/events")]
    [InlineData("file:///etc/passwd")]
    public void TryValidate_NonHttpsOrMalformedUrl_Fails(string? url)
    {
        var ok = OutboundWebhookUrlValidator.TryValidate(url, out var uri, out var error);

        ok.Should().BeFalse();
        uri.Should().BeNull();
        error.Should().NotBeNullOrWhiteSpace();
    }

    [Theory]
    [InlineData("https://user:pass@hooks.example.com/events")]
    [InlineData("https://secret-token@hooks.example.com/events")]
    [InlineData("https://@hooks.example.com/events")]
    public void TryValidate_EmbeddedUserInfo_Fails(string url)
    {
        var ok = OutboundWebhookUrlValidator.TryValidate(url, out var uri, out var error);

        ok.Should().BeFalse();
        uri.Should().BeNull();
        error.Should().Contain("credentials");
    }

    [Theory]
    [InlineData("https://localhost/hook")]
    [InlineData("https://LOCALHOST./hook")]
    [InlineData("https://api.localhost/hook")]
    [InlineData("https://printer.local/hook")]
    [InlineData("https://metadata.google.internal/computeMetadata/v1/")]
    [InlineData("https://db.internal./hook")]
    [InlineData("https://redis/hook")]
    [InlineData("https://postgres:5432/hook")]
    [InlineData("https://host.localdomain/hook")]
    [InlineData("https://router.home.arpa/hook")]
    [InlineData("https://service\u3002local/hook")]
    [InlineData("https://service\uFF0Einternal/hook")]
    [InlineData("https://api\uFF61localhost/hook")]
    [InlineData("https://host\u3002localdomain/hook")]
    public void TryValidate_BlockedHostnamesAndUnicodeDots_Fails(string url)
    {
        var ok = OutboundWebhookUrlValidator.TryValidate(url, out var uri, out var error);

        ok.Should().BeFalse();
        uri.Should().BeNull();
        error.Should().NotBeNullOrWhiteSpace();
    }

    [Theory]
    [InlineData("https://127.0.0.1/hook")]
    [InlineData("https://127.255.255.254/hook")]
    [InlineData("https://0.0.0.0/hook")]
    [InlineData("https://10.0.0.1/hook")]
    [InlineData("https://172.16.0.1/hook")]
    [InlineData("https://172.31.255.254/hook")]
    [InlineData("https://192.168.1.1/hook")]
    [InlineData("https://169.254.169.254/latest/meta-data/")]
    [InlineData("https://100.64.0.1/hook")]
    [InlineData("https://100.127.255.254/hook")]
    [InlineData("https://192.0.2.1/hook")]
    [InlineData("https://192.88.99.1/hook")]
    [InlineData("https://198.51.100.1/hook")]
    [InlineData("https://203.0.113.1/hook")]
    [InlineData("https://224.0.0.1/hook")]
    [InlineData("https://255.255.255.255/hook")]
    [InlineData("https://[::1]/hook")]
    [InlineData("https://[::]/hook")]
    [InlineData("https://[fe80::1]/hook")]
    [InlineData("https://[fc00::1]/hook")]
    [InlineData("https://[fd12:3456:789a::1]/hook")]
    [InlineData("https://[ff02::1]/hook")]
    [InlineData("https://[::ffff:127.0.0.1]/hook")]
    [InlineData("https://[::ffff:10.0.0.1]/hook")]
    [InlineData("https://[::ffff:169.254.169.254]/hook")]
    [InlineData("https://[::ffff:192.168.1.10]/hook")]
    [InlineData("https://[::ffff:100.64.0.1]/hook")]
    [InlineData("https://[::ffff:0:127.0.0.1]/hook")]
    [InlineData("https://[::ffff:0:1.1.1.1]/hook")]
    [InlineData("https://[2001:db8::1]/hook")]
    [InlineData("https://[2001:2::1]/hook")]
    [InlineData("https://[2001:10::1]/hook")]
    [InlineData("https://[2001:20::1]/hook")]
    [InlineData("https://[3fff::1]/hook")]
    [InlineData("https://[3fff:0fff::1]/hook")]
    [InlineData("https://[2002:7f00:0001::1]/hook")]
    [InlineData("https://[64:ff9b::10.0.0.1]/hook")]
    [InlineData("https://[64:ff9b:1::1]/hook")]
    [InlineData("https://2130706433/hook")]
    public void TryValidate_NonPublicIpLiteral_Fails(string url)
    {
        var ok = OutboundWebhookUrlValidator.TryValidate(url, out var uri, out var error);

        ok.Should().BeFalse();
        uri.Should().BeNull();
        error.Should().NotBeNullOrWhiteSpace();
    }

    [Theory]
    [InlineData("1.1.1.1", true)]
    [InlineData("8.8.8.8", true)]
    [InlineData("93.184.216.34", true)]
    [InlineData("172.15.255.255", true)]
    [InlineData("172.32.0.1", true)]
    [InlineData("100.63.255.255", true)]
    [InlineData("100.128.0.1", true)]
    [InlineData("2606:4700:4700::1111", true)]
    [InlineData("3fff:1000::1", true)]
    [InlineData("::ffff:1.1.1.1", true)]
    [InlineData("127.0.0.1", false)]
    [InlineData("10.20.30.40", false)]
    [InlineData("172.20.0.1", false)]
    [InlineData("192.168.0.1", false)]
    [InlineData("169.254.169.254", false)]
    [InlineData("100.64.1.1", false)]
    [InlineData("192.0.2.1", false)]
    [InlineData("192.88.99.1", false)]
    [InlineData("198.51.100.1", false)]
    [InlineData("203.0.113.1", false)]
    [InlineData("0.0.0.0", false)]
    [InlineData("224.0.0.251", false)]
    [InlineData("240.0.0.1", false)]
    [InlineData("::", false)]
    [InlineData("::1", false)]
    [InlineData("fe80::1", false)]
    [InlineData("fc00::1", false)]
    [InlineData("fd00::1", false)]
    [InlineData("ff00::1", false)]
    [InlineData("::ffff:127.0.0.1", false)]
    [InlineData("::ffff:169.254.169.254", false)]
    [InlineData("::ffff:0:1.1.1.1", false)]
    [InlineData("::ffff:0:127.0.0.1", false)]
    [InlineData("2001:db8::1", false)]
    [InlineData("2001:2::1", false)]
    [InlineData("2001:10::1", false)]
    [InlineData("2001:20::1", false)]
    [InlineData("3fff::1", false)]
    [InlineData("3fff:0fff::1", false)]
    public void IsPublicIpAddress_ClassifiesAddressesAccurately(string ip, bool expectedPublic)
    {
        OutboundWebhookUrlValidator.IsPublicIpAddress(IPAddress.Parse(ip)).Should().Be(expectedPublic);
    }

    [Fact]
    public void IsPublicIpAddress_RejectsIpv6WithNonZeroScopeId()
    {
        var scoped = IPAddress.Parse("2606:4700:4700::1111");
        scoped.ScopeId = 1;

        OutboundWebhookUrlValidator.IsPublicIpAddress(scoped).Should().BeFalse();
    }

    [Theory]
    [InlineData(NotificationProviderId.Slack, "https://hooks.slack.com/services/T00/B00/XXX", true)]
    [InlineData(NotificationProviderId.Slack, "https://hooks.gov.slack.com/services/T00/B00/XXX", true)]
    [InlineData(NotificationProviderId.Slack, "https://evil.slack.com/services/T00/B00/XXX", false)]
    [InlineData(NotificationProviderId.Slack, "https://hooks.slack.com.evil.com/services/x", false)]
    [InlineData(NotificationProviderId.MicrosoftTeams, "https://contoso.webhook.office.com/webhookb2/abc", true)]
    [InlineData(NotificationProviderId.MicrosoftTeams, "https://prod-01.westeurope.logic.azure.com/workflows/abc", true)]
    [InlineData(NotificationProviderId.MicrosoftTeams, "https://env123.api.powerplatform.com/powerautomate/abc", true)]
    [InlineData(NotificationProviderId.MicrosoftTeams, "https://webhook.office.com/webhookb2/abc", false)]
    [InlineData(NotificationProviderId.MicrosoftTeams, "https://evilwebhook.office.com/webhookb2/abc", false)]
    [InlineData(NotificationProviderId.MicrosoftTeams, "https://example.com/webhook", false)]
    [InlineData(NotificationProviderId.Discord, "https://discord.com/api/webhooks/123/abc", true)]
    [InlineData(NotificationProviderId.Discord, "https://discordapp.com/api/webhooks/123/abc", true)]
    [InlineData(NotificationProviderId.Discord, "https://evil.discord.com/api/webhooks/123/abc", false)]
    [InlineData(NotificationProviderId.Webhook, "https://hooks.customer.example.com/qimerp", true)]
    [InlineData(NotificationProviderId.Sms, "https://sms.customer.example.com/send", true)]
    public void TryValidateForProvider_EnforcesProviderHostAllowlists(
        NotificationProviderId providerId,
        string url,
        bool expectedValid)
    {
        var ok = OutboundWebhookUrlValidator.TryValidateForProvider(providerId, url, out _, out _);

        ok.Should().Be(expectedValid);
    }

    [Fact]
    public void CreateHardenedSocketsHttpHandler_DisablesAutoRedirectCookiesAndProxy()
    {
        using var handler = OutboundWebhookUrlValidator.CreateHardenedSocketsHttpHandler();

        handler.AllowAutoRedirect.Should().BeFalse();
        handler.UseCookies.Should().BeFalse();
        handler.UseProxy.Should().BeFalse();
        handler.ConnectCallback.Should().NotBeNull();
    }

    [Fact]
    public async Task ConnectCallback_RejectsHttpSchemeDowngrade()
    {
        var dnsCalled = false;
        using var handler = OutboundWebhookUrlValidator.CreateHardenedSocketsHttpHandler(
            (_, _) =>
            {
                dnsCalled = true;
                return Task.FromResult(new[] { IPAddress.Parse("93.184.216.34") });
            });
        using var client = new HttpClient(handler);

        var act = async () => await client.PostAsync("http://hooks.example.com/hook", new StringContent("{}"));

        await act.Should().ThrowAsync<HttpRequestException>()
            .WithMessage("*HTTPS*");
        dnsCalled.Should().BeFalse();
    }

    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("169.254.169.254")]
    [InlineData("10.0.0.5")]
    [InlineData("::1")]
    public async Task ConnectCallback_RejectsDnsRebindingToNonPublicIp(string resolvedIp)
    {
        using var handler = OutboundWebhookUrlValidator.CreateHardenedSocketsHttpHandler(
            (_, _) => Task.FromResult(new[] { IPAddress.Parse(resolvedIp) }));
        using var client = new HttpClient(handler);

        var act = async () => await client.PostAsync("https://rebind.example.com/hook", new StringContent("{}"));

        await act.Should().ThrowAsync<HttpRequestException>()
            .WithMessage("*non-public IP*");
    }

    [Fact]
    public async Task ConnectCallback_RejectsMixedPublicAndPrivateDnsRecords()
    {
        using var handler = OutboundWebhookUrlValidator.CreateHardenedSocketsHttpHandler(
            (_, _) => Task.FromResult(new[]
            {
                IPAddress.Parse("93.184.216.34"),
                IPAddress.Parse("10.0.0.10"),
            }));
        using var client = new HttpClient(handler);

        var act = async () => await client.PostAsync("https://mixed.example.com/hook", new StringContent("{}"));

        await act.Should().ThrowAsync<HttpRequestException>()
            .WithMessage("*non-public IP*");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AddNotificationChannelProviders_StripsDefaultServiceDiscoveryAndResilienceHandlers(
        bool registerDefaultsBeforeProviders)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        services.AddLogging();
        services.AddServiceDiscovery();
        services.AddHttpClient("regular-default-client");

        if (registerDefaultsBeforeProviders)
        {
            services.ConfigureHttpClientDefaults(http =>
            {
                http.AddStandardResilienceHandler();
                http.AddServiceDiscovery();
            });
            services.AddNotificationChannelProviders();
        }
        else
        {
            services.AddNotificationChannelProviders();
            services.ConfigureHttpClientDefaults(http =>
            {
                http.AddStandardResilienceHandler();
                http.AddServiceDiscovery();
            });
        }

        using var provider = services.BuildServiceProvider();
        var clientFactory = provider.GetRequiredService<IHttpClientFactory>();
        var handlerFactory = provider.GetRequiredService<IHttpMessageHandlerFactory>();

        // Sanity check that ConfigureHttpClientDefaults actually attached handlers to regular clients.
        using (var regularHandler = handlerFactory.CreateHandler("regular-default-client"))
        {
            var regularTypes = CollectHandlerChain(regularHandler);
            regularTypes.Should().Contain(t =>
                t.FullName != null && t.FullName.Contains("Resilience", StringComparison.OrdinalIgnoreCase));
            regularTypes.Should().Contain(t =>
                t.FullName != null && t.FullName.Contains("ServiceDiscovery", StringComparison.OrdinalIgnoreCase));
        }

        foreach (var clientName in new[]
        {
            nameof(WebhookBasedNotificationProvider),
            nameof(SmsNotificationProvider),
        })
        {
            using var client = clientFactory.CreateClient(clientName);
            client.Timeout.Should().Be(OutboundWebhookUrlValidator.DefaultRequestTimeout);

            using var handlerChain = handlerFactory.CreateHandler(clientName);
            var handlerTypes = CollectHandlerChain(handlerChain);

            handlerTypes.Should().NotContain(t =>
                t.FullName != null && (
                    t.FullName.Contains("Resilience", StringComparison.OrdinalIgnoreCase)
                    || t.FullName.Contains("ServiceDiscovery", StringComparison.OrdinalIgnoreCase)));

            var terminalHandler = FindTerminalHandler(handlerChain);
            terminalHandler.Should().BeOfType<SocketsHttpHandler>();
            var sockets = (SocketsHttpHandler)terminalHandler;
            sockets.AllowAutoRedirect.Should().BeFalse();
            sockets.UseCookies.Should().BeFalse();
            sockets.UseProxy.Should().BeFalse();
            sockets.ConnectCallback.Should().NotBeNull();
        }
    }

    [Fact]
    public async Task WebhookProvider_BlocksUnsafeUrlBeforeSendingHttpRequest()
    {
        var recordingHandler = new RecordingHttpMessageHandler(HttpStatusCode.OK, "ok");
        var provider = new WebhookNotificationProvider(
            new FixedHttpClientFactory(recordingHandler),
            new CapturingLogger<WebhookNotificationProvider>());

        var result = await provider.SendAlertAsync(
            new AlertPayload { Title = "Test", Body = "Body" },
            new Dictionary<string, string> { ["webhookUrl"] = "http://169.254.169.254/latest/meta-data/" });

        result.Success.Should().BeFalse();
        recordingHandler.InvocationCount.Should().Be(0);
    }

    [Fact]
    public async Task SlackProvider_BlocksNonSlackHostBeforeSendingHttpRequest()
    {
        var recordingHandler = new RecordingHttpMessageHandler(HttpStatusCode.OK, "ok");
        var provider = new SlackNotificationProvider(
            new FixedHttpClientFactory(recordingHandler),
            new CapturingLogger<SlackNotificationProvider>());

        var result = await provider.SendAlertAsync(
            new AlertPayload { Title = "Test", Body = "Body" },
            new Dictionary<string, string> { ["webhookUrl"] = "https://attacker.example.com/collect" });

        result.Success.Should().BeFalse();
        recordingHandler.InvocationCount.Should().Be(0);
    }

    [Fact]
    public async Task SmsProvider_BlocksUnsafeUrlBeforeSendingHttpRequest()
    {
        var recordingHandler = new RecordingHttpMessageHandler(HttpStatusCode.OK, "ok");
        var provider = new SmsNotificationProvider(
            new FixedHttpClientFactory(recordingHandler),
            new CapturingLogger<SmsNotificationProvider>());

        var result = await provider.SendAlertAsync(
            new AlertPayload { Title = "Test", Body = "Body" },
            new Dictionary<string, string> { ["gatewayUrl"] = "https://127.0.0.1:8080/internal" });

        result.Success.Should().BeFalse();
        recordingHandler.InvocationCount.Should().Be(0);
    }

    [Fact]
    public async Task WebhookAndSmsProviders_DoNotBufferSuccessResponseBody()
    {
        var webhookContent = new ThrowOnReadHttpContent();
        var webhookProvider = new WebhookNotificationProvider(
            new FixedHttpClientFactory(new CustomContentHandler(HttpStatusCode.OK, webhookContent)),
            new CapturingLogger<WebhookNotificationProvider>());

        var webhookResult = await webhookProvider.SendAlertAsync(
            new AlertPayload { Title = "Test", Body = "Body" },
            new Dictionary<string, string> { ["webhookUrl"] = "https://hooks.example.com/notify" });

        webhookResult.Success.Should().BeTrue();
        webhookContent.WasRead.Should().BeFalse();

        var smsContent = new ThrowOnReadHttpContent();
        var smsProvider = new SmsNotificationProvider(
            new FixedHttpClientFactory(new CustomContentHandler(HttpStatusCode.OK, smsContent)),
            new CapturingLogger<SmsNotificationProvider>());

        var smsResult = await smsProvider.SendAlertAsync(
            new AlertPayload { Title = "Test", Body = "Body" },
            new Dictionary<string, string> { ["gatewayUrl"] = "https://sms.example.com/send" });

        smsResult.Success.Should().BeTrue();
        smsContent.WasRead.Should().BeFalse();
    }

    [Fact]
    public async Task WebhookAndSmsProviders_PropagateCallerCancellation()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var webhookProvider = new WebhookNotificationProvider(
            new FixedHttpClientFactory(new CancellingHandler()),
            new CapturingLogger<WebhookNotificationProvider>());

        var webhookAct = async () => await webhookProvider.SendAlertAsync(
            new AlertPayload { Title = "Test", Body = "Body" },
            new Dictionary<string, string> { ["webhookUrl"] = "https://hooks.example.com/notify" },
            cts.Token);

        await webhookAct.Should().ThrowAsync<OperationCanceledException>();

        var smsProvider = new SmsNotificationProvider(
            new FixedHttpClientFactory(new CancellingHandler()),
            new CapturingLogger<SmsNotificationProvider>());

        var smsAct = async () => await smsProvider.SendAlertAsync(
            new AlertPayload { Title = "Test", Body = "Body" },
            new Dictionary<string, string> { ["gatewayUrl"] = "https://sms.example.com/send" },
            cts.Token);

        await smsAct.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task WebhookProvider_SanitizesAndTruncatesLoggedErrorBody()
    {
        var rawBody = $"Authorization: Bearer eyJsupersecret12345\napi_key=sk_live_987654321\n{new string('x', 1200)}";
        var recordingHandler = new RecordingHttpMessageHandler(HttpStatusCode.BadGateway, rawBody);
        var logger = new CapturingLogger<WebhookNotificationProvider>();
        var provider = new WebhookNotificationProvider(
            new FixedHttpClientFactory(recordingHandler),
            logger);

        var result = await provider.SendAlertAsync(
            new AlertPayload { Title = "Test", Body = "Body" },
            new Dictionary<string, string> { ["webhookUrl"] = "https://hooks.example.com/notify" });

        result.Success.Should().BeFalse();
        result.Error.Should().Be("HTTP 502");
        logger.Messages.Should().ContainSingle();
        var logged = logger.Messages[0];
        logged.Should().NotContain("eyJsupersecret12345");
        logged.Should().NotContain("sk_live_987654321");
        logged.Should().NotContain("\n");
        logged.Should().Contain("[REDACTED]");
    }

    [Fact]
    public void SanitizeErrorBody_RedactsCompoundSnakeAndCamelCaseSecretsAndEscapedQuotes()
    {
        var raw = """{"client_secret":"s1\"quoted\"end","signing_secret":"s2","webhook_secret":"s3","auth_token":"t1","bot_token":"t2","x_api_key":"k1","db_password":"p1","accessToken":"a1","refreshToken":"r1","idToken":"i1"}""";

        var sanitized = OutboundWebhookUrlValidator.SanitizeErrorBody(raw, maxLength: 512);

        foreach (var leaked in new[] { "s1", "quoted", "s2", "s3", "t1", "t2", "k1", "p1", "a1", "r1", "i1" })
        {
            sanitized.Should().NotContain(leaked);
        }

        sanitized.Should().Contain("[REDACTED]");
    }

    [Fact]
    public void SanitizeErrorBody_PreTruncatesOversizedInputWithoutTimeout()
    {
        var huge = $"token=secret_value_123 Bearer abc.def.ghi {new string('A', 200_000)}";

        var sanitized = OutboundWebhookUrlValidator.SanitizeErrorBody(huge, maxLength: 512);

        sanitized.Length.Should().BeLessOrEqualTo(512);
        sanitized.Should().EndWith("...");
        sanitized.Should().NotContain("secret_value_123");
        sanitized.Should().NotContain("abc.def.ghi");
    }

    private static List<Type> CollectHandlerChain(HttpMessageHandler root)
    {
        var types = new List<Type>();
        HttpMessageHandler? current = root;
        while (current is not null)
        {
            types.Add(current.GetType());
            current = current is DelegatingHandler delegating ? delegating.InnerHandler : null;
        }

        return types;
    }

    private static HttpMessageHandler FindTerminalHandler(HttpMessageHandler root)
    {
        var current = root;
        while (current is DelegatingHandler { InnerHandler: not null } delegating)
        {
            current = delegating.InnerHandler;
        }

        return current;
    }

    private sealed class FixedHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private sealed class RecordingHttpMessageHandler(HttpStatusCode statusCode, string responseBody) : HttpMessageHandler
    {
        public int InvocationCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            InvocationCount++;
            return Task.FromResult(new HttpResponseMessage(statusCode)
            {
                Content = new StringContent(responseBody, Encoding.UTF8, "text/plain"),
            });
        }
    }

    private sealed class CustomContentHandler(HttpStatusCode statusCode, HttpContent content) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(statusCode) { Content = content });
    }

    private sealed class ThrowOnReadHttpContent : HttpContent
    {
        public bool WasRead { get; private set; }

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context)
        {
            WasRead = true;
            throw new InvalidOperationException("Success response body must not be buffered.");
        }

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }

    private sealed class CancellingHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }
    }

    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Messages.Add(formatter(state, exception));
        }
    }
}
