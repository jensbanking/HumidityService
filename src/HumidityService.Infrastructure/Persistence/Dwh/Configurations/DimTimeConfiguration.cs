using HumidityService.Infrastructure.Persistence.Dwh.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumidityService.Infrastructure.Persistence.Dwh.Configurations;

/// <summary>Maps <see cref="DimTime"/> to <c>dwh.DimTime</c> and seeds its 24 hours.</summary>
public sealed class DimTimeConfiguration : IEntityTypeConfiguration<DimTime>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<DimTime> builder)
    {
        builder.ToTable(nameof(DimTime));
        builder.HasKey(t => t.TimeKey);
        builder.Property(t => t.TimeKey).ValueGeneratedNever();
        builder.Property(t => t.Label).HasMaxLength(5).IsUnicode(false).IsRequired();
        builder.Property(t => t.DayPart).HasMaxLength(10).IsRequired();
        builder.HasData(Enumerable.Range(0, 24).Select(DimTime.Create));
    }
}
