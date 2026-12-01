namespace HumidityService.Application.Interfaces;

/// <summary>Reads the stored climate blobs back, for loading them into the data warehouse.</summary>
public interface IClimateBlobReader
{
    /// <summary>Lists the paths of every blob stored for a UTC day (prefix <c>yyyy/MM/dd/</c>).</summary>
    /// <param name="dayUtc">The UTC day.</param>
    /// <param name="cancellationToken">Token used to cancel the listing.</param>
    Task<IReadOnlyList<string>> ListDayAsync(DateOnly dayUtc, CancellationToken cancellationToken);

    /// <summary>Reads a blob's content as UTF-8 text.</summary>
    /// <param name="path">The blob's full path in the container.</param>
    /// <param name="cancellationToken">Token used to cancel the download.</param>
    Task<string> ReadAsync(string path, CancellationToken cancellationToken);
}
