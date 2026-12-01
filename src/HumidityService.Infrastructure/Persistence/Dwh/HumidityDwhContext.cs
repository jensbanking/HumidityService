using HumidityService.Infrastructure.Persistence.Dwh.Entities;
using Microsoft.EntityFrameworkCore;

namespace HumidityService.Infrastructure.Persistence.Dwh;

/// <summary>
/// EF Core context for the climate data warehouse: a star schema in the <c>dwh</c> schema with the
/// dimensions <see cref="DimDate"/>, <see cref="DimTime"/> and <see cref="DimLocationRoom"/> and the facts
/// <see cref="FactIndoorClimateReading"/> and <see cref="FactOutdoorClimateReading"/>.
/// </summary>
/// <param name="options">The context options; see <see cref="HumidityDwhSqlServer.Configure"/>.</param>
public class HumidityDwhContext(DbContextOptions<HumidityDwhContext> options) : DbContext(options)
{
    /// <summary>The database schema holding every warehouse table.</summary>
    public const string Schema = "dwh";

    /// <summary>The date dimension.</summary>
    public DbSet<DimDate> DimDates => Set<DimDate>();

    /// <summary>The time-of-day dimension (hour grain).</summary>
    public DbSet<DimTime> DimTimes => Set<DimTime>();

    /// <summary>The location and room dimension.</summary>
    public DbSet<DimLocationRoom> DimLocationRooms => Set<DimLocationRoom>();

    /// <summary>Indoor readings, one per room per hour.</summary>
    public DbSet<FactIndoorClimateReading> FactIndoorClimateReadings => Set<FactIndoorClimateReading>();

    /// <summary>Outdoor readings, one per location per hour.</summary>
    public DbSet<FactOutdoorClimateReading> FactOutdoorClimateReadings => Set<FactOutdoorClimateReading>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(HumidityDwhContext).Assembly);
    }
}
