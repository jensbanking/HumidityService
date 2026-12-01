using HumidityService.Application.Models;
using HumidityService.Domain.Models;

namespace HumidityService.Application.Interfaces;

/// <summary>
/// Writes climate readings to the data warehouse. Every write is an upsert keyed by location (or room)
/// and UTC hour, so loading the same blob again updates the rows instead of duplicating them.
/// </summary>
public interface IClimateWarehouse
{
    /// <summary>Returns the hours in [<paramref name="fromUtc"/>, <paramref name="toUtcExclusive"/>) that a location already has readings for.</summary>
    /// <param name="locationSlug">The location's slug.</param>
    /// <param name="fromUtc">The first hour.</param>
    /// <param name="toUtcExclusive">The hour after the last one.</param>
    /// <param name="cancellationToken">Token used to cancel the query.</param>
    Task<LoadedHours> GetLoadedHoursAsync(string locationSlug, DateTimeOffset fromUtc, DateTimeOffset toUtcExclusive, CancellationToken cancellationToken);

    /// <summary>
    /// Stores a location's indoor readings for an hour, one row per device. Devices are added to the room
    /// dimension when new; a changed name or device type overwrites the old one.
    /// </summary>
    /// <param name="locationSlug">The location's slug.</param>
    /// <param name="hourUtc">The UTC hour.</param>
    /// <param name="readings">The devices' readings; each must have at least one measurement.</param>
    /// <param name="sourceBlobPath">The blob the readings came from.</param>
    /// <param name="cancellationToken">Token used to cancel the write.</param>
    Task UpsertIndoorAsync(string locationSlug, DateTimeOffset hourUtc, IReadOnlyList<DeviceClimateReading> readings, string sourceBlobPath, CancellationToken cancellationToken);

    /// <summary>Stores a location's outdoor reading for an hour.</summary>
    /// <param name="locationSlug">The location's slug.</param>
    /// <param name="hourUtc">The UTC hour.</param>
    /// <param name="reading">The outdoor reading.</param>
    /// <param name="sourceBlobPath">The blob the reading came from.</param>
    /// <param name="cancellationToken">Token used to cancel the write.</param>
    Task UpsertOutdoorAsync(string locationSlug, DateTimeOffset hourUtc, OutdoorClimateReading reading, string sourceBlobPath, CancellationToken cancellationToken);
}
