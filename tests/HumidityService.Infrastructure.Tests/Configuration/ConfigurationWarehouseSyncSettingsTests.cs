using HumidityService.Application.Models;
using HumidityService.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace HumidityService.Infrastructure.Tests.Configuration;

public class ConfigurationWarehouseSyncSettingsTests
{
    private static IConfiguration Config(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    [Fact]
    public void Create_NothingConfigured_IsDisabledWithDefaultCatchUp()
    {
        Assert.Equal(
            new WarehouseSyncSettings(false, WarehouseSyncSettings.DefaultCatchUpDays),
            ConfigurationWarehouseSyncSettings.Create(Config([])));
    }

    [Fact]
    public void Create_ReadsEnabledAndCatchUpDays()
    {
        var settings = ConfigurationWarehouseSyncSettings.Create(Config(new() { ["DwhSync:Enabled"] = "True", ["DwhSync:CatchUpDays"] = "3" }));

        Assert.Equal(new WarehouseSyncSettings(true, 3), settings);
    }

    [Theory]
    [InlineData("DwhSync:Enabled", "yes")]
    [InlineData("DwhSync:CatchUpDays", "-1")]
    [InlineData("DwhSync:CatchUpDays", "1.5")]
    [InlineData("DwhSync:CatchUpDays", "366")]
    public void Create_MalformedValue_Throws(string key, string value)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => ConfigurationWarehouseSyncSettings.Create(Config(new() { [key] = value })));

        Assert.Contains(key, exception.Message);
    }
}
