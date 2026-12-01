using HumidityService.Application.Models;

namespace HumidityService.Application.Interfaces;

/// <summary>
/// Loads stored indoor and outdoor blobs into the data warehouse, without calling the Danfoss or
/// Open-Meteo APIs.
/// </summary>
public interface IClimateWarehouseSyncService
{
    /// <summary>
    /// Loads the hours of the last <see cref="WarehouseSyncSettings.CatchUpDays"/> days that aren't in the
    /// warehouse yet, for every configured location. Does nothing when the sync is disabled.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the sync.</param>
    /// <returns>The outcome, or <c>null</c> when the sync is disabled.</returns>
    /// <exception cref="AggregateException">At least one blob or location failed; the others were still loaded.</exception>
    Task<WarehouseSyncResult?> SyncRecentAsync(CancellationToken cancellationToken);

    /// <summary>Loads the blobs a request names (a backfill or a reload).</summary>
    /// <param name="request">What to load.</param>
    /// <param name="cancellationToken">Token used to cancel the sync.</param>
    /// <returns>The outcome, or <c>null</c> when the sync is disabled.</returns>
    /// <exception cref="ArgumentException">The request names an unknown location, or its dates are reversed or span too long.</exception>
    /// <exception cref="AggregateException">At least one blob or location failed; the others were still loaded.</exception>
    Task<WarehouseSyncResult?> SyncAsync(WarehouseSyncRequest request, CancellationToken cancellationToken);
}
