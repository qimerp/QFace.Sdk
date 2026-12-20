namespace QimErp.Shared.Common.Entities.ValueObjects;

public class Quantity
{
    public decimal Amount { get; set; }
    public string? UnitOfMeasure { get; set; }

    public Quantity() { }

    public Quantity(decimal amount, string? unitOfMeasure = null)
    {
        if (amount < 0)
            throw new ArgumentException("Quantity amount cannot be negative", nameof(amount));

        Amount = amount;
        UnitOfMeasure = unitOfMeasure;
    }

    public static Quantity Of(decimal amount)
    {
        if (amount < 0)
            throw new ArgumentException("Quantity amount cannot be negative", nameof(amount));

        return new Quantity(amount, null);
    }

    public Quantity In(string? unitOfMeasure)
    {
        UnitOfMeasure = unitOfMeasure;
        return this;
    }

    public override bool Equals(object? obj)
    {
        if (obj is not Quantity other)
            return false;

        return Amount == other.Amount && 
               string.Equals(UnitOfMeasure, other.UnitOfMeasure, StringComparison.OrdinalIgnoreCase);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(Amount, UnitOfMeasure?.ToUpperInvariant());
    }

    public override string ToString()
    {
        return UnitOfMeasure != null 
            ? $"{Amount} {UnitOfMeasure}" 
            : Amount.ToString();
    }
}
