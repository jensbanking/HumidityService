using HumidityService.Domain.Models;
using HumidityService.Infrastructure.Persistence.Dwh;
using HumidityService.Infrastructure.Persistence.Dwh.Entities;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace HumidityService.Infrastructure.Tests.Persistence.Dwh;

/// <summary>Runs against a real SQL Server (see <see cref="SqlServerDatabaseFixture"/>); each test uses its own location.</summary>
public sealed class EfClimateWarehouseTests : IClassFixture<SqlServerDatabaseFixture>
{
    private static readonly DateTimeOffset Hour = new(2026, 12, 1, 14, 0, 0, TimeSpan.Zero);
    private readonly SqlServerDatabaseFixture _database;

    public EfClimateWarehouseTests(SqlServerDatabaseFixture database)
    {
        _database = database;
        _database.SkipIfUnavailable();
    }

    private EfClimateWarehouse CreateSut(HumidityDwhContext context) => new(context, TimeProvider.System);

    private static DeviceClimateReading Sensor(string id = "sensor-1", string name = "Kælder", double? humidity = 81.5) =>
        new(id, name, "Danfoss Ally™ Room Sensor", 16.1, humidity, null);

    private static DeviceClimateReading Thermostat(string id = "trv-1") =>
        new(id, "Stue", "Danfoss Ally™ Radiator Thermostat", 21.46, null, 21.0);

    [Fact]
    public async Task UpsertIndoorAsync_NewHour_AddsDateRoomsAndFacts()
    {
        await using (var context = _database.CreateContext())
        {
            await CreateSut(context).UpsertIndoorAsync("indoor-new", Hour, [Sensor(), Thermostat()], "path/indoor.json", CancellationToken.None);
        }

        await using var check = _database.CreateContext();
        var facts = await check.FactIndoorClimateReadings.Include(f => f.LocationRoom)
            .Where(f => f.LocationRoom!.LocationSlug == "indoor-new")
            .OrderBy(f => f.LocationRoom!.DanfossDeviceId)
            .ToListAsync();

        Assert.Equal(2, facts.Count);
        var sensor = facts[0];
        Assert.Equal(("sensor-1", "Kælder", "Danfoss Ally™ Room Sensor"), (sensor.LocationRoom!.DanfossDeviceId, sensor.LocationRoom.RoomName, sensor.LocationRoom.DeviceType));
        Assert.Equal((20261201, (byte)14), (sensor.DateKey, sensor.TimeKey));
        Assert.Equal((16.1m, 81.5m, (decimal?)null), (sensor.TemperatureCelsius, sensor.HumidityPercent, sensor.TargetTemperatureCelsius));
        Assert.Equal("path/indoor.json", sensor.SourceBlobPath);
        var thermostat = facts[1];
        Assert.Equal((21.5m, (decimal?)null, 21.0m), (thermostat.TemperatureCelsius, thermostat.HumidityPercent, thermostat.TargetTemperatureCelsius));
        Assert.Equal("tirsdag", (await check.DimDates.SingleAsync(d => d.DateKey == 20261201)).DayName);
    }

    [Fact]
    public async Task UpsertIndoorAsync_SameHourAgain_UpdatesInsteadOfDuplicating()
    {
        await using (var context = _database.CreateContext())
        {
            var sut = CreateSut(context);
            await sut.UpsertIndoorAsync("indoor-again", Hour, [Sensor()], "first.json", CancellationToken.None);
            await sut.UpsertIndoorAsync("indoor-again", Hour, [Sensor(name: "Vaskerum", humidity: 70.0)], "second.json", CancellationToken.None);
        }

        await using var check = _database.CreateContext();
        var room = await check.DimLocationRooms.SingleAsync(r => r.LocationSlug == "indoor-again");
        var fact = await check.FactIndoorClimateReadings.SingleAsync(f => f.LocationRoomKey == room.LocationRoomKey);
        Assert.Equal("Vaskerum", room.RoomName);
        Assert.Equal((70.0m, "second.json"), (fact.HumidityPercent, fact.SourceBlobPath));
    }

