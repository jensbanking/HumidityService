using System.Globalization;

namespace HumidityService.Infrastructure.Persistence.Dwh.Entities;

/// <summary>
/// Date dimension: one row per calendar day (UTC) that has at least one reading. Rows are added by the
/// ETL (Feature 8) as data arrives rather than seeded ahead of time.
/// </summary>
public class DimDate
{
    private static readonly string[] DanishMonthNames =
    [
        "januar", "februar", "marts", "april", "maj", "juni",
        "juli", "august", "september", "oktober", "november", "december",
    ];

    // Indexed by DayOfWeek, which starts at Sunday.
    private static readonly string[] DanishDayNames =
        ["søndag", "mandag", "tirsdag", "onsdag", "torsdag", "fredag", "lørdag"];

    /// <summary>Surrogate key in the form <c>yyyyMMdd</c>, e.g. <c>20261201</c>.</summary>
    public int DateKey { get; set; }

    /// <summary>The calendar date.</summary>
    public DateOnly Date { get; set; }

    /// <summary>The year, e.g. 2026.</summary>
    public short Year { get; set; }

    /// <summary>The quarter, 1-4.</summary>
    public byte Quarter { get; set; }

    /// <summary>The month, 1-12.</summary>
    public byte Month { get; set; }

    /// <summary>The Danish month name in lowercase, e.g. <c>december</c>.</summary>
    public string MonthName { get; set; } = string.Empty;

    /// <summary>The day of the month, 1-31.</summary>
    public byte Day { get; set; }

    /// <summary>The ISO 8601 day of the week, 1 (Monday) to 7 (Sunday).</summary>
    public byte DayOfWeek { get; set; }

    /// <summary>The Danish day name in lowercase, e.g. <c>tirsdag</c>.</summary>
    public string DayName { get; set; } = string.Empty;

    /// <summary>The ISO 8601 week number, 1-53.</summary>
    public byte IsoWeek { get; set; }

    /// <summary>Whether the day is a Saturday or Sunday.</summary>
    public bool IsWeekend { get; set; }

    /// <summary>Returns the surrogate key (<c>yyyyMMdd</c>) for <paramref name="date"/>.</summary>
    /// <param name="date">The calendar date.</param>
    public static int KeyFor(DateOnly date) => (date.Year * 10000) + (date.Month * 100) + date.Day;

    /// <summary>Builds the dimension row for <paramref name="date"/>.</summary>
    /// <param name="date">The calendar date.</param>
    public static DimDate Create(DateOnly date)
    {
        var dateTime = date.ToDateTime(TimeOnly.MinValue);

        return new DimDate
        {
            DateKey = KeyFor(date),
            Date = date,
            Year = (short)date.Year,
            Quarter = (byte)(((date.Month - 1) / 3) + 1),
            Month = (byte)date.Month,
            MonthName = DanishMonthNames[date.Month - 1],
            Day = (byte)date.Day,
            DayOfWeek = (byte)(date.DayOfWeek == System.DayOfWeek.Sunday ? 7 : (int)date.DayOfWeek),
            DayName = DanishDayNames[(int)date.DayOfWeek],
            IsoWeek = (byte)ISOWeek.GetWeekOfYear(dateTime),
            IsWeekend = date.DayOfWeek is System.DayOfWeek.Saturday or System.DayOfWeek.Sunday,
        };
    }
}
