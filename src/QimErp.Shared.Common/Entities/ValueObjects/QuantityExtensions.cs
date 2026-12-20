namespace QimErp.Shared.Common.Entities.ValueObjects;

public static class QuantityExtensions
{
    public static Quantity ToQuantity(
        decimal amount,
        string? unitOfMeasure = null)
    {
        return new Quantity(amount, unitOfMeasure);
    }
}
