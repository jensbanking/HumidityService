namespace HumidityService.Infrastructure.Persistence.Dwh.Entities;

/// <summary>
/// Time-of-day dimension at hour grain: 24 rows (00:00-23:00 UTC), seeded by the initial migration,
/// since readings are ingested once an hour.
/// </summary>
public class DimTime
{
    /// <summary>Surrogate key, equal to the hour (0-23).</summary>
    public byte TimeKey { get; set; }

    /// <summary>The hour of the day, 0-23.</summary>
    public byte Hour { get; set; }

    /// <summary>The hour as text, e.g. <c>14:00</c>.</summary>
    public string Label { get; set; } = string.Empty;

    /// <summary>
    /// The Danish part of the day: <c>nat</c> (00-05), <c>morgen</c> (06-11), <c>dag</c> (12-17) or <c>aften</c> (18-23).
    /// </summary>
    public string DayPart { get; set; } = string.Empty;

    /// <summary>Builds the dimension row for <paramref name="hour"/>.</summary>
    /// <param name="hour">The hour of the day, 0-23.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="hour"/> is outside 0-23.</exception>
    public static DimTime Create(int hour)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(hour);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(hour, 23);

        return new DimTime
        {
            TimeKey = (byte)hour,
            Hour = (byte)hour,
            Label = $"{hour:00}:00",
            DayPart = (hour / 6) switch
            {
                0 => "nat",
                1 => "morgen",
                2 => "dag",
                _ => "aften",
            },
        };
    }
}
