using System.Globalization;
using HumidityService.Application.Models;
using Microsoft.Extensions.Configuration;

namespace HumidityService.Infrastructure.Configuration;

/// <summary>
/// Builds <see cref="WarehouseSyncSettings"/> from the "DwhSync" app settings: <c>DwhSync__Enabled</c>
/// (default <c>false</c>) and <c>DwhSync__CatchUpDays</c> (default <see cref="WarehouseSyncSettings.DefaultCatchUpDays"/>).
/// </summary>
public static class ConfigurationWarehouseSyncSettings
{
    /// <summary>The configuration section name the settings are read from.</summary>
    public const string SectionName = "DwhSync";

    /// <summary>Parses and validates the data warehouse sync settings.</summary>
    /// <param name="configuration">The application configuration.</param>
    /// <exception cref="InvalidOperationException">A configured value is malformed or out of range.</exception>
    public static WarehouseSyncSettings Create(IConfiguration configuration)
    {
        var section = configuration.GetSection(SectionName);

        var enabled = false;
        var rawEnabled = section["Enabled"];
        if (!string.IsNullOrWhiteSpace(rawEnabled) && !bool.TryParse(rawEnabled, out enabled))
        {
            throw new InvalidOperationException($"Configuration value '{SectionName}:Enabled' must be 'true' or 'false', but was '{rawEnabled}'.");
        }

        var catchUpDays = WarehouseSyncSettings.DefaultCatchUpDays;
        var rawCatchUpDays = section["CatchUpDays"];
        if (!string.IsNullOrWhiteSpace(rawCatchUpDays) &&
            (!int.TryParse(rawCatchUpDays, NumberStyles.None, CultureInfo.InvariantCulture, out catchUpDays) ||
             catchUpDays >= WarehouseSyncRequest.MaxDays))
        {
            throw new InvalidOperationException(
                $"Configuration value '{SectionName}:CatchUpDays' must be a whole number from 0 to {WarehouseSyncRequest.MaxDays - 1}, but was '{rawCatchUpDays}'.");
        }

        return new WarehouseSyncSettings(enabled, catchUpDays);
    }
}
