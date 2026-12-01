using HumidityService.Infrastructure.Persistence.Dwh.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumidityService.Infrastructure.Persistence.Dwh.Configurations;

/// <summary>
/// Maps <see cref="FactIndoorClimateReading"/> to <c>dwh.FactIndoorClimateReading</c>, keyed by
/// date, hour and room so a reading can only be stored once.
/// </summary>
public sealed class FactIndoorClimateReadingConfiguration : IEntityTypeConfiguration<FactIndoorClimateReading>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<FactIndoorClimateReading> builder)
    {
        builder.ToTable(nameof(FactIndoorClimateReading));
        builder.HasKey(f => new { f.DateKey, f.TimeKey, f.LocationRoomKey });
        FactConfiguration.ConfigureCommon(builder, f => f.Date, f => f.Time, f => f.LocationRoom);

        builder.Property(f => f.TemperatureCelsius).HasColumnType(FactConfiguration.MeasureColumnType);
        builder.Property(f => f.HumidityPercent).HasColumnType(FactConfiguration.MeasureColumnType);
        builder.Property(f => f.TargetTemperatureCelsius).HasColumnType(FactConfiguration.MeasureColumnType);
    }
}
