using System.Globalization;

namespace HumidityService.Application.Models;

/// <summary>
/// What a data warehouse sync should load: the indoor and outdoor blobs of the UTC days
/// <see cref="FromUtc"/> to <see cref="ToUtc"/> (both included), for one location or all.
/// </summary>
/// <param name="FromUtc">The first UTC day.</param>
/// <param name="ToUtc">The last UTC day.</param>
/// <param name="LocationSlug">The location to load; <c>null</c> for every configured location.</param>
/// <param name="Reprocess">
/// Whether to load hours that are already in the warehouse again (e.g. after a parser fix); otherwise they are skipped.
/// Reloading is safe either way, since loads are idempotent.
/// </param>
public sealed record WarehouseSyncRequest(DateOnly FromUtc, DateOnly ToUtc, string? LocationSlug = null, bool Reprocess = false)
{
    /// <summary>
    /// The longest range one request may span: a month of one location loads well within the ~230 s an HTTP
    /// request may take in Azure, and a mistyped date can't start a scan of years of blobs. Longer backfills
    /// are split into several requests.
    /// </summary>
    public const int MaxDays = 31;

    /// <summary>
    /// Builds a request from text arguments, e.g. an HTTP query string: <paramref name="from"/> is required,
    /// <paramref name="to"/> defaults to it, dates are <c>yyyy-MM-dd</c> (UTC days) and
    /// <paramref name="reprocess"/> is <c>true</c> or <c>false</c> (default).
    /// </summary>
    /// <param name="from">The first UTC day.</param>
    /// <param name="to">The last UTC day; the same as <paramref name="from"/> when empty.</param>
    /// <param name="location">A location slug, or empty for all locations.</param>
    /// <param name="reprocess">Whether to reload hours that are already loaded.</param>
    /// <exception cref="ArgumentException">An argument is missing or malformed.</exception>
    public static WarehouseSyncRequest Parse(string? from, string? to, string? location, string? reprocess)
    {
        var fromUtc = ParseDate(from, nameof(from))
            ?? throw new ArgumentException("'from' is required (yyyy-MM-dd).", nameof(from));
        var toUtc = ParseDate(to, nameof(to)) ?? fromUtc;

        var reprocessValue = false;
        if (!string.IsNullOrWhiteSpace(reprocess) && !bool.TryParse(reprocess, out reprocessValue))
        {
            throw new ArgumentException($"'reprocess' must be 'true' or 'false', but was '{reprocess}'.", nameof(reprocess));
        }

        return new WarehouseSyncRequest(fromUtc, toUtc, string.IsNullOrWhiteSpace(location) ? null : location.Trim(), reprocessValue);
    }

    private static DateOnly? ParseDate(string? value, string name)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return DateOnly.TryParseExact(value.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : throw new ArgumentException($"'{name}' must be a date as yyyy-MM-dd, but was '{value}'.", name);
    }
}
