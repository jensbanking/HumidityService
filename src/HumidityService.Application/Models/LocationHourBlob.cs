namespace HumidityService.Application.Models;

/// <summary>A location's blob for one hour, identified from its path (see <see cref="Services.ClimateBlobPathBuilder.TryParse"/>).</summary>
/// <param name="Path">The blob's full path in the container.</param>
/// <param name="LocationSlug">The location's slug.</param>
/// <param name="BlobType">Which of the location's blobs.</param>
/// <param name="HourUtc">The UTC hour the blob holds data for.</param>
public sealed record LocationHourBlob(string Path, string LocationSlug, LocationBlobType BlobType, DateTimeOffset HourUtc);
