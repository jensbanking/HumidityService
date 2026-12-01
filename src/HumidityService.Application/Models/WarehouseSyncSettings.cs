namespace HumidityService.Application.Models;

/// <summary>Environment-wide settings for the data warehouse sync.</summary>
/// <param name="Enabled">
/// Whether the sync runs at all. Off until the environment's database has its schema and the Function
/// App's database user (Feature 9), so the sync doesn't fail every run.
/// </param>
/// <param name="CatchUpDays">
/// How many UTC days before today the scheduled sync looks back for blobs that aren't loaded yet (today
/// included), at most <see cref="WarehouseSyncRequest.MaxDays"/> - 1.
/// </param>
public sealed record WarehouseSyncSettings(bool Enabled, int CatchUpDays)
{
    /// <summary>The look-back used when none is configured.</summary>
    public const int DefaultCatchUpDays = 7;
}
