namespace HumidityService.Infrastructure.Persistence.Dwh.Entities;

/// <summary>
/// One indoor reading per room per hour. The key (<see cref="DateKey"/>, <see cref="TimeKey"/>,
/// <see cref="LocationRoomKey"/>) makes loads idempotent: reprocessing the same blob updates the row
/// instead of adding another.
/// </summary>
public class FactIndoorClimateReading
{
    /// <summary>The reading's UTC date (<see cref="DimDate.DateKey"/>).</summary>
    public int DateKey { get; set; }

    /// <summary>The reading's UTC hour (<see cref="DimTime.TimeKey"/>).</summary>
    public byte TimeKey { get; set; }

    /// <summary>The room (<see cref="DimLocationRoom.LocationRoomKey"/>).</summary>
    public int LocationRoomKey { get; set; }

    /// <summary>Current temperature in degrees Celsius (Danfoss <c>temp_current</c>); <c>null</c> when the device reports none.</summary>
    public decimal? TemperatureCelsius { get; set; }

    /// <summary>Relative humidity in percent (Danfoss <c>humidity_value</c>); <c>null</c> for rooms without a humidity sensor.</summary>
    public decimal? HumidityPercent { get; set; }

    /// <summary>Target temperature in degrees Celsius (Danfoss <c>temp_set</c>); <c>null</c> when the device has none.</summary>
    public decimal? TargetTemperatureCelsius { get; set; }

    /// <summary>Path of the blob the reading was loaded from.</summary>
    public string SourceBlobPath { get; set; } = string.Empty;

    /// <summary>When the row was last loaded (UTC).</summary>
    public DateTime LoadedAtUtc { get; set; }

    /// <summary>The date dimension row.</summary>
    public DimDate? Date { get; set; }

    /// <summary>The time dimension row.</summary>
    public DimTime? Time { get; set; }

    /// <summary>The room dimension row.</summary>
    public DimLocationRoom? LocationRoom { get; set; }
}
