using HumidityService.Application.Models;
using Xunit;

namespace HumidityService.Application.Tests.Models;

public class WarehouseSyncRequestTests
{
    [Fact]
    public void Parse_AllArguments_BuildsRequest()
    {
        var request = WarehouseSyncRequest.Parse("2026-11-01", "2026-11-30", " aarhus-house1 ", "true");

        Assert.Equal(new WarehouseSyncRequest(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30), "aarhus-house1", true), request);
    }

    [Fact]
    public void Parse_OnlyFrom_LoadsThatDayForAllLocations()
    {
        var request = WarehouseSyncRequest.Parse("2026-11-01", null, "", null);

        Assert.Equal(new WarehouseSyncRequest(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 1)), request);
    }

    [Theory]
    [InlineData(null, null, null, "'from'")]
    [InlineData("2026-13-01", null, null, "'from'")]
    [InlineData("01-11-2026", null, null, "'from'")]
    [InlineData("2026-11-01", "tomorrow", null, "'to'")]
    [InlineData("2026-11-01", null, "yes", "'reprocess'")]
    public void Parse_BadArgument_ThrowsNamingIt(string? from, string? to, string? reprocess, string expected)
    {
        var exception = Assert.Throws<ArgumentException>(() => WarehouseSyncRequest.Parse(from, to, null, reprocess));

        Assert.Contains(expected, exception.Message);
    }
}
