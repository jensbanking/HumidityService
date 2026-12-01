using HumidityService.Application.DependencyInjection;
using HumidityService.Application.Interfaces;
using HumidityService.Domain.Models;
using HumidityService.Infrastructure.DependencyInjection;
using HumidityService.Infrastructure.Persistence.Dwh;
using HumidityService.Infrastructure.Persistence.Dwh.Configurations;
using HumidityService.Infrastructure.Persistence.Dwh.Entities;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.SqlServer.Storage.Internal;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace HumidityService.Infrastructure.Tests.Persistence.Dwh;

/// <summary>Checks the warehouse model and migrations without a database: nothing here opens a connection.</summary>
public class HumidityDwhContextTests
{
    private const string ConnectionString = "Server=unused;Database=HumidityDwh;";

    private static HumidityDwhContext CreateContext()
    {
        var builder = new DbContextOptionsBuilder<HumidityDwhContext>();
        HumidityDwhSqlServer.Configure(builder, ConnectionString);
        return new HumidityDwhContext(builder.Options);
    }

    private static IEntityType EntityType<T>(HumidityDwhContext context) =>
        context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(T))!;

    [Fact]
    public void Model_HasNoChangesMissingFromMigrations()
    {
        using var context = CreateContext();

        Assert.False(context.Database.HasPendingModelChanges());
    }

    [Fact]
    public void Migrations_ScriptCreatesSchemaTablesAndSeed()
    {
        using var context = CreateContext();

        var script = context.GetService<IMigrator>().GenerateScript();

        Assert.Contains("CREATE SCHEMA [dwh]", script);
        foreach (var table in new[] { "DimDate", "DimTime", "DimLocationRoom", "FactIndoorClimateReading", "FactOutdoorClimateReading" })
        {
            Assert.Contains($"CREATE TABLE [dwh].[{table}]", script);
        }

        Assert.Contains("'23:00'", script);
        Assert.Contains("[dwh].[__EFMigrationsHistory]", script);
    }

    [Fact]
    public void Migrations_DownScriptDropsEverything()
    {
        using var context = CreateContext();
        var migrator = context.GetService<IMigrator>();
        var initial = context.Database.GetMigrations().First();

        var script = migrator.GenerateScript(fromMigration: initial, toMigration: Migration.InitialDatabase);

        Assert.Contains("DROP TABLE [dwh].[FactIndoorClimateReading]", script);
        Assert.Contains("DROP TABLE [dwh].[DimLocationRoom]", script);
    }

    [Fact]
    public void Model_PutsEveryTableInDwhSchema()
    {
        using var context = CreateContext();

        Assert.All(
            context.GetService<IDesignTimeModel>().Model.GetEntityTypes(),
            entity => Assert.Equal(HumidityDwhContext.Schema, entity.GetSchema()));
    }

    [Theory]
    [InlineData(typeof(FactIndoorClimateReading))]
    [InlineData(typeof(FactOutdoorClimateReading))]
    public void Facts_AreKeyedByDateHourAndLocationRoom(Type factType)
    {
        using var context = CreateContext();
        var entity = context.GetService<IDesignTimeModel>().Model.FindEntityType(factType)!;

        Assert.Equal(
            ["DateKey", "TimeKey", "LocationRoomKey"],
            entity.FindPrimaryKey()!.Properties.Select(p => p.Name));
        Assert.All(entity.GetForeignKeys(), fk => Assert.Equal(DeleteBehavior.Restrict, fk.DeleteBehavior));
        Assert.Equal(
            [typeof(DimDate), typeof(DimLocationRoom), typeof(DimTime)],
            entity.GetForeignKeys().Select(fk => fk.PrincipalEntityType.ClrType).OrderBy(t => t.Name));
        Assert.All(
            entity.GetProperties().Where(p => p.ClrType == typeof(decimal) || p.ClrType == typeof(decimal?)),
            p => Assert.Equal("decimal(4,1)", p.GetColumnType()));
    }

    [Fact]
    public void IndoorFact_AllowsMissingMeasures()
    {
        using var context = CreateContext();
        var entity = EntityType<FactIndoorClimateReading>(context);

        Assert.True(entity.FindProperty(nameof(FactIndoorClimateReading.TemperatureCelsius))!.IsNullable);
        Assert.True(entity.FindProperty(nameof(FactIndoorClimateReading.HumidityPercent))!.IsNullable);
        Assert.True(entity.FindProperty(nameof(FactIndoorClimateReading.TargetTemperatureCelsius))!.IsNullable);
    }

    [Fact]
    public void DimLocationRoom_HasUniqueRoomAndLocationIndexesAndLevelCheck()
    {
        using var context = CreateContext();
        var entity = EntityType<DimLocationRoom>(context);

        var room = entity.GetIndexes().Single(i => i.GetDatabaseName() == "UX_DimLocationRoom_Room");
        Assert.True(room.IsUnique);
        Assert.Equal(["LocationSlug", "DanfossDeviceId"], room.Properties.Select(p => p.Name));
        Assert.Equal("[DanfossDeviceId] IS NOT NULL", room.GetFilter());

        var location = entity.GetIndexes().Single(i => i.GetDatabaseName() == "UX_DimLocationRoom_Location");
        Assert.True(location.IsUnique);
        Assert.Equal(["LocationSlug"], location.Properties.Select(p => p.Name));
        Assert.Equal("[IsLocationLevel] = 1", location.GetFilter());

        Assert.Contains(entity.GetCheckConstraints(), c => c.Name == DimLocationRoomConfiguration.LevelCheckConstraintName);
        Assert.Equal(
            DimLocationRoomConfiguration.DeviceIdCollation,
            entity.FindProperty(nameof(DimLocationRoom.DanfossDeviceId))!.GetCollation());
        Assert.Equal(
            DimLocationRoomConfiguration.RoomNameCollation,
            entity.FindProperty(nameof(DimLocationRoom.RoomName))!.GetCollation());
        Assert.Equal(Location.MaxSlugLength, entity.FindProperty(nameof(DimLocationRoom.LocationSlug))!.GetMaxLength());
    }

    [Fact]
    public void DimDate_HasUniqueDate()
    {
        using var context = CreateContext();
        var entity = EntityType<DimDate>(context);

        Assert.Contains(entity.GetIndexes(), i => i.IsUnique && i.Properties.Single().Name == nameof(DimDate.Date));
        Assert.Equal(ValueGenerated.Never, entity.FindProperty(nameof(DimDate.DateKey))!.ValueGenerated);
    }

    [Fact]
    public void DimTime_IsSeededWithEveryHour()
    {
        using var context = CreateContext();

        var seed = EntityType<DimTime>(context).GetSeedData().ToList();

        Assert.Equal(Enumerable.Range(0, 24), seed.Select(row => (int)(byte)row[nameof(DimTime.TimeKey)]!));
    }

    [Fact]
    public void Configure_RetriesTransientFailures()
    {
        using var context = CreateContext();

        Assert.IsType<SqlServerRetryingExecutionStrategy>(context.Database.CreateExecutionStrategy());
    }

    [Fact]
    public void Configure_KeepsMigrationsHistoryInDwhSchema()
    {
        using var context = CreateContext();

        var history = context.GetService<IHistoryRepository>().GetCreateScript();

        Assert.Contains("[dwh].[__EFMigrationsHistory]", history);
    }

    [Fact]
    public void AddHumidityInfrastructure_WithConnectionString_ResolvesContext()
    {
        using var provider = BuildProvider(new Dictionary<string, string?> { ["SqlConnectionString"] = ConnectionString });

        using var scope = provider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<HumidityDwhContext>();

        Assert.Equal("unused", new SqlConnectionStringBuilder(context.Database.GetConnectionString()).DataSource);
    }

    [Fact]
    public void AddHumidityInfrastructure_WithoutConnectionString_ThrowsWhenContextIsResolved()
    {
        using var provider = BuildProvider(new Dictionary<string, string?>());

        using var scope = provider.CreateScope();
        var exception = Assert.Throws<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService<HumidityDwhContext>());

        Assert.Contains("SqlConnectionString", exception.Message);
    }

    [Fact]
    public async Task DisabledSync_WithoutConnectionString_RunsWithoutTouchingTheDatabase()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["DwhSync:Enabled"] = "false",
            ["Locations"] = "[{\"slug\":\"aarhus-house1\",\"danfossGatewayId\":\"gw-1\",\"latitude\":56.1629,\"longitude\":10.2039}]",
        }).Build();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddLogging();
        services.AddHumidityApplication();
        services.AddHumidityInfrastructure(configuration);
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();

        var sync = scope.ServiceProvider.GetRequiredService<IClimateWarehouseSyncService>();

        Assert.Null(await sync.SyncRecentAsync(CancellationToken.None));
    }

    private static ServiceProvider BuildProvider(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddHumidityInfrastructure(configuration);
        return services.BuildServiceProvider();
    }
}
