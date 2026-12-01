using System.Text.Json;
using HumidityService.Application.Services;
using HumidityService.Domain.Models;
using Xunit;

namespace HumidityService.Application.Tests.Services;

public class DanfossDeviceReadingsParserTests
{
    [Fact]
    public void GetDeviceReadings_ReturnsScaledMeasurementsPerDeviceAndSkipsGateway()
    {
        const string json = """
            {"result":[
              {"id":"gw","name":"Gateway","device_type":"Danfoss Ally™ Gateway","status":[]},
              {"id":"trv","name":" Stue ","device_type":"Danfoss Ally™ Radiator Thermostat","status":[
                {"code":"temp_current","value":215},{"code":"temp_set","value":210},{"code":"mode","value":"hot"},{"code":"battery_percentage","value":80}]},
              {"id":"sensor","name":"Kælder","device_type":"Danfoss Ally™ Room Sensor","status":[
                {"code":"temp_current","value":161},{"code":"humidity_value","value":815}]}
            ],"t":1}
            """;

        var readings = DanfossDeviceListParser.GetDeviceReadings(json);

        Assert.Equal(
            [
                new DeviceClimateReading("trv", "Stue", "Danfoss Ally™ Radiator Thermostat", 21.5, null, 21.0),
                new DeviceClimateReading("sensor", "Kælder", "Danfoss Ally™ Room Sensor", 16.1, 81.5, null),
            ],
            readings);
    }

    [Fact]
    public void GetDeviceReadings_SkipsDevicesWithoutIdOrNameAndIgnoresMalformedStatus()
    {
        const string json = """
            {"result":[
              {"name":"No id","status":[{"code":"temp_current","value":200}]},
              {"id":"no-name","status":[{"code":"temp_current","value":200}]},
              {"id":1,"name":"Numeric id","status":[{"code":"temp_current","value":200}]},
              "not an object",
              {"id":"d1","name":"Bad","status":[{"code":"temp_current","value":"warm"},{"value":100},"x",{"code":"humidity_value","value":500}]},
              {"id":"d2","name":"No status"},
              {"id":"d3","name":"Status not array","status":{"code":"temp_current","value":200}}
            ]}
            """;

        var reading = Assert.Single(DanfossDeviceListParser.GetDeviceReadings(json));

        Assert.Equal(new DeviceClimateReading("d1", "Bad", null, null, 50.0, null), reading);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"result\":{}}")]
    [InlineData("not json")]
    public void GetDeviceReadings_NoResultArray_Throws(string json)
    {
        Assert.ThrowsAny<JsonException>(() => DanfossDeviceListParser.GetDeviceReadings(json));
    }
}