    [Fact]
    public async Task UpsertIndoorAsync_DeviceIdsDifferingOnlyInCase_AreSeparateRooms()
    {
        await using (var context = _database.CreateContext())
        {
            await CreateSut(context).UpsertIndoorAsync("indoor-case", Hour, [Sensor("bfA1"), Sensor("bfa1")], "x.json", CancellationToken.None);
        }

        await using var check = _database.CreateContext();
        Assert.Equal(2, await check.DimLocationRooms.CountAsync(r => r.LocationSlug == "indoor-case"));
    }

    [Fact]
    public async Task UpsertIndoorAsync_DeviceListedTwice_LastReadingWins()
    {
        await using (var context = _database.CreateContext())
        {
            await CreateSut(context).UpsertIndoorAsync("indoor-twice", Hour, [Sensor(humidity: 50), Sensor(humidity: 60)], "x.json", CancellationToken.None);
        }

        await using var check = _database.CreateContext();
        var fact = await check.FactIndoorClimateReadings.SingleAsync(f => f.LocationRoom!.LocationSlug == "indoor-twice");
        Assert.Equal(60m, fact.HumidityPercent);
    }

    [Fact]
    public async Task UpsertIndoorAsync_ConcurrentLoadsOfOneHour_StoreEachRowOnce()
    {
        var loads = Enumerable.Range(0, 4).Select(async _ =>
        {
            await using var context = _database.CreateContext();
            await CreateSut(context).UpsertIndoorAsync("indoor-race", Hour.AddDays(30), [Sensor(), Thermostat()], "x.json", CancellationToken.None);
        });

        await Task.WhenAll(loads);

        await using var check = _database.CreateContext();
        Assert.Equal(2, await check.DimLocationRooms.CountAsync(r => r.LocationSlug == "indoor-race"));
        Assert.Equal(2, await check.FactIndoorClimateReadings.CountAsync(f => f.LocationRoom!.LocationSlug == "indoor-race"));
    }

    [Fact]
    public async Task UpsertOutdoorAsync_AddsLocationRowAndUpdatesOnReload()
    {
        await using (var context = _database.CreateContext())
        {
            var sut = CreateSut(context);
            await sut.UpsertOutdoorAsync("outdoor-1", Hour, new OutdoorClimateReading(8.3, 92), "first.json", CancellationToken.None);
            await sut.UpsertOutdoorAsync("outdoor-1", Hour, new OutdoorClimateReading(-2.04, 95), "second.json", CancellationToken.None);
        }

        await using var check = _database.CreateContext();
        var location = await check.DimLocationRooms.SingleAsync(r => r.LocationSlug == "outdoor-1");
        var fact = await check.FactOutdoorClimateReadings.SingleAsync(f => f.LocationRoomKey == location.LocationRoomKey);
        Assert.True(location.IsLocationLevel);
        Assert.Equal((-2.0m, 95m, "second.json"), (fact.TemperatureCelsius, fact.HumidityPercent, fact.SourceBlobPath));
    }

    [Fact]
    public async Task GetLoadedHoursAsync_ReturnsTheLocationsHoursInRange()
    {
        await using var context = _database.CreateContext();
        var sut = CreateSut(context);
        await sut.UpsertIndoorAsync("loaded-1", Hour, [Sensor()], "x.json", CancellationToken.None);
        await sut.UpsertIndoorAsync("loaded-1", Hour.AddHours(1), [Sensor()], "x.json", CancellationToken.None);
        await sut.UpsertIndoorAsync("loaded-1", Hour.AddDays(1), [Sensor()], "x.json", CancellationToken.None);
        await sut.UpsertOutdoorAsync("loaded-1", Hour, new OutdoorClimateReading(1, 2), "x.json", CancellationToken.None);
        await sut.UpsertIndoorAsync("loaded-other", Hour.AddHours(2), [Sensor()], "x.json", CancellationToken.None);

        var dayStart = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
        var loaded = await sut.GetLoadedHoursAsync("loaded-1", dayStart, dayStart.AddDays(1), CancellationToken.None);

        Assert.Equal([Hour, Hour.AddHours(1)], loaded.Indoor.Order());
        Assert.Equal([Hour], loaded.Outdoor);
    }
}
