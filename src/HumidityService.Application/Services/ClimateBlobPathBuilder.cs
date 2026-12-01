using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.RegularExpressions;
using HumidityService.Application.Models;

namespace HumidityService.Application.Services;

/// <summary>
/// Builds the blob paths for an hour's data, grouped by UTC date and hour:
/// <list type="bullet">
/// <item><c>yyyy/MM/dd/HH/apiraw_yyyy_MM_dd_HH.json</c> - the raw, account-wide Danfoss device list.</item>
/// <item><c>yyyy/MM/dd/HH/{location}/{indoor|outdoor|subdevices}_{location}_yyyy_MM_dd_HH.json</c> - per location.</item>
/// </list>
/// </summary>
public static class ClimateBlobPathBuilder
{
    // yyyy/MM/dd/HH/{slug}/{type}_{slug}_yyyy_MM_dd_HH.json, where both slugs and both timestamps must agree.
    private static readonly Regex LocationBlobPattern = new(
        @"^(?<y>\d{4})/(?<m>\d{2})/(?<d>\d{2})/(?<h>\d{2})/(?<slug>[a-z0-9]+(?:-[a-z0-9]+)*)/(?<type>indoor|outdoor|subdevices)_\k<slug>_\k<y>_\k<m>_\k<d>_\k<h>\.json$",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture);

    /// <summary>Builds the path of the raw, account-wide Danfoss device list for an hour.</summary>
    /// <param name="timestampUtc">When the data was captured; converted to UTC for the path.</param>
    public static string BuildApiRaw(DateTimeOffset timestampUtc)
    {
        var utc = timestampUtc.ToUniversalTime();

        return $"{HourPath(utc)}/apiraw_{FileTimestamp(utc)}.json";
    }

    /// <summary>Builds the path of a location's blob for an hour.</summary>
    /// <param name="locationSlug">The location's URL/path-safe identifier.</param>
    /// <param name="blobType">Which of the location's blobs.</param>
    /// <param name="timestampUtc">When the data was captured; converted to UTC for the path.</param>
    /// <exception cref="ArgumentException"><paramref name="locationSlug"/> is null, empty or whitespace.</exception>
    public static string Build(string locationSlug, LocationBlobType blobType, DateTimeOffset timestampUtc)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(locationSlug);

        var typeSegment = blobType switch
        {
            LocationBlobType.Indoor => "indoor",
            LocationBlobType.Outdoor => "outdoor",
            LocationBlobType.SubDevices => "subdevices",
            _ => throw new ArgumentOutOfRangeException(nameof(blobType), blobType, "Unsupported location blob type."),
        };
        var utc = timestampUtc.ToUniversalTime();

        return $"{HourPath(utc)}/{locationSlug}/{typeSegment}_{locationSlug}_{FileTimestamp(utc)}.json";
    }

    /// <summary>
    /// Reads a location blob's path back into its location, type and hour - the reverse of <see cref="Build"/>.
    /// </summary>
    /// <param name="path">A blob path.</param>
    /// <param name="blob">The parsed blob, when the path is a location blob.</param>
    /// <returns><c>false</c> for any other path, e.g. an <c>apiraw</c> blob or a malformed name.</returns>
    public static bool TryParse(string path, [NotNullWhen(true)] out LocationHourBlob? blob)
    {
        blob = null;
        var match = LocationBlobPattern.Match(path);
        if (!match.Success)
        {
            return false;
        }

        var text = $"{match.Groups["y"].Value}-{match.Groups["m"].Value}-{match.Groups["d"].Value}T{match.Groups["h"].Value}:00:00Z";
        if (!DateTimeOffset.TryParseExact(text, "yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var hourUtc))
        {
            return false;
        }

        var blobType = match.Groups["type"].Value switch
        {
            "indoor" => LocationBlobType.Indoor,
            "outdoor" => LocationBlobType.Outdoor,
            _ => LocationBlobType.SubDevices,
        };

        blob = new LocationHourBlob(path, match.Groups["slug"].Value, blobType, hourUtc.ToUniversalTime());
        return true;
    }

    /// <summary>Builds the prefix that lists every blob of a UTC day: <c>yyyy/MM/dd/</c>.</summary>
    /// <param name="dayUtc">The UTC day.</param>
    public static string BuildDayPrefix(DateOnly dayUtc) => dayUtc.ToString("yyyy/MM/dd/", CultureInfo.InvariantCulture);

    private static string HourPath(DateTimeOffset utc) => utc.ToString("yyyy/MM/dd/HH", CultureInfo.InvariantCulture);

    private static string FileTimestamp(DateTimeOffset utc) => utc.ToString("yyyy_MM_dd_HH", CultureInfo.InvariantCulture);
}
