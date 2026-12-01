namespace HumidityService.Domain.Models;

/// <summary>
/// Which measured values are physically plausible. A value outside these ranges (e.g. a sensor's error
/// sentinel such as 3276.7 °C, or NaN) is a fault, not a reading, and must not be stored.
/// </summary>
public static class ClimateMeasurement
{
    /// <summary>The lowest plausible temperature in degrees Celsius.</summary>
    public const double MinTemperatureCelsius = -60;

    /// <summary>The highest plausible temperature in degrees Celsius.</summary>
    public const double MaxTemperatureCelsius = 100;

    /// <summary>Whether a temperature (current or target) is plausible.</summary>
    /// <param name="celsius">The temperature in degrees Celsius.</param>
    public static bool IsPlausibleTemperature(double celsius) => celsius is >= MinTemperatureCelsius and <= MaxTemperatureCelsius;

    /// <summary>Whether a relative humidity is plausible: 0 to 100 %.</summary>
    /// <param name="percent">The relative humidity in percent.</param>
    public static bool IsPlausibleHumidity(double percent) => percent is >= 0 and <= 100;
}
