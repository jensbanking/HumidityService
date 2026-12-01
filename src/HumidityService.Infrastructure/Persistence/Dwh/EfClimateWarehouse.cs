using System.Data;
using HumidityService.Application.Interfaces;
using HumidityService.Application.Models;
using HumidityService.Domain.Models;
using HumidityService.Infrastructure.Persistence.Dwh.Entities;
using Microsoft.EntityFrameworkCore;

namespace HumidityService.Infrastructure.Persistence.Dwh;

/// <summary>
/// <see cref="IClimateWarehouse"/> on <see cref="HumidityDwhContext"/>. Each write runs in one serializable
/// transaction inside EF Core's retrying execution strategy: dimension rows are found or added, then the hour's
/// fact rows are inserted or updated. Two loads of the same hour therefore can't both add a row - one of them
/// deadlocks, is retried, and then updates what the other wrote.
/// </summary>
public sealed class EfClimateWarehouse : IClimateWarehouse
{
    private readonly HumidityDwhContext _context;
    private readonly TimeProvider _timeProvider;

    /// <summary>Initializes a new instance of <see cref="EfClimateWarehouse"/>.</summary>
    public EfClimateWarehouse(HumidityDwhContext context, TimeProvider timeProvider)
    {
        _context = context;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc />
    public async Task<LoadedHours> GetLoadedHoursAsync(string locationSlug, DateTimeOffset fromUtc, DateTimeOffset toUtcExclusive, CancellationToken cancellationToken)
    {
        var fromKey = DimDate.KeyFor(DateOnly.FromDateTime(fromUtc.UtcDateTime));
        var toKey = DimDate.KeyFor(DateOnly.FromDateTime(toUtcExclusive.UtcDateTime));

        var indoor = await _context.FactIndoorClimateReadings
            .Where(f => f.LocationRoom!.LocationSlug == locationSlug && f.DateKey >= fromKey && f.DateKey <= toKey)
            .Select(f => new { f.DateKey, f.TimeKey })
            .Distinct()
            .ToListAsync(cancellationToken);

        var outdoor = await _context.FactOutdoorClimateReadings
            .Where(f => f.LocationRoom!.LocationSlug == locationSlug && f.DateKey >= fromKey && f.DateKey <= toKey)
            .Select(f => new { f.DateKey, f.TimeKey })
            .ToListAsync(cancellationToken);

        HashSet<DateTimeOffset> InRange(IEnumerable<DateTimeOffset> hours) =>
            hours.Where(h => h >= fromUtc && h < toUtcExclusive).ToHashSet();

        return new LoadedHours(
            InRange(indoor.Select(k => ToHour(k.DateKey, k.TimeKey))),
            InRange(outdoor.Select(k => ToHour(k.DateKey, k.TimeKey))));
    }

    /// <inheritdoc />
    public Task UpsertIndoorAsync(string locationSlug, DateTimeOffset hourUtc, IReadOnlyList<DeviceClimateReading> readings, string sourceBlobPath, CancellationToken cancellationToken)
    {
        // The last reading wins if a blob lists a device twice.
        var byDevice = readings
            .GroupBy(r => r.DeviceId, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Last(), StringComparer.Ordinal);

        return InTransactionAsync(
            async ct =>
            {
                var (dateKey, timeKey) = await EnsureDateAsync(hourUtc, ct);

                var rooms = await _context.DimLocationRooms
                    .Where(r => r.LocationSlug == locationSlug && !r.IsLocationLevel)
                    .ToListAsync(ct);
                var roomsByDevice = rooms.ToDictionary(r => r.DanfossDeviceId!, StringComparer.Ordinal);

                foreach (var reading in byDevice.Values)
                {
                    if (roomsByDevice.TryGetValue(reading.DeviceId, out var room))
                    {
                        // SCD type 1: the latest name and type overwrite the old ones.
                        room.RoomName = reading.Name;
                        room.DeviceType = reading.DeviceType ?? room.DeviceType;
                    }
                    else
                    {
                        room = DimLocationRoom.ForRoom(locationSlug, reading.DeviceId, reading.Name, reading.DeviceType);
                        _context.DimLocationRooms.Add(room);
                        roomsByDevice[reading.DeviceId] = room;
                    }
                }

                await _context.SaveChangesAsync(ct);

                var roomKeys = byDevice.Keys.Select(id => roomsByDevice[id].LocationRoomKey).ToList();
                var existing = await _context.FactIndoorClimateReadings
                    .Where(f => f.DateKey == dateKey && f.TimeKey == timeKey && roomKeys.Contains(f.LocationRoomKey))
                    .ToDictionaryAsync(f => f.LocationRoomKey, ct);

                var loadedAtUtc = _timeProvider.GetUtcNow().UtcDateTime;
                foreach (var reading in byDevice.Values)
                {
                    var roomKey = roomsByDevice[reading.DeviceId].LocationRoomKey;
                    if (!existing.TryGetValue(roomKey, out var fact))
                    {
                        fact = new FactIndoorClimateReading { DateKey = dateKey, TimeKey = timeKey, LocationRoomKey = roomKey };
                        _context.FactIndoorClimateReadings.Add(fact);
                    }

                    fact.TemperatureCelsius = ToMeasure(reading.TemperatureCelsius);
                    fact.HumidityPercent = ToMeasure(reading.HumidityPercent);
                    fact.TargetTemperatureCelsius = ToMeasure(reading.TargetTemperatureCelsius);
                    fact.SourceBlobPath = sourceBlobPath;
                    fact.LoadedAtUtc = loadedAtUtc;
                }

                await _context.SaveChangesAsync(ct);
            },
            cancellationToken);
    }

    /// <inheritdoc />
    public Task UpsertOutdoorAsync(string locationSlug, DateTimeOffset hourUtc, OutdoorClimateReading reading, string sourceBlobPath, CancellationToken cancellationToken) =>
        InTransactionAsync(
            async ct =>
            {
                var (dateKey, timeKey) = await EnsureDateAsync(hourUtc, ct);

                var location = await _context.DimLocationRooms
                    .SingleOrDefaultAsync(r => r.LocationSlug == locationSlug && r.IsLocationLevel, ct);
                if (location is null)
                {
                    location = DimLocationRoom.ForLocation(locationSlug);
                    _context.DimLocationRooms.Add(location);
                    await _context.SaveChangesAsync(ct);
                }

                var fact = await _context.FactOutdoorClimateReadings
                    .SingleOrDefaultAsync(f => f.DateKey == dateKey && f.TimeKey == timeKey && f.LocationRoomKey == location.LocationRoomKey, ct);
                if (fact is null)
                {
                    fact = new FactOutdoorClimateReading { DateKey = dateKey, TimeKey = timeKey, LocationRoomKey = location.LocationRoomKey };
                    _context.FactOutdoorClimateReadings.Add(fact);
                }

                fact.TemperatureCelsius = ToMeasure(reading.TemperatureCelsius)!.Value;
                fact.HumidityPercent = ToMeasure(reading.HumidityPercent)!.Value;
                fact.SourceBlobPath = sourceBlobPath;
                fact.LoadedAtUtc = _timeProvider.GetUtcNow().UtcDateTime;

                await _context.SaveChangesAsync(ct);
            },
            cancellationToken);

    // Runs the work in a serializable transaction; on a transient failure (incl. a deadlock) EF's execution
    // strategy runs it again from scratch, so tracked entities from the failed attempt are cleared first.
    private Task InTransactionAsync(Func<CancellationToken, Task> work, CancellationToken cancellationToken) =>
        _context.Database.CreateExecutionStrategy().ExecuteAsync(
            async ct =>
            {
                _context.ChangeTracker.Clear();
                await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
                await work(ct);
                await transaction.CommitAsync(ct);
                _context.ChangeTracker.Clear();
            },
            cancellationToken);

    private async Task<(int DateKey, byte TimeKey)> EnsureDateAsync(DateTimeOffset hourUtc, CancellationToken cancellationToken)
    {
        var utc = hourUtc.UtcDateTime;
        var date = DateOnly.FromDateTime(utc);
        var dateKey = DimDate.KeyFor(date);

        if (!await _context.DimDates.AnyAsync(d => d.DateKey == dateKey, cancellationToken))
        {
            _context.DimDates.Add(DimDate.Create(date));
            await _context.SaveChangesAsync(cancellationToken);
        }

        return (dateKey, (byte)utc.Hour);
    }

    // The fact columns are decimal(4,1): one decimal, as Danfoss and Open-Meteo report them.
    private static decimal? ToMeasure(double? value) =>
        value is null ? null : Math.Round((decimal)value.Value, 1, MidpointRounding.AwayFromZero);

    private static DateTimeOffset ToHour(int dateKey, byte timeKey) =>
        new(dateKey / 10000, dateKey / 100 % 100, dateKey % 100, timeKey, 0, 0, TimeSpan.Zero);
}
