using HumidityService.Infrastructure.Persistence.Dwh.Entities;
using Xunit;

namespace HumidityService.Infrastructure.Tests.Persistence.Dwh;

public class DimTimeTests
{
    [Theory]
    [InlineData(0, "00:00", "nat")]
    [InlineData(5, "05:00", "nat")]
    [InlineData(6, "06:00", "morgen")]
    [InlineData(11, "11:00", "morgen")]
    [InlineData(12, "12:00", "dag")]
    [InlineData(17, "17:00", "dag")]
    [InlineData(18, "18:00", "aften")]
    [InlineData(23, "23:00", "aften")]
    public void Create_Hour_SetsKeyLabelAndDayPart(int hour, string expectedLabel, string expectedDayPart)
    {
        var row = DimTime.Create(hour);

        Assert.Equal(hour, row.TimeKey);
        Assert.Equal(hour, row.Hour);
        Assert.Equal(expectedLabel, row.Label);
        Assert.Equal(expectedDayPart, row.DayPart);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(24)]
    public void Create_HourOutsideDay_Throws(int hour)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => DimTime.Create(hour));
    }
}
