using HumidityService.Application.Models;
using HumidityService.Application.Services;
using Xunit;

namespace HumidityService.Application.Tests.Services;

public class ClimateBlobPathParseTests
{
    private static readonly DateTimeOffset Hour = new(2026, 12, 1, 16, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(LocationBlobType.Indoor)]
    [InlineData(LocationBlobType.Outdoor)]
    [InlineData(LocationBlobType.SubDevices)]
    public void TryParse_PathFromBuild_RoundTrips(LocationBlobType blobType)
    {
        var path = ClimateBlobPathBuilder.Build("aarhus-house1", blobType, Hour);

        Assert.True(ClimateBlobPathBuilder.TryParse(path, out var blob));
        Assert.Equal(new LocationHourBlob(path, "aarhus-house1", blobType, Hour), blob);
        Assert.Equal(TimeSpan.Zero, blob.HourUtc.Offset);
    }

    [Theory]
    [InlineData("2026/12/01/16/apiraw_2026_12_01_16.json")]
    [InlineData("2026/12/01/16/aarhus/indoor_odense_2026_12_01_16.json")]
    [InlineData("2026/12/01/16/aarhus/indoor_aarhus_2026_12_01_17.json")]
    [InlineData("2026/12/01/16/aarhus/kitchen_aarhus_2026_12_01_16.json")]
    [InlineData("2026/12/01/16/aarhus/indoor_aarhus_2026_12_01_16.txt")]
    [InlineData("2026/13/01/16/aarhus/indoor_aarhus_2026_13_01_16.json")]
    [InlineData("2026/12/01/24/aarhus/indoor_aarhus_2026_12_01_24.json")]
    [InlineData("2026/12/01/16/Aarhus/indoor_Aarhus_2026_12_01_16.json")]
    [InlineData("dead-letter/2026/12/01/16/aarhus/indoor_aarhus_2026_12_01_16.json")]
    public void TryParse_OtherPath_ReturnsFalse(string path)
    {
        Assert.False(ClimateBlobPathBuilder.TryParse(path, out var blob));
        Assert.Null(blob);
    }

    [Fact]
    public void BuildDayPrefix_ReturnsDateFolder()
    {
        Assert.Equal("2026/01/05/", ClimateBlobPathBuilder.BuildDayPrefix(new DateOnly(2026, 1, 5)));
    }
}
