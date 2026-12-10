namespace QimErp.Shared.Common.Entities.ValueObjects;

public static class StationValueObjectExtensions
{
    public static StationValueObject ToValueObject(this StationBase station)
    {
        if (station == null)
            throw new ArgumentNullException(nameof(station));

        return new StationValueObject(
            station.Id,
            station.Name,
            station.Code);
    }

    public static StationValueObject ToValueObject(
        Guid id,
        string name,
        string? code = null)
    {
        return new StationValueObject(
            id,
            name,
            code);
    }
}
