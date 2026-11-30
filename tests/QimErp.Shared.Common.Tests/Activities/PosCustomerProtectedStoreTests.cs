using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using Moq;
using QFace.Sdk.RedisCache.Services;
using QimErp.Shared.Common.Activities.Inventory;
using Xunit;

namespace QimErp.Shared.Common.Tests.Activities;

public class PosCustomerProtectedStoreTests
{
    [Fact]
    public async Task IntakePayloadIsEncryptedAndCannotBeOverwritten()
    {
        var (store, values, cache) = Storage();
        var request = IntakeRequest();
        var payload = new PosCustomerIntakePayload("Example customer", null, "customer@example.test");

        Assert.True(await store.StageIntakeAsync(request, payload));
        Assert.False(await store.StageIntakeAsync(request, payload with { Name = "Replacement" }));
        Assert.Equal(payload, await store.ReadIntakeAsync(request));

        var stored = Assert.Single(values);
        Assert.DoesNotContain(payload.Email!, stored.Key);
        var envelope = Encoding.UTF8.GetString(Convert.FromBase64String(stored.Value));
        Assert.DoesNotContain(payload.Email!, envelope);
        Assert.DoesNotContain(payload.Name, envelope);
        cache.Verify(c => c.SetIfNotExistsAsync(
            It.IsAny<string>(), It.IsAny<string>(), TimeSpan.FromMinutes(30)), Times.Exactly(2));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task IntakePayloadCannotBeReadWithDifferentTenantOrCompany(bool changeTenant)
    {
        var (store, values, _) = Storage();
        var request = IntakeRequest();
        Assert.True(await store.StageIntakeAsync(request, new("Example customer", null, null)));
        var stored = Assert.Single(values);
        var differentId = Guid.NewGuid();
        var mismatched = changeTenant
            ? request with { TenantId = differentId }
            : request with { CompanyId = differentId };

        if (changeTenant)
            values.Add(stored.Key.Replace(request.TenantId.ToString("N"), differentId.ToString("N")), stored.Value);

        await Assert.ThrowsAnyAsync<CryptographicException>(() => store.ReadIntakeAsync(mismatched));
    }

    [Fact]
    public void MissingKeyFailsClosed()
    {
        var cache = new Mock<IGlobalRedisCacheService>(MockBehavior.Strict);
        Assert.Throws<InvalidOperationException>(() =>
            new PosCustomerProtectedStore(cache.Object, new ConfigurationBuilder().Build()));
    }

    private static PosCustomerIntakeRequest IntakeRequest() =>
        new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

    private static (PosCustomerProtectedStore Store, Dictionary<string, string> Values,
        Mock<IGlobalRedisCacheService> Cache) Storage()
    {
        var values = new Dictionary<string, string>();
        var cache = new Mock<IGlobalRedisCacheService>(MockBehavior.Strict);
        cache.Setup(c => c.SetIfNotExistsAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<TimeSpan?>()))
            .ReturnsAsync((string key, string value, TimeSpan? _) => values.TryAdd(key, value));
        cache.Setup(c => c.GetAsync<string>(It.IsAny<string>()))
            .ReturnsAsync((string key) => values.GetValueOrDefault(key)!);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["PosCustomerHandoff:KeyBase64"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
            }).Build();
        return (new PosCustomerProtectedStore(cache.Object, configuration), values, cache);
    }
}
