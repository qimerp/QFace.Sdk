using System.Net.Http.Json;
using QimErp.Shared.Common.Notifications.Models;

namespace QimErp.Shared.Common.Notifications.Providers;

public sealed class SmsNotificationProvider(
    IHttpClientFactory httpClientFactory,
    ILogger<SmsNotificationProvider> logger) : INotificationChannelProvider
{
    public NotificationProviderId ProviderId => NotificationProviderId.Sms;
    public NotificationChannelFamily Family => NotificationChannelFamily.Text;
    public string PluginKey => NotificationProviderMetadata.GetPluginKey(ProviderId);
    public int DispatchOrder => NotificationProviderMetadata.GetDispatchOrder(ProviderId);

    public Task<MeetingResult?> CreateMeetingAsync(
        MeetingRequest request,
        IReadOnlyDictionary<string, string> config,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<MeetingResult?>(null);

    public async Task<SendResult> SendAlertAsync(
        AlertPayload payload,
        IReadOnlyDictionary<string, string> config,
        CancellationToken cancellationToken = default)
    {
        var gatewayUrl = config.GetValueOrDefault("gatewayUrl")
            ?? config.GetValueOrDefault("GatewayUrl")
            ?? config.GetValueOrDefault("smsGatewayUrl")
            ?? config.GetValueOrDefault("SmsGatewayUrl");

        var senderId = config.GetValueOrDefault("senderId")
            ?? config.GetValueOrDefault("SenderId")
            ?? "QimERP";

        if (string.IsNullOrWhiteSpace(gatewayUrl))
        {
            logger.LogInformation(
                "Stub send (no gateway URL configured): {Title} via {SenderId}",
                payload.Title, senderId);
            return SendResult.Succeeded(ProviderId, $"sms-stub-{Guid.CreateVersion7():N}");
        }

        if (!OutboundWebhookUrlValidator.TryValidateForProvider(
                ProviderId,
                gatewayUrl,
                out var validatedUri,
                out var validationError))
        {
            logger.LogWarning("Blocked SMS gateway send: {Reason}", validationError);
            return SendResult.Failed(ProviderId, validationError ?? "Invalid SMS gateway URL.");
        }

        try
        {
            var client = httpClientFactory.CreateClient(nameof(SmsNotificationProvider));
            var body = new
            {
                sender = senderId,
                message = $"{payload.Title}: {payload.Body}",
                payload.ActionUrl,
            };

            using var request = new HttpRequestMessage(HttpMethod.Post, validatedUri)
            {
                Content = JsonContent.Create(body),
            };
            using var response = await client.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                var error = await OutboundWebhookUrlValidator.ReadSanitizedErrorBodyAsync(
                    response.Content,
                    cancellationToken);
                logger.LogWarning("Gateway returned {Status}: {Error}", response.StatusCode, error);
                return SendResult.Failed(ProviderId, $"HTTP {(int)response.StatusCode}");
            }

            return SendResult.Succeeded(ProviderId, $"sms-{Guid.CreateVersion7():N}");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Gateway send failed");
            return SendResult.Failed(ProviderId, "The SMS gateway call failed.");
        }
    }
}
