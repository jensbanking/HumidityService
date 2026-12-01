using HumidityService.Infrastructure.Persistence.Dwh.Entities;
using Xunit;

namespace HumidityService.Infrastructure.Tests.Persistence.Dwh;

public class DimDateTests
{
    [Fact]
    public void Create_Weekday_FillsEveryColumn()
    {
        var row = DimDate.Create(new DateOnly(2026, 12, 1));

        Assert.Equal(20261201, row.DateKey);
        Assert.Equal(new DateOnly(2026, 12, 1), row.Date);
        Assert.Equal(2026, row.Year);
        Assert.Equal(4, row.Quarter);
        Assert.Equal(12, row.Month);
        Assert.Equal("december", row.MonthName);
        Assert.Equal(1, row.Day);
        Assert.Equal(2, row.DayOfWeek);
        Assert.Equal("tirsdag", row.DayName);
        Assert.Equal(49, row.IsoWeek);
        Assert.False(row.IsWeekend);
    }

    [Fact]
    public void Create_Sunday_IsLastIsoDayAndWeekend()
    {
        var row = DimDate.Create(new DateOnly(2026, 11, 29));

        Assert.Equal(7, row.DayOfWeek);
        Assert.Equal("søndag", row.DayName);
        Assert.True(row.IsWeekend);
    }

    [Fact]
    public void Create_Saturday_IsWeekend()
    {
        var row = DimDate.Create(new DateOnly(2026, 11, 28));

        Assert.Equal(6, row.DayOfWeek);
        Assert.Equal("lørdag", row.DayName);
        Assert.True(row.IsWeekend);
    }

    [Fact]
    public void Create_NewYearsDayInPreviousIsoYear_UsesIsoWeek()
    {
        // 1 January 2027 is a Friday, so it belongs to week 53 of 2026.
        var row = DimDate.Create(new DateOnly(2027, 1, 1));

        Assert.Equal(53, row.IsoWeek);
        Assert.Equal(1, row.Quarter);
        Assert.Equal("januar", row.MonthName);
    }

    [Theory]
    [InlineData(3, 1)]
    [InlineData(4, 2)]
    [InlineData(6, 2)]
    [InlineData(7, 3)]
    [InlineData(10, 4)]
    public void Create_Month_MapsToQuarter(int month, int expectedQuarter)
    {
        Assert.Equal(expectedQuarter, DimDate.Create(new DateOnly(2026, month, 15)).Quarter);
    }

    [Fact]
    public void KeyFor_ReturnsYearMonthDay()
    {
        Assert.Equal(20270105, DimDate.KeyFor(new DateOnly(2027, 1, 5)));
    }
}
