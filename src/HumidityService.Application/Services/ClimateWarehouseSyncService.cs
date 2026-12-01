using HumidityService.Application.Interfaces;
using HumidityService.Application.Models;
using HumidityService.Domain.Models;
using Microsoft.Extensions.Logging;

namespace HumidityService.Application.Services;

/// <summary>
/// Default <see cref="IClimateWarehouseSyncService"/> implementation. Lists the stored blobs day by day
/// (blob paths start with the date), keeps the indoor and outdoor blobs of the requested locations, and
/// loads every hour the warehouse doesn't have yet (or every hour, when reprocessing). Steps are isolated:
/// a blob that can't be read, parsed or written is logged and skipped, and a failing location doesn't stop
/// the others; once everything has been tried, the sync fails if anything did. Implausible measurements
/// (<see cref="ClimateMeasurement"/>) are dropped with a warning rather than stored. The warehouse is resolved
/// lazily, so a disabled sync never needs a database connection.
/// </summary>
public sealed class ClimateWarehouseSyncService : IClimateWarehouseSyncService
{
    private readonly ILocationProvider _locationProvider;
    private readonly IClimateBlobReader _blobReader;
    private readonly Lazy<IClimateWarehouse> _warehouse;
    private readonly WarehouseSyncSettings _settings;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<ClimateWarehouseSyncService> _logger;

    /// <summary>Initializes a new instance of <see cref="ClimateWarehouseSyncService"/>.</summary>
    public ClimateWarehouseSyncService(
        ILocationProvider locationProvider,
        IClimateBlobReader blobReader,
        Lazy<IClimateWarehouse> warehouse,
        WarehouseSyncSettings settings,
        TimeProvider timeProvider,
        ILogger<ClimateWarehouseSyncService> logger)
    {
        _locationProvider = locationProvider;
        _blobReader = blobReader;
        _warehouse = warehouse;
        _settings = settings;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <inheritdoc />
    public Task<WarehouseSyncResult?> SyncRecentAsync(CancellationToken cancellationToken)
    {
        var todayUtc = DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime);

        return SyncAsync(new WarehouseSyncRequest(todayUtc.AddDays(-_settings.CatchUpDays), todayUtc), cancellationToken);
    }

    /// <inheritdoc />
    public async Task<WarehouseSyncResult?> SyncAsync(WarehouseSyncRequest request, CancellationToken cancellationToken)
    {
        if (!_settings.Enabled)
        {
            _logger.LogInformation("The data warehouse sync is disabled (DwhSync:Enabled); nothing was loaded.");
            return null;
        }

        var locations = SelectLocations(request);

        _logger.LogInformation(
            "Data warehouse sync started for {FromUtc} to {ToUtc}, location {LocationSlug}, reprocess {Reprocess}.",
            request.FromUtc,
            request.ToUtc,
            request.LocationSlug ?? "(all)",
            request.Reprocess);

        var failures = new List<Exception>();
        var blobsByLocation = await ListBlobsAsync(request, locations, failures, cancellationToken);

        int loaded = 0, skipped = 0, empty = 0, failed = 0;
        var fromUtc = new DateTimeOffset(request.FromUtc.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var toUtcExclusive = new DateTimeOffset(request.ToUtc.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);

        foreach (var location in locations)
        {
            var blobs = blobsByLocation.GetValueOrDefault(location.Slug, []);
            if (blobs.Count == 0)
            {
                continue;
            }

            LoadedHours loadedHours;
            try
            {
                loadedHours = request.Reprocess
                    ? new LoadedHours(new HashSet<DateTimeOffset>(), new HashSet<DateTimeOffset>())
                    : await _warehouse.Value.GetLoadedHoursAsync(location.Slug, fromUtc, toUtcExclusive, cancellationToken);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "Failed to read which hours are already loaded for location {LocationSlug}; skipping the location.", location.Slug);
                failures.Add(ex);
                failed += blobs.Count;
                continue;
            }

            foreach (var blob in blobs.OrderBy(b => b.HourUtc).ThenBy(b => b.BlobType))
            {
                var alreadyLoaded = blob.BlobType == LocationBlobType.Indoor ? loadedHours.Indoor : loadedHours.Outdoor;
                if (alreadyLoaded.Contains(blob.HourUtc))
                {
                    skipped++;
                    continue;
                }

                try
                {
                    if (await LoadAsync(blob, cancellationToken))
                    {
                        loaded++;
                    }
                    else
                    {
                        empty++;
                    }
                }
                catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
                {
                    _logger.LogError(ex, "Failed to load blob {BlobPath} for location {LocationSlug} into the data warehouse.", blob.Path, location.Slug);
                    failures.Add(ex);
                    failed++;
                }
            }
        }

        _logger.LogInformation(
            "Data warehouse sync finished: {Loaded} blob(s) loaded, {Skipped} already loaded, {Empty} empty, {Failed} failed.",
            loaded,
            skipped,
            empty,
            failed);

        if (failures.Count > 0)
        {
            // Each failure is already logged; failing the run makes it visible as a failed invocation.
            throw new AggregateException($"Data warehouse sync had {failures.Count} failure(s); see the logged errors.", failures);
        }

        return new WarehouseSyncResult(loaded, skipped, empty, failed);
    }

