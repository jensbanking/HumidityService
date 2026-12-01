namespace HumidityService.Infrastructure.Persistence.Dwh.Entities;

/// <summary>
/// Location and room dimension. Each configured location has one location-level row
/// (<see cref="IsLocationLevel"/> = <c>true</c>, no device or room), which outdoor readings point to, plus one
/// row per Danfoss device (room), which indoor readings point to. Rooms are identified by their Danfoss
/// device id; a renamed room keeps its row and only <see cref="RoomName"/> is overwritten (SCD type 1).
/// </summary>
public class DimLocationRoom
{
    /// <summary>Surrogate key.</summary>
    public int LocationRoomKey { get; set; }

    /// <summary>The location's configured slug, e.g. <c>aarhus-house1</c>.</summary>
    public string LocationSlug { get; set; } = string.Empty;

    /// <summary>The Danfoss device id of the room; <c>null</c> on the location-level row.</summary>
    public string? DanfossDeviceId { get; set; }

    /// <summary>The room name (the Danfoss device name); <c>null</c> on the location-level row.</summary>
    public string? RoomName { get; set; }

    /// <summary>Whether this is the location-level row rather than a room.</summary>
    public bool IsLocationLevel { get; set; }

    /// <summary>Builds the location-level row for a location.</summary>
    /// <param name="locationSlug">The location's slug.</param>
    public static DimLocationRoom ForLocation(string locationSlug) =>
        new() { LocationSlug = locationSlug, IsLocationLevel = true };

    /// <summary>Builds the row for a room (Danfoss device) in a location.</summary>
    /// <param name="locationSlug">The location's slug.</param>
    /// <param name="danfossDeviceId">The room's Danfoss device id.</param>
    /// <param name="roomName">The room's name.</param>
    public static DimLocationRoom ForRoom(string locationSlug, string danfossDeviceId, string roomName) =>
        new() { LocationSlug = locationSlug, DanfossDeviceId = danfossDeviceId, RoomName = roomName };
}
