namespace HumidityService.Domain.Models;

/// <summary>
/// The measurements one Danfoss device reported for an hour. A radiator thermostat reports temperature and
/// target temperature, a room sensor temperature and humidity; a measurement the device doesn't report is
/// <c>null</c>.
/// </summary>
/// <param name="DeviceId">The Danfoss device id.</param>
/// <param name="Name">The device (room) name set in the Danfoss app, trimmed.</param>
/// <param name="DeviceType">The Danfoss device type, e.g. <c>Danfoss Ally™ Room Sensor</c>; <c>null</c> when not reported.</param>
/// <param name="TemperatureCelsius">Current temperature in degrees Celsius.</param>
/// <param name="HumidityPercent">Relative humidity in percent.</param>
/// <param name="TargetTemperatureCelsius">Target temperature in degrees Celsius.</param>
public sealed record DeviceClimateReading(
    string DeviceId,
    string Name,
    string? DeviceType,
    double? TemperatureCelsius,
    double? HumidityPercent,
    double? TargetTemperatureCelsius)
{
    /// <summary>Whether the device reported at least one measurement; devices without any (e.g. a gateway) aren't stored.</summary>
    public bool HasMeasurements => TemperatureCelsius is not null || HumidityPercent is not null || TargetTemperatureCelsius is not null;

    /// <summary>
    /// Returns the reading with every implausible measurement (see <see cref="ClimateMeasurement"/>) set to <c>null</c>.
    /// </summary>
    public DeviceClimateReading WithoutImplausibleValues() => this with
    {
        TemperatureCelsius = TemperatureCelsius is { } t && ClimateMeasurement.IsPlausibleTemperature(t) ? t : null,
        HumidityPercent = HumidityPercent is { } h && ClimateMeasurement.IsPlausibleHumidity(h) ? h : null,
        TargetTemperatureCelsius = TargetTemperatureCelsius is { } s && ClimateMeasurement.IsPlausibleTemperature(s) ? s : null,
    };
}
