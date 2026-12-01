using HumidityService.Domain.Models;
using Xunit;

namespace HumidityService.Domain.Tests.Models;

public class ClimateMeasurementTests
{
    [Theory]
    [InlineData(-60, true)]
    [InlineData(21.5, true)]
    [InlineData(100, true)]
    [InlineData(-60.1, false)]
    [InlineData(3276.7, false)]
    [InlineData(double.NaN, false)]
    public void IsPlausibleTemperature(double celsius, bool expected)
    {
        Assert.Equal(expected, ClimateMeasurement.IsPlausibleTemperature(celsius));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(100, true)]
    [InlineData(-0.1, false)]
    [InlineData(100.1, false)]
    [InlineData(double.PositiveInfinity, false)]
    public void IsPlausibleHumidity(double percent, bool expected)
    {
        Assert.Equal(expected, ClimateMeasurement.IsPlausibleHumidity(percent));
    }

    [Fact]
    public void DeviceReading_WithoutImplausibleValues_NullsOnlyTheBadOnes()
    {
        var reading = new DeviceClimateReading("d1", "Stue", "type", 3276.7, 55, double.NaN);

        Assert.Equal(new DeviceClimateReading("d1", "Stue", "type", null, 55, null), reading.WithoutImplausibleValues());
    }

    [Fact]
    public void DeviceReading_WithoutImplausibleValues_KeepsPlausibleReadingEqual()
    {
        var reading = new DeviceClimateReading("d1", "Stue", "type", 21.5, null, 21);

        Assert.Equal(reading, reading.WithoutImplausibleValues());
    }

    [Theory]
    [InlineData(8.3, 92, true)]
    [InlineData(150, 92, false)]
    [InlineData(8.3, 101, false)]
    public void OutdoorReading_IsPlausible(double temperature, double humidity, bool expected)
    {
        Assert.Equal(expected, new OutdoorClimateReading(temperature, humidity).IsPlausible);
    }
}
