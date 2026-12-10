namespace QimErp.Shared.Common.Entities.ValueObjects;

/// <summary>An amount that has no currency yet; call <see cref="In"/> to make it <see cref="Money"/>.</summary>
public readonly record struct AmountWithoutCurrency(decimal Amount)
{
    public Money In(string currencyCode) => Money.Of(Amount, currencyCode);
}

public class Money
{
    public decimal Amount { get; set; }
    public string CurrencyCode { get; set; } = string.Empty;
    public decimal ExchangeRate { get; set; } = 1.0m;
    public decimal? BaseCurrencyAmount { get; set; }

    // ExchangeRate is the rate actually applied to derive BaseCurrencyAmount; BuyRate/SellRate are the recorded quotes only.
    public decimal? BuyRate { get; set; }
    public decimal? SellRate { get; set; }

    [Obsolete("Money needs a currency: use Money.Of(amount, currency) or Money.AmountOf(amount).In(currency).", error: true)]
    public Money() { }

    private Money(decimal amount, string currencyCode, decimal exchangeRate, decimal? baseCurrencyAmount)
    {
        Amount = amount;
        CurrencyCode = currencyCode;
        ExchangeRate = exchangeRate;
        BaseCurrencyAmount = baseCurrencyAmount;
    }

    public static Money Of(decimal amount, string currencyCode)
    {
        if (string.IsNullOrWhiteSpace(currencyCode))
            throw new ArgumentException("Currency code is required", nameof(currencyCode));

        return new Money(amount, currencyCode, 1.0m, null);
    }

    /// <summary>Starts a money value; it is not <see cref="Money"/> until <c>.In(currency)</c> is called.</summary>
    public static AmountWithoutCurrency AmountOf(decimal amount) => new(amount);

    public Money In(string currencyCode)
    {
        if (string.IsNullOrWhiteSpace(currencyCode))
            throw new ArgumentException("Currency code is required", nameof(currencyCode));
        
        CurrencyCode = currencyCode;
        return this;
    }

    public Money WithExchangeRate(decimal exchangeRate)
    {
        if (exchangeRate <= 0)
            throw new ArgumentException("Exchange rate must be greater than zero", nameof(exchangeRate));
        
        ExchangeRate = exchangeRate;
        if (BaseCurrencyAmount == null)
        {
            BaseCurrencyAmount = Amount * ExchangeRate;
        }
        return this;
    }

    public Money WithBuyRate(decimal buyRate)
    {
        if (buyRate <= 0)
            throw new ArgumentException("Buy rate must be greater than zero", nameof(buyRate));

        BuyRate = buyRate;
        return this;
    }

    public Money WithSellRate(decimal sellRate)
    {
        if (sellRate <= 0)
            throw new ArgumentException("Sell rate must be greater than zero", nameof(sellRate));

        SellRate = sellRate;
        return this;
    }

    public Money WithFxRates(decimal buyRate, decimal sellRate)
    {
        if (buyRate <= 0)
            throw new ArgumentException("Buy rate must be greater than zero", nameof(buyRate));

        if (sellRate <= 0)
            throw new ArgumentException("Sell rate must be greater than zero", nameof(sellRate));

        BuyRate = buyRate;
        SellRate = sellRate;
        return this;
    }

    public Money WithBaseCurrencyAmount(decimal baseCurrencyAmount)
    {
        BaseCurrencyAmount = baseCurrencyAmount;
        return this;
    }

    public decimal GetBaseCurrencyAmount()
    {
        return BaseCurrencyAmount ?? (Amount * ExchangeRate);
    }

    public bool IsBaseCurrency(string baseCurrencyCode)
    {
        return CurrencyCode.Equals(baseCurrencyCode, StringComparison.OrdinalIgnoreCase);
    }

    public Money ConvertToBaseCurrency(decimal exchangeRate)
    {
        if (exchangeRate <= 0)
            throw new ArgumentException("Exchange rate must be greater than zero", nameof(exchangeRate));
        
        return new Money(Amount, CurrencyCode, exchangeRate, Amount * exchangeRate);
    }
}
