namespace HumidityService.Infrastructure.Persistence.Dwh.Entities;

/// <summary>
/// One outdoor reading (Open-Meteo) per location per hour, pointing at the location-level row of
/// <see cref="DimLocationRoom"/>. The key (<see cref="DateKey"/>, <see cref="TimeKey"/>,
/// <see cref="LocationRoomKey"/>) makes loads idempotent.
/// </summary>
public class FactOutdoorClimateReading
{
    /// <summary>The reading's UTC date (<see cref="DimDate.DateKey"/>).</summary>
    public int DateKey { get; set; }

    /// <summary>The reading's UTC hour (<see cref="DimTime.TimeKey"/>).</summary>
    public byte TimeKey { get; set; }

    /// <summary>The location's location-level row (<see cref="DimLocationRoom.LocationRoomKey"/>).</summary>
    public int LocationRoomKey { get; set; }

    /// <summary>Air temperature 2 m above ground in degrees Celsius (Open-Meteo <c>temperature_2m</c>).</summary>
    public decimal TemperatureCelsius { get; set; }

    /// <summary>Relative humidity 2 m above ground in percent (Open-Meteo <c>relative_humidity_2m</c>).</summary>
    public decimal HumidityPercent { get; set; }

    /// <summary>Path of the blob the reading was loaded from.</summary>
    public string SourceBlobPath { get; set; } = string.Empty;

    /// <summary>When the row was last loaded (UTC).</summary>
    public DateTime LoadedAtUtc { get; set; }

    /// <summary>The date dimension row.</summary>
    public DimDate? Date { get; set; }

    /// <summary>The time dimension row.</summary>
    public DimTime? Time { get; set; }

    /// <summary>The location dimension row.</summary>
    public DimLocationRoom? LocationRoom { get; set; }
}
