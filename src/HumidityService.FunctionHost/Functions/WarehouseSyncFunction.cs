using System.Net;
using System.Web;
using HumidityService.Application.Interfaces;
using HumidityService.Application.Models;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;

namespace HumidityService.FunctionHost.Functions;

/// <summary>
/// Loads the stored climate blobs into the data warehouse - never calling the Danfoss or Open-Meteo APIs.
/// Runs once a day on a schedule of its own rather than after every hourly ingestion, so the serverless
/// database can auto-pause in between, and on demand for backfills.
/// </summary>
public sealed class WarehouseSyncFunction
{
    private readonly IClimateWarehouseSyncService _syncService;
    private readonly ILogger<WarehouseSyncFunction> _logger;

    /// <summary>Initializes a new instance of <see cref="WarehouseSyncFunction"/>.</summary>
    public WarehouseSyncFunction(IClimateWarehouseSyncService syncService, ILogger<WarehouseSyncFunction> logger)
    {
        _syncService = syncService;
        _logger = logger;
    }

    /// <summary>Loads the last days' hours that aren't in the warehouse yet, every day at 03:00 UTC.</summary>
    [Function("WarehouseSync")]
    public async Task RunScheduledAsync([TimerTrigger("0 0 3 * * *")] TimerInfo timerInfo, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Data warehouse sync timer fired at {TimestampUtc:o}.", DateTimeOffset.UtcNow);

        await _syncService.SyncRecentAsync(cancellationToken);
    }

    /// <summary>
    /// Loads a date range on demand: <c>POST /api/dwh-sync?from=yyyy-MM-dd&amp;to=yyyy-MM-dd&amp;location=slug&amp;reprocess=true</c>
    /// (function key required). Returns 200 with the counts, 400 for bad arguments and 503 while the sync is
    /// disabled; a failed load fails the invocation (500).
    /// </summary>
    [Function("WarehouseSyncManual")]
    public async Task<HttpResponseData> RunManualAsync(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "dwh-sync")] HttpRequestData request,
        CancellationToken cancellationToken)
    {
        var query = HttpUtility.ParseQueryString(request.Url.Query);

        WarehouseSyncResult? result;
        try
        {
            var syncRequest = WarehouseSyncRequest.Parse(query["from"], query["to"], query["location"], query["reprocess"]);
            result = await _syncService.SyncAsync(syncRequest, cancellationToken);
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning("Rejected data warehouse sync request {Query}: {Reason}", request.Url.Query, ex.Message);
            return await TextAsync(request, HttpStatusCode.BadRequest, ex.Message, cancellationToken);
        }

        if (result is null)
        {
            return await TextAsync(request, HttpStatusCode.ServiceUnavailable, "The data warehouse sync is disabled (DwhSync__Enabled).", cancellationToken);
        }

        var response = request.CreateResponse(HttpStatusCode.OK);
        await response.WriteAsJsonAsync(result, cancellationToken);
        return response;
    }

    private static async Task<HttpResponseData> TextAsync(HttpRequestData request, HttpStatusCode status, string message, CancellationToken cancellationToken)
    {
        var response = request.CreateResponse(status);
        await response.WriteStringAsync(message, cancellationToken);
        return response;
    }
}
