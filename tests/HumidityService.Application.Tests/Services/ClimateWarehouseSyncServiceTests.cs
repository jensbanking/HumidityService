using HumidityService.Application.Interfaces;
using HumidityService.Application.Models;
using HumidityService.Application.Services;
using HumidityService.Domain.Models;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Xunit;

namespace HumidityService.Application.Tests.Services;

public class ClimateWarehouseSyncServiceTests
{
    private const string IndoorJson = "{\"result\":[{\"id\":\"s1\",\"name\":\"Kælder\",\"device_type\":\"Danfoss Ally™ Room Sensor\",\"status\":[{\"code\":\"temp_current\",\"value\":161},{\"code\":\"humidity_value\",\"value\":815}]}]}";
    private const string OutdoorJson = "{\"current\":{\"temperature_2m\":8.3,\"relative_humidity_2m\":92}}";

    private static readonly Location House1 = new("aarhus-house1", "gw-1", 56.1629, 10.2039);
    private static readonly Location House2 = new("odense-house2", "gw-2", 55.4038, 10.4024);
    private static readonly DateOnly Day = new(2026, 12, 1);
    private static readonly DateTimeOffset Hour14 = new(2026, 12, 1, 14, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Hour15 = new(2026, 12, 1, 15, 0, 0, TimeSpan.Zero);

    private readonly ILocationProvider _locationProvider = Substitute.For<ILocationProvider>();
    private readonly IClimateBlobReader _blobReader = Substitute.For<IClimateBlobReader>();
    private readonly IClimateWarehouse _warehouse = Substitute.For<IClimateWarehouse>();
    private readonly TimeProvider _timeProvider = Substitute.For<TimeProvider>();
    private readonly ILogger<ClimateWarehouseSyncService> _logger = Substitute.For<ILogger<ClimateWarehouseSyncService>>();
    private bool _warehouseResolved;

    public ClimateWarehouseSyncServiceTests()
    {
        _locationProvider.GetLocations().Returns([House1, House2]);
        _timeProvider.GetUtcNow().Returns(new DateTimeOffset(2026, 12, 2, 3, 0, 5, TimeSpan.Zero));
        _warehouse.GetLoadedHoursAsync(Arg.Any<string>(), Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(NoneLoaded());
        _blobReader.ListDayAsync(Arg.Any<DateOnly>(), Arg.Any<CancellationToken>()).Returns([]);
        _blobReader.ReadAsync(Arg.Is<string>(p => p.Contains("/indoor_")), Arg.Any<CancellationToken>()).Returns(IndoorJson);
        _blobReader.ReadAsync(Arg.Is<string>(p => p.Contains("/outdoor_")), Arg.Any<CancellationToken>()).Returns(OutdoorJson);
    }

    private ClimateWarehouseSyncService CreateSut(bool enabled = true, int catchUpDays = 7) =>
        new(_locationProvider, _blobReader, new Lazy<IClimateWarehouse>(() => { _warehouseResolved = true; return _warehouse; }), new WarehouseSyncSettings(enabled, catchUpDays), _timeProvider, _logger);

    private static LoadedHours NoneLoaded() => new(new HashSet<DateTimeOffset>(), new HashSet<DateTimeOffset>());

    private static string Path(Location location, LocationBlobType type, DateTimeOffset hour) =>
        ClimateBlobPathBuilder.Build(location.Slug, type, hour);

    private void GivenBlobsOn(DateOnly day, params string[] paths) =>
        _blobReader.ListDayAsync(day, Arg.Any<CancellationToken>()).Returns(paths);

    [Fact]
    public async Task SyncAsync_Disabled_ReturnsNullWithoutTouchingStorageOrWarehouse()
    {
        var result = await CreateSut(enabled: false).SyncAsync(new WarehouseSyncRequest(Day, Day), CancellationToken.None);

        Assert.Null(result);
        Assert.False(_warehouseResolved);
        await _blobReader.DidNotReceiveWithAnyArgs().ListDayAsync(default, default);
        await _warehouse.DidNotReceiveWithAnyArgs().GetLoadedHoursAsync(default!, default, default, default);
    }

    [Fact]
    public async Task SyncAsync_LoadsIndoorAndOutdoorAndIgnoresOtherBlobs()
    {
        GivenBlobsOn(
            Day,
            ClimateBlobPathBuilder.BuildApiRaw(Hour14),
            Path(House1, LocationBlobType.SubDevices, Hour14),
            Path(House1, LocationBlobType.Indoor, Hour14),
            Path(House1, LocationBlobType.Outdoor, Hour14),
            ClimateBlobPathBuilder.Build("unconfigured", LocationBlobType.Indoor, Hour14));

        var result = await CreateSut().SyncAsync(new WarehouseSyncRequest(Day, Day), CancellationToken.None);

        Assert.Equal(new WarehouseSyncResult(2, 0, 0, 0), result);
        await _warehouse.Received(1).UpsertIndoorAsync(
            "aarhus-house1",
            Hour14,
            Arg.Is<IReadOnlyList<DeviceClimateReading>>(r => r.Single() == new DeviceClimateReading("s1", "Kælder", "Danfoss Ally™ Room Sensor", 16.1, 81.5, null)),
            Path(House1, LocationBlobType.Indoor, Hour14),
            Arg.Any<CancellationToken>());
        await _warehouse.Received(1).UpsertOutdoorAsync(
            "aarhus-house1",
            Hour14,
            new OutdoorClimateReading(8.3, 92),
            Path(House1, LocationBlobType.Outdoor, Hour14),
            Arg.Any<CancellationToken>());
        await _warehouse.DidNotReceive().GetLoadedHoursAsync("unconfigured", Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SyncAsync_SkipsHoursAlreadyLoaded()
    {
        GivenBlobsOn(
            Day,
            Path(House1, LocationBlobType.Indoor, Hour14),
            Path(House1, LocationBlobType.Outdoor, Hour14),
            Path(House1, LocationBlobType.Indoor, Hour15));
        _warehouse.GetLoadedHoursAsync("aarhus-house1", Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(new LoadedHours(new HashSet<DateTimeOffset> { Hour14 }, new HashSet<DateTimeOffset>()));

        var result = await CreateSut().SyncAsync(new WarehouseSyncRequest(Day, Day), CancellationToken.None);

        Assert.Equal(new WarehouseSyncResult(2, 1, 0, 0), result);
        await _warehouse.DidNotReceive().UpsertIndoorAsync("aarhus-house1", Hour14, Arg.Any<IReadOnlyList<DeviceClimateReading>>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _warehouse.Received(1).UpsertIndoorAsync("aarhus-house1", Hour15, Arg.Any<IReadOnlyList<DeviceClimateReading>>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _warehouse.Received(1).UpsertOutdoorAsync("aarhus-house1", Hour14, Arg.Any<OutdoorClimateReading>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SyncAsync_Reprocess_LoadsEvenLoadedHoursWithoutAskingTheWarehouse()
    {
        GivenBlobsOn(Day, Path(House1, LocationBlobType.Indoor, Hour14));

        var result = await CreateSut().SyncAsync(new WarehouseSyncRequest(Day, Day, Reprocess: true), CancellationToken.None);

        Assert.Equal(new WarehouseSyncResult(1, 0, 0, 0), result);
        await _warehouse.DidNotReceiveWithAnyArgs().GetLoadedHoursAsync(default!, default, default, default);
    }

    [Fact]
    public async Task SyncAsync_Location_LoadsOnlyThatLocation()
    {
        GivenBlobsOn(Day, Path(House1, LocationBlobType.Indoor, Hour14), Path(House2, LocationBlobType.Indoor, Hour14));

        var result = await CreateSut().SyncAsync(new WarehouseSyncRequest(Day, Day, "odense-house2"), CancellationToken.None);

        Assert.Equal(new WarehouseSyncResult(1, 0, 0, 0), result);
        await _warehouse.Received(1).UpsertIndoorAsync("odense-house2", Hour14, Arg.Any<IReadOnlyList<DeviceClimateReading>>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _warehouse.DidNotReceive().UpsertIndoorAsync("aarhus-house1", Arg.Any<DateTimeOffset>(), Arg.Any<IReadOnlyList<DeviceClimateReading>>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SyncAsync_ListsEveryDayOfTheRange()
    {
        await CreateSut().SyncAsync(new WarehouseSyncRequest(Day, Day.AddDays(2)), CancellationToken.None);

        await _blobReader.Received(1).ListDayAsync(Day, Arg.Any<CancellationToken>());
        await _blobReader.Received(1).ListDayAsync(Day.AddDays(1), Arg.Any<CancellationToken>());
        await _blobReader.Received(1).ListDayAsync(Day.AddDays(2), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SyncAsync_AsksForLoadedHoursOverTheWholeRange()
    {
        GivenBlobsOn(Day, Path(House1, LocationBlobType.Indoor, Hour14));

        await CreateSut().SyncAsync(new WarehouseSyncRequest(Day, Day.AddDays(1), "aarhus-house1"), CancellationToken.None);

        await _warehouse.Received(1).GetLoadedHoursAsync(
            "aarhus-house1",
            new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2026, 12, 3, 0, 0, 0, TimeSpan.Zero),
            Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(1, 0, null)]
    [InlineData(0, WarehouseSyncRequest.MaxDays, null)]
    [InlineData(0, 0, "unknown")]
    public async Task SyncAsync_InvalidRequest_Throws(int fromOffset, int toOffset, string? location)
    {
        var request = new WarehouseSyncRequest(Day.AddDays(fromOffset), Day.AddDays(toOffset), location);

        await Assert.ThrowsAsync<ArgumentException>(() => CreateSut().SyncAsync(request, CancellationToken.None));
        await _blobReader.DidNotReceiveWithAnyArgs().ListDayAsync(default, default);
    }

    [Fact]
    public async Task SyncAsync_RangeOfMaxDays_IsAllowed()
    {
        var result = await CreateSut().SyncAsync(new WarehouseSyncRequest(Day, Day.AddDays(WarehouseSyncRequest.MaxDays - 1)), CancellationToken.None);

        Assert.Equal(new WarehouseSyncResult(0, 0, 0, 0), result);
    }

    [Fact]
    public async Task SyncAsync_BlobFailsInOneLocation_StillLoadsTheOthersThenThrows()
    {
        GivenBlobsOn(
            Day,
            Path(House1, LocationBlobType.Indoor, Hour14),
            Path(House1, LocationBlobType.Outdoor, Hour14),
            Path(House2, LocationBlobType.Indoor, Hour14));
        _warehouse.UpsertIndoorAsync("aarhus-house1", Arg.Any<DateTimeOffset>(), Arg.Any<IReadOnlyList<DeviceClimateReading>>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("sql down"));

        var exception = await Assert.ThrowsAsync<AggregateException>(() => CreateSut().SyncAsync(new WarehouseSyncRequest(Day, Day), CancellationToken.None));

        Assert.IsType<InvalidOperationException>(Assert.Single(exception.InnerExceptions));
        await _warehouse.Received(1).UpsertOutdoorAsync("aarhus-house1", Hour14, Arg.Any<OutdoorClimateReading>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _warehouse.Received(1).UpsertIndoorAsync("odense-house2", Hour14, Arg.Any<IReadOnlyList<DeviceClimateReading>>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SyncAsync_MalformedBlob_IsFailureButOthersLoad()
    {
        GivenBlobsOn(Day, Path(House1, LocationBlobType.Indoor, Hour14), Path(House1, LocationBlobType.Indoor, Hour15));
        _blobReader.ReadAsync(Path(House1, LocationBlobType.Indoor, Hour14), Arg.Any<CancellationToken>()).Returns("not json");

        var exception = await Assert.ThrowsAsync<AggregateException>(() => CreateSut().SyncAsync(new WarehouseSyncRequest(Day, Day), CancellationToken.None));

        Assert.Single(exception.InnerExceptions);
        await _warehouse.Received(1).UpsertIndoorAsync("aarhus-house1", Hour15, Arg.Any<IReadOnlyList<DeviceClimateReading>>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SyncAsync_LoadedHoursFailForOneLocation_OtherLocationStillLoads()
    {
        GivenBlobsOn(Day, Path(House1, LocationBlobType.Indoor, Hour14), Path(House2, LocationBlobType.Indoor, Hour14));
        _warehouse.GetLoadedHoursAsync("aarhus-house1", Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new TimeoutException());

        await Assert.ThrowsAsync<AggregateException>(() => CreateSut().SyncAsync(new WarehouseSyncRequest(Day, Day), CancellationToken.None));

        await _warehouse.DidNotReceive().UpsertIndoorAsync("aarhus-house1", Arg.Any<DateTimeOffset>(), Arg.Any<IReadOnlyList<DeviceClimateReading>>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _warehouse.Received(1).UpsertIndoorAsync("odense-house2", Hour14, Arg.Any<IReadOnlyList<DeviceClimateReading>>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SyncAsync_DayCannotBeListed_OtherDaysStillLoadThenThrows()
    {
        _blobReader.ListDayAsync(Day, Arg.Any<CancellationToken>()).ThrowsAsync(new IOException("storage down"));
        var nextHour = Hour14.AddDays(1);
        GivenBlobsOn(Day.AddDays(1), Path(House1, LocationBlobType.Indoor, nextHour));

        await Assert.ThrowsAsync<AggregateException>(() => CreateSut().SyncAsync(new WarehouseSyncRequest(Day, Day.AddDays(1)), CancellationToken.None));

        await _warehouse.Received(1).UpsertIndoorAsync("aarhus-house1", nextHour, Arg.Any<IReadOnlyList<DeviceClimateReading>>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SyncAsync_BlobsWithNothingToStore_AreSkippedNotFailed()
    {
        GivenBlobsOn(Day, Path(House1, LocationBlobType.Indoor, Hour14), Path(House1, LocationBlobType.Outdoor, Hour14));
        _blobReader.ReadAsync(Path(House1, LocationBlobType.Indoor, Hour14), Arg.Any<CancellationToken>())
            .Returns("{\"result\":[{\"id\":\"gw\",\"name\":\"Gateway\",\"status\":[]}]}");
        _blobReader.ReadAsync(Path(House1, LocationBlobType.Outdoor, Hour14), Arg.Any<CancellationToken>())
            .Returns("{\"current\":{\"temperature_2m\":null,\"relative_humidity_2m\":92}}");

        var result = await CreateSut().SyncAsync(new WarehouseSyncRequest(Day, Day), CancellationToken.None);

        Assert.Equal(new WarehouseSyncResult(0, 0, 2, 0), result);
        await _warehouse.DidNotReceiveWithAnyArgs().UpsertIndoorAsync(default!, default, default!, default!, default);
        await _warehouse.DidNotReceiveWithAnyArgs().UpsertOutdoorAsync(default!, default, default!, default!, default);
    }

    [Fact]
    public async Task SyncAsync_ImplausibleDeviceValues_AreDroppedAndOtherValuesLoaded()
    {
        GivenBlobsOn(Day, Path(House1, LocationBlobType.Indoor, Hour14));
        _blobReader.ReadAsync(Path(House1, LocationBlobType.Indoor, Hour14), Arg.Any<CancellationToken>()).Returns("""
            {"result":[
              {"id":"s1","name":"Kælder","status":[{"code":"temp_current","value":32767},{"code":"humidity_value","value":815}]},
              {"id":"s2","name":"Loft","status":[{"code":"temp_current","value":32767}]}
            ]}
            """);

        var result = await CreateSut().SyncAsync(new WarehouseSyncRequest(Day, Day), CancellationToken.None);

        Assert.Equal(new WarehouseSyncResult(1, 0, 0, 0), result);
        await _warehouse.Received(1).UpsertIndoorAsync(
            "aarhus-house1",
            Hour14,
            Arg.Is<IReadOnlyList<DeviceClimateReading>>(r => r.Single() == new DeviceClimateReading("s1", "Kælder", null, null, 81.5, null)),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SyncAsync_ImplausibleOutdoorReading_IsEmptyNotLoaded()
    {
        GivenBlobsOn(Day, Path(House1, LocationBlobType.Outdoor, Hour14));
        _blobReader.ReadAsync(Path(House1, LocationBlobType.Outdoor, Hour14), Arg.Any<CancellationToken>())
            .Returns("{\"current\":{\"temperature_2m\":8.3,\"relative_humidity_2m\":140}}");

        var result = await CreateSut().SyncAsync(new WarehouseSyncRequest(Day, Day), CancellationToken.None);

        Assert.Equal(new WarehouseSyncResult(0, 0, 1, 0), result);
        await _warehouse.DidNotReceiveWithAnyArgs().UpsertOutdoorAsync(default!, default, default!, default!, default);
    }

    [Fact]
    public async Task SyncAsync_Cancelled_PropagatesWithoutContinuing()
    {
        using var cts = new CancellationTokenSource();
        GivenBlobsOn(Day, Path(House1, LocationBlobType.Indoor, Hour14), Path(House2, LocationBlobType.Indoor, Hour14));
        _warehouse.UpsertIndoorAsync("aarhus-house1", Arg.Any<DateTimeOffset>(), Arg.Any<IReadOnlyList<DeviceClimateReading>>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                cts.Cancel();
                return Task.FromException(new OperationCanceledException(cts.Token));
            });

        await Assert.ThrowsAsync<OperationCanceledException>(() => CreateSut().SyncAsync(new WarehouseSyncRequest(Day, Day), cts.Token));

        await _warehouse.DidNotReceive().UpsertIndoorAsync("odense-house2", Arg.Any<DateTimeOffset>(), Arg.Any<IReadOnlyList<DeviceClimateReading>>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SyncRecentAsync_CoversCatchUpDaysUpToToday()
    {
        await CreateSut(catchUpDays: 2).SyncRecentAsync(CancellationToken.None);

        await _blobReader.Received(1).ListDayAsync(new DateOnly(2026, 11, 30), Arg.Any<CancellationToken>());
        await _blobReader.Received(1).ListDayAsync(new DateOnly(2026, 12, 1), Arg.Any<CancellationToken>());
        await _blobReader.Received(1).ListDayAsync(new DateOnly(2026, 12, 2), Arg.Any<CancellationToken>());
        await _blobReader.Received(3).ListDayAsync(Arg.Any<DateOnly>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SyncRecentAsync_Disabled_ReturnsNull()
    {
        Assert.Null(await CreateSut(enabled: false).SyncRecentAsync(CancellationToken.None));
    }
}
