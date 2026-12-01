using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using HumidityService.Infrastructure.Configuration;
using HumidityService.Infrastructure.Storage;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace HumidityService.Infrastructure.Tests.Storage;

public class BlobClimateReaderTests
{
    private readonly BlobContainerClient _containerClient = Substitute.For<BlobContainerClient>();
    private readonly BlobServiceClient _blobServiceClient = Substitute.For<BlobServiceClient>();

    public BlobClimateReaderTests()
    {
        _blobServiceClient.GetBlobContainerClient("climate-readings").Returns(_containerClient);
    }

    private BlobClimateReader CreateSut() =>
        new(_blobServiceClient, Options.Create(new ClimateStorageOptions { ContainerName = "climate-readings" }));

    [Fact]
    public async Task ListDayAsync_ListsTheDayPrefix()
    {
        var page = Page<BlobItem>.FromValues(
            [BlobsModelFactory.BlobItem(name: "2026/12/01/16/a/indoor_a_2026_12_01_16.json"), BlobsModelFactory.BlobItem(name: "2026/12/01/16/apiraw_2026_12_01_16.json")],
            continuationToken: null,
            Substitute.For<Response>());
        _containerClient.GetBlobsAsync(Arg.Any<BlobTraits>(), Arg.Any<BlobStates>(), "2026/12/01/", Arg.Any<CancellationToken>())
            .Returns(AsyncPageable<BlobItem>.FromPages([page]));

        var paths = await CreateSut().ListDayAsync(new DateOnly(2026, 12, 1), CancellationToken.None);

        Assert.Equal(["2026/12/01/16/a/indoor_a_2026_12_01_16.json", "2026/12/01/16/apiraw_2026_12_01_16.json"], paths);
    }

    [Fact]
    public async Task ReadAsync_ReturnsContentAsText()
    {
        var blobClient = Substitute.For<BlobClient>();
        _containerClient.GetBlobClient("x.json").Returns(blobClient);
        blobClient.DownloadContentAsync(Arg.Any<CancellationToken>()).Returns(Response.FromValue(
            BlobsModelFactory.BlobDownloadResult(content: BinaryData.FromString("{\"æ\":1}")),
            Substitute.For<Response>()));

        Assert.Equal("{\"æ\":1}", await CreateSut().ReadAsync("x.json", CancellationToken.None));
    }

    [Fact]
    public async Task ReadAsync_TransientFailure_IsRetried()
    {
        var blobClient = Substitute.For<BlobClient>();
        _containerClient.GetBlobClient("x.json").Returns(blobClient);
        var calls = 0;
        blobClient.DownloadContentAsync(Arg.Any<CancellationToken>()).Returns(_ =>
            ++calls == 1
                ? throw new RequestFailedException(503, "busy")
                : Task.FromResult(Response.FromValue(BlobsModelFactory.BlobDownloadResult(content: BinaryData.FromString("{}")), Substitute.For<Response>())));

        Assert.Equal("{}", await CreateSut().ReadAsync("x.json", CancellationToken.None));
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task ReadAsync_NotFound_ThrowsWithoutRetry()
    {
        var blobClient = Substitute.For<BlobClient>();
        _containerClient.GetBlobClient("x.json").Returns(blobClient);
        blobClient.DownloadContentAsync(Arg.Any<CancellationToken>()).Returns<Task<Response<BlobDownloadResult>>>(_ => throw new RequestFailedException(404, "missing"));

        await Assert.ThrowsAsync<RequestFailedException>(() => CreateSut().ReadAsync("x.json", CancellationToken.None));
        await blobClient.Received(1).DownloadContentAsync(Arg.Any<CancellationToken>());
    }
}
