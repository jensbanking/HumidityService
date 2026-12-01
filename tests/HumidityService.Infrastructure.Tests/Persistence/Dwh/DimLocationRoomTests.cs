using HumidityService.Infrastructure.Persistence.Dwh.Entities;
using Xunit;

namespace HumidityService.Infrastructure.Tests.Persistence.Dwh;

public class DimLocationRoomTests
{
    [Fact]
    public void ForLocation_HasNoDeviceOrRoom()
    {
        var row = DimLocationRoom.ForLocation("aarhus-house1");

        Assert.Equal("aarhus-house1", row.LocationSlug);
        Assert.True(row.IsLocationLevel);
        Assert.Null(row.DanfossDeviceId);
        Assert.Null(row.RoomName);
    }

    [Fact]
    public void ForRoom_SetsDeviceAndRoom()
    {
        var row = DimLocationRoom.ForRoom("aarhus-house1", "device-1", "Kælder");

        Assert.Equal("aarhus-house1", row.LocationSlug);
        Assert.False(row.IsLocationLevel);
        Assert.Equal("device-1", row.DanfossDeviceId);
        Assert.Equal("Kælder", row.RoomName);
    }
}
