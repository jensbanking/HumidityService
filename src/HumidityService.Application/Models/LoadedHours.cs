namespace HumidityService.Application.Models;

/// <summary>The UTC hours a location already has indoor and outdoor readings for in the warehouse.</summary>
/// <param name="Indoor">Hours with at least one indoor reading.</param>
/// <param name="Outdoor">Hours with an outdoor reading.</param>
public sealed record LoadedHours(IReadOnlySet<DateTimeOffset> Indoor, IReadOnlySet<DateTimeOffset> Outdoor);
