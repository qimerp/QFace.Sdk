namespace QFace.Sdk.SendMessage.Providers;

public class RestSmsProvider: ISmsProvider
{
    private readonly ILogger<RestSmsProvider> _logger;
    private readonly HttpClient _httpClient;
    private readonly string _endpoint;
    private readonly string _apiKey;
    private readonly string _sender;

    public RestSmsProvider(IOptions<MessageConfig> options, ILogger<RestSmsProvider> logger)
    {
        _logger = logger;
        _httpClient = new HttpClient();
        _httpClient.Timeout = TimeSpan.FromSeconds(30);

        var config = options.Value;
        _endpoint = config.SMS.Endpoint;
        _apiKey = config.SMS.ApiKey;
        _sender = config.SMS.Sender;
    }

    public async Task<(bool Success, string ResponseContent)> SendSmsAsync(List<string> phoneNumbers, string message)
{
    try
    {
        _logger.LogInformation("Sending SMS to {RecipientCount} recipients", phoneNumbers.Count);

        var requestMessage = new HttpRequestMessage(HttpMethod.Post, _endpoint);
        requestMessage.Headers.TryAddWithoutValidation("Host", "api.smsonlinegh.com");
        requestMessage.Headers.TryAddWithoutValidation("Content-Type", "application/json");
        requestMessage.Headers.TryAddWithoutValidation("Accept", "application/json");
        requestMessage.Headers.TryAddWithoutValidation("Authorization", $"key {_apiKey}");

        var payload = new Dictionary<string, object>
        {
            { "text", message },
            { "type", 0 },
            { "sender", _sender },
            { "destinations", phoneNumbers }
        };

        string jsonContent = JsonSerializer.Serialize(payload);
        requestMessage.Content = new StringContent(jsonContent, Encoding.UTF8, "application/json");

        var response = await _httpClient.SendAsync(requestMessage);
        var responseContent = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning("SMS request failed with status {StatusCode}", response.StatusCode);
            return (false, responseContent);
        }

        try
        {
            var parsed = JsonSerializer.Deserialize<SmsApiResponse>(responseContent);

            var handshakeLabel = parsed?.Handshake?.Label;
            if (handshakeLabel != "HSHK_OK")
            {
                _logger.LogWarning("SMS API handshake failed. Label: {Label}", handshakeLabel ?? "Unknown");
                return (false, responseContent);
            }

            var firstDestination = parsed?.Data?.Destinations?.FirstOrDefault();
            if (firstDestination?.Status != null)
            {
                var statusId = firstDestination.Status.Id;
                var statusLabel = firstDestination.Status.Label;

                if (statusId == 2105 || statusLabel == "DS_SUBMIT_ENROUTE")
                {
                    _logger.LogInformation("SMS successfully queued for delivery! Batch: {BatchId}, Status: {Status}",
                        parsed?.Data?.Batch, statusLabel);
                    return (true, responseContent);
                }
                else
                {
                    _logger.LogWarning("SMS delivery failed. Status ID: {StatusId}, Label: {StatusLabel}", 
                        statusId, statusLabel);
                    return (false, responseContent);
                }
            }
            else
            {
                _logger.LogWarning("SMS delivery status unknown. No destination status found.");
                return (false, responseContent);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to parse SMS API response.");
            return (false, responseContent);
        }
    }
    catch (Exception ex)
    {
        _logger.LogError(ex, "Exception sending SMS");
        return (false, "The SMS could not be sent.");
    }
}
    public class SmsApiResponse
    {
        public SmsHandshake? Handshake { get; set; }
        public SmsData? Data { get; set; }
    }

    public class SmsHandshake
    {
        public int Id { get; set; }
        public string Label { get; set; } = string.Empty;
    }

    public class SmsData
    {
        public string Batch { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public bool Delivery { get; set; }
        public List<SmsDestination> Destinations { get; set; } = new();
    }

    public class SmsDestination
    {
        public string To { get; set; } = string.Empty;
        public string Id { get; set; } = string.Empty;
        public SmsStatus? Status { get; set; }
    }

    public class SmsStatus
    {
        public int Id { get; set; }
        public string Label { get; set; } = string.Empty;
    }



}