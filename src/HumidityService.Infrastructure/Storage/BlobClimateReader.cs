using Azure.Storage.Blobs;
using HumidityService.Application.Interfaces;
using HumidityService.Application.Services;
using HumidityService.Infrastructure.Configuration;
using HumidityService.Infrastructure.Resilience;
using Microsoft.Extensions.Options;
using Polly;

namespace HumidityService.Infrastructure.Storage;

/// <summary>
/// Reads the stored climate blobs from Azure Blob Storage (or Azurite) for the data warehouse sync.
/// Listing and downloads are retried on transient storage failures (see <see cref="AzureRetryPipeline"/>).
/// </summary>
public sealed class BlobClimateReader : IClimateBlobReader
{
    private readonly BlobContainerClient _containerClient;
    private readonly ResiliencePipeline _retryPipeline;

    /// <summary>Initializes a new instance of <see cref="BlobClimateReader"/>.</summary>
    public BlobClimateReader(BlobServiceClient blobServiceClient, IOptions<ClimateStorageOptions> options)
    {
        _containerClient = blobServiceClient.GetBlobContainerClient(options.Value.ContainerName);
        _retryPipeline = AzureRetryPipeline.Create();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> ListDayAsync(DateOnly dayUtc, CancellationToken cancellationToken)
    {
        var prefix = ClimateBlobPathBuilder.BuildDayPrefix(dayUtc);

        return await _retryPipeline.ExecuteAsync(
            async ct =>
            {
                var paths = new List<string>();
                await foreach (var item in _containerClient.GetBlobsAsync(prefix: prefix, cancellationToken: ct))
                {
                    paths.Add(item.Name);
                }

                return (IReadOnlyList<string>)paths;
            },
            cancellationToken);
    }

    /// <inheritdoc />
    public async Task<string> ReadAsync(string path, CancellationToken cancellationToken)
    {
        var blobClient = _containerClient.GetBlobClient(path);

        return await _retryPipeline.ExecuteAsync(
            async ct => (await blobClient.DownloadContentAsync(ct)).Value.Content.ToString(),
            cancellationToken);
    }
}
