using HumidityService.Infrastructure.Persistence.Dwh.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumidityService.Infrastructure.Persistence.Dwh.Configurations;

/// <summary>Column rules shared by the fact tables.</summary>
internal static class FactConfiguration
{
    /// <summary>SQL type for temperatures and humidity: one decimal, as the sources report them.</summary>
    public const string MeasureColumnType = "decimal(4,1)";

    /// <summary>Maximum length of <c>SourceBlobPath</c>.</summary>
    public const int SourceBlobPathMaxLength = 400;

    /// <summary>
    /// Configures the date and time foreign keys, the room foreign key and the load columns. Deleting a
    /// dimension row that facts still point to is refused.
    /// </summary>
    public static void ConfigureCommon<TFact>(
        EntityTypeBuilder<TFact> builder,
        System.Linq.Expressions.Expression<Func<TFact, DimDate?>> date,
        System.Linq.Expressions.Expression<Func<TFact, DimTime?>> time,
        System.Linq.Expressions.Expression<Func<TFact, DimLocationRoom?>> locationRoom)
        where TFact : class
    {
        builder.HasOne(date).WithMany().HasForeignKey("DateKey").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(time).WithMany().HasForeignKey("TimeKey").OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(locationRoom).WithMany().HasForeignKey("LocationRoomKey").OnDelete(DeleteBehavior.Restrict);

        builder.Property<string>("SourceBlobPath").HasMaxLength(SourceBlobPathMaxLength).IsUnicode(false).IsRequired();
        builder.Property<DateTime>("LoadedAtUtc").HasColumnType("datetime2(0)");
    }
}
