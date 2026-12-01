using HumidityService.Application.Services;
using HumidityService.Domain.Models;
using Xunit;

namespace HumidityService.Application.Tests.Services;

public class DanfossDeviceListParserRobustnessTests
{
    private const string Json = """
        {"result":[
          null,
          "x",
          {"id":"gw","device_type":"Danfoss Ally™ Gateway"},
          {"id":"s1","name":"Kælder","status":[null,"x",{"code":"temp_current","value":161},{"code":"humidity_value","value":815}]}
        ]}
        """;

    [Fact]
    public void GetRoomReadings_SkipsEntriesThatAreNotObjects()
    {
        Assert.Equal([new RoomClimateReading("Kælder", 16.1, 81.5)], DanfossDeviceListParser.GetRoomReadings(Json));
    }

    [Fact]
    public void GetDeviceIds_SkipsEntriesThatAreNotObjects()
    {
        Assert.Equal(["gw", "s1"], DanfossDeviceListParser.GetDeviceIds(Json).Order());
    }

    [Fact]
    public void GetGatewayIds_SkipsEntriesThatAreNotObjects()
    {
        Assert.Equal(["gw"], DanfossDeviceListParser.GetGatewayIds(Json));
    }

    [Fact]
    public void FilterDevices_DropsEntriesThatAreNotObjects()
    {
        var filtered = DanfossDeviceListParser.FilterDevices(Json, new HashSet<string> { "s1" });

        Assert.Equal(["s1"], DanfossDeviceListParser.GetDeviceIds(filtered));
    }
}
