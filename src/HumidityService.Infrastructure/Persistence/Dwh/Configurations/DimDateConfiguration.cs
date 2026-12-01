using HumidityService.Infrastructure.Persistence.Dwh.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumidityService.Infrastructure.Persistence.Dwh.Configurations;

/// <summary>Maps <see cref="DimDate"/> to <c>dwh.DimDate</c>.</summary>
public sealed class DimDateConfiguration : IEntityTypeConfiguration<DimDate>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<DimDate> builder)
    {
        builder.ToTable(nameof(DimDate));
        builder.HasKey(d => d.DateKey);
        builder.Property(d => d.DateKey).ValueGeneratedNever();
        builder.Property(d => d.MonthName).HasMaxLength(20).IsRequired();
        builder.Property(d => d.DayName).HasMaxLength(20).IsRequired();
        builder.HasIndex(d => d.Date).IsUnique();
    }
}