    private IReadOnlyList<Location> SelectLocations(WarehouseSyncRequest request)
    {
        if (request.ToUtc < request.FromUtc)
        {
            throw new ArgumentException($"The sync range ends ({request.ToUtc:yyyy-MM-dd}) before it starts ({request.FromUtc:yyyy-MM-dd}).", nameof(request));
        }

        if (request.ToUtc.DayNumber - request.FromUtc.DayNumber + 1 > WarehouseSyncRequest.MaxDays)
        {
            throw new ArgumentException($"The sync range may span at most {WarehouseSyncRequest.MaxDays} days.", nameof(request));
        }

        var locations = _locationProvider.GetLocations();
        if (request.LocationSlug is null)
        {
            return locations;
        }

        var location = locations.SingleOrDefault(l => l.Slug == request.LocationSlug)
            ?? throw new ArgumentException($"Location '{request.LocationSlug}' is not configured.", nameof(request));

        return [location];
    }

    // Lists day by day, since paths are date first; a day that can't be listed is recorded and skipped.
    private async Task<Dictionary<string, List<LocationHourBlob>>> ListBlobsAsync(
        WarehouseSyncRequest request,
        IReadOnlyList<Location> locations,
        List<Exception> failures,
        CancellationToken cancellationToken)
    {
        var slugs = locations.Select(l => l.Slug).ToHashSet(StringComparer.Ordinal);
        var blobsByLocation = new Dictionary<string, List<LocationHourBlob>>(StringComparer.Ordinal);

        for (var day = request.FromUtc; day <= request.ToUtc; day = day.AddDays(1))
        {
            IReadOnlyList<string> paths;
            try
            {
                paths = await _blobReader.ListDayAsync(day, cancellationToken);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "Failed to list the blobs of {DayUtc}; skipping the day.", day);
                failures.Add(ex);
                continue;
            }

            foreach (var path in paths)
            {
                if (ClimateBlobPathBuilder.TryParse(path, out var blob) &&
                    blob.BlobType is LocationBlobType.Indoor or LocationBlobType.Outdoor &&
                    slugs.Contains(blob.LocationSlug))
                {
                    if (!blobsByLocation.TryGetValue(blob.LocationSlug, out var list))
                    {
                        blobsByLocation[blob.LocationSlug] = list = [];
                    }

                    list.Add(blob);
                }
            }
        }

        return blobsByLocation;
    }

    // Returns false when the blob holds nothing to store (no plausible device measurements, or no plausible outdoor values).
    private async Task<bool> LoadAsync(LocationHourBlob blob, CancellationToken cancellationToken)
    {
        var json = await _blobReader.ReadAsync(blob.Path, cancellationToken);

        if (blob.BlobType == LocationBlobType.Indoor)
        {
            var readings = DropImplausibleValues(DanfossDeviceListParser.GetDeviceReadings(json), blob.Path);
            if (readings.Count == 0)
            {
                _logger.LogWarning("Blob {BlobPath} has no device measurements; nothing was loaded.", blob.Path);
                return false;
            }

            await _warehouse.Value.UpsertIndoorAsync(blob.LocationSlug, blob.HourUtc, readings, blob.Path, cancellationToken);
            return true;
        }

        var reading = OpenMeteoResponseParser.GetCurrentReading(json);
        if (reading is null)
        {
            _logger.LogWarning("Blob {BlobPath} has no current outdoor temperature and humidity; nothing was loaded.", blob.Path);
            return false;
        }

        if (!reading.IsPlausible)
        {
            _logger.LogWarning(
                "Blob {BlobPath} has an implausible outdoor reading ({TemperatureCelsius} °C, {HumidityPercent} %); nothing was loaded.",
                blob.Path,
                reading.TemperatureCelsius,
                reading.HumidityPercent);
            return false;
        }

        await _warehouse.Value.UpsertOutdoorAsync(blob.LocationSlug, blob.HourUtc, reading, blob.Path, cancellationToken);
        return true;
    }

    // A device's implausible values (e.g. an error sentinel) are dropped and logged; a device left with no
    // measurement at all is left out.
    private List<DeviceClimateReading> DropImplausibleValues(IReadOnlyList<DeviceClimateReading> readings, string blobPath)
    {
        var kept = new List<DeviceClimateReading>();
        foreach (var reading in readings)
        {
            var plausible = reading.WithoutImplausibleValues();
            if (plausible != reading)
            {
                _logger.LogWarning(
                    "Blob {BlobPath}: device {DeviceId} ({DeviceName}) reported implausible values (temperature {TemperatureCelsius}, humidity {HumidityPercent}, target {TargetTemperatureCelsius}); they were not loaded.",
                    blobPath,
                    reading.DeviceId,
                    reading.Name,
                    reading.TemperatureCelsius,
                    reading.HumidityPercent,
                    reading.TargetTemperatureCelsius);
            }

            if (plausible.HasMeasurements)
            {
                kept.Add(plausible);
            }
        }

        return kept;
    }
}
