using HumidityService.Domain.Models;
using HumidityService.Infrastructure.Persistence.Dwh.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HumidityService.Infrastructure.Persistence.Dwh.Configurations;

/// <summary>
/// Maps <see cref="DimLocationRoom"/> to <c>dwh.DimLocationRoom</c>. Unique indexes keep one row per room
/// (location + Danfoss device id) and one location-level row per location; a check constraint keeps
/// location-level rows free of device and room, and room rows complete.
/// </summary>
public sealed class DimLocationRoomConfiguration : IEntityTypeConfiguration<DimLocationRoom>
{
    /// <summary>Name of the check constraint tying <see cref="DimLocationRoom.IsLocationLevel"/> to the device and room columns.</summary>
    public const string LevelCheckConstraintName = "CK_DimLocationRoom_Level";

    /// <summary>
    /// Binary collation for <see cref="DimLocationRoom.DanfossDeviceId"/>: Danfoss device ids are mixed-case, and
    /// the database's default case-insensitive collation would treat ids differing only in case as one room.
    /// </summary>
    public const string DeviceIdCollation = "Latin1_General_100_BIN2";

    /// <summary>
    /// Danish collation for <see cref="DimLocationRoom.RoomName"/>, so room names sort in Danish order
    /// (... x, y, z, æ, ø, å). Note that it treats "aa" as "å".
    /// </summary>
    public const string RoomNameCollation = "Danish_Norwegian_CI_AS";

    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<DimLocationRoom> builder)
    {
        builder.ToTable(nameof(DimLocationRoom), table => table.HasCheckConstraint(
            LevelCheckConstraintName,
            "([IsLocationLevel] = 1 AND [DanfossDeviceId] IS NULL AND [RoomName] IS NULL)"
            + " OR ([IsLocationLevel] = 0 AND [DanfossDeviceId] IS NOT NULL AND [RoomName] IS NOT NULL)"));

        builder.HasKey(l => l.LocationRoomKey);
        builder.Property(l => l.LocationRoomKey).UseIdentityColumn();

        // Slugs are a-z, 0-9 and hyphens (Location.Validate); room names come from the Danfoss app.
        builder.Property(l => l.LocationSlug).HasMaxLength(Location.MaxSlugLength).IsUnicode(false).IsRequired();
        builder.Property(l => l.DanfossDeviceId).HasMaxLength(100).IsUnicode(false).UseCollation(DeviceIdCollation);
        builder.Property(l => l.RoomName).HasMaxLength(200).UseCollation(RoomNameCollation);
        builder.Property(l => l.DeviceType).HasMaxLength(100);

        builder.HasIndex(l => new { l.LocationSlug, l.DanfossDeviceId })
            .IsUnique()
            .HasFilter("[DanfossDeviceId] IS NOT NULL")
            .HasDatabaseName("UX_DimLocationRoom_Room");

        builder.HasIndex(l => l.LocationSlug)
            .IsUnique()
            .HasFilter("[IsLocationLevel] = 1")
            .HasDatabaseName("UX_DimLocationRoom_Location");
    }
}
