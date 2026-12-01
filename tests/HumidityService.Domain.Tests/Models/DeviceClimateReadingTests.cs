using HumidityService.Domain.Models;
using Xunit;

namespace HumidityService.Domain.Tests.Models;

public class DeviceClimateReadingTests
{
    [Theory]
    [InlineData(21.5, null, null, true)]
    [InlineData(null, 55.0, null, true)]
    [InlineData(null, null, 20.0, true)]
    [InlineData(null, null, null, false)]
    public void HasMeasurements_TrueWhenAnyMeasurementIsSet(double? temperature, double? humidity, double? target, bool expected)
    {
        var reading = new DeviceClimateReading("d1", "Stue", null, temperature, humidity, target);

        Assert.Equal(expected, reading.HasMeasurements);
    }
}
