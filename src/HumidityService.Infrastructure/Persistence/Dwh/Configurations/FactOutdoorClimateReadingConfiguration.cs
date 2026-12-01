using HumidityService.Infrastructure.Persistence.Dwh.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumidityService.Infrastructure.Persistence.Dwh.Configurations;

/// <summary>
/// Maps <see cref="FactOutdoorClimateReading"/> to <c>dwh.FactOutdoorClimateReading</c>, keyed by
/// date, hour and location so a reading can only be stored once.
/// </summary>
public sealed class FactOutdoorClimateReadingConfiguration : IEntityTypeConfiguration<FactOutdoorClimateReading>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<FactOutdoorClimateReading> builder)
    {
        builder.ToTable(nameof(FactOutdoorClimateReading));
        builder.HasKey(f => new { f.DateKey, f.TimeKey, f.LocationRoomKey });
        FactConfiguration.ConfigureCommon(builder, f => f.Date, f => f.Time, f => f.LocationRoom);

        builder.Property(f => f.TemperatureCelsius).HasColumnType(FactConfiguration.MeasureColumnType);
        builder.Property(f => f.HumidityPercent).HasColumnType(FactConfiguration.MeasureColumnType);
    }
}
