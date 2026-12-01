namespace HumidityService.Application.Models;

/// <summary>The outcome of a data warehouse sync.</summary>
/// <param name="Loaded">Blobs loaded into the warehouse.</param>
/// <param name="Skipped">Blobs skipped because their hour was already loaded.</param>
/// <param name="Failed">Blobs that couldn't be read, parsed or written; each is logged.</param>
public sealed record WarehouseSyncResult(int Loaded, int Skipped, int Failed);
