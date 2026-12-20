using Microsoft.Extensions.DependencyInjection;

namespace QimErp.Shared.Common.Integrations.Paystack;

public static class PaystackServiceCollectionExtensions
{
    public static IServiceCollection AddPaystackClient(this IServiceCollection services, string baseUrl = "https://api.paystack.co/")
    {
        var normalizedBase = baseUrl.EndsWith('/') ? baseUrl : baseUrl + "/";
        services.AddHttpClient<PaystackClient>(PaystackClient.HttpClientName, client =>
        {
            client.BaseAddress = new Uri(normalizedBase);
            client.Timeout = TimeSpan.FromSeconds(15);
            client.MaxResponseContentBufferSize = 2 * 1024 * 1024;
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });

        services.AddTransient<IPaystackClient>(sp => sp.GetRequiredService<PaystackClient>());
        services.AddTransient<IPaystackDirectoryClient>(sp => sp.GetRequiredService<PaystackClient>());
        services.AddTransient<IPaystackVerificationClient>(sp => sp.GetRequiredService<PaystackClient>());
        services.AddTransient<IPaystackCheckoutClient>(sp => sp.GetRequiredService<PaystackClient>());
        services.AddTransient<IPaystackTransferClient>(sp => sp.GetRequiredService<PaystackClient>());
        services.AddTransient<IPaystackVirtualAccountClient>(sp => sp.GetRequiredService<PaystackClient>());
        return services;
    }
}
