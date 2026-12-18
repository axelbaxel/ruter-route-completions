using System.IO.Compression;
using Microsoft.Extensions.Options;

namespace server.Services.Gtfs;

public class EnturGtfsDownloader(
    HttpClient httpClient,
    IOptions<GtfsOptions> options,
    ILogger<EnturGtfsDownloader> logger)
{
    public async Task<GtfsFeedData> DownloadAndParseRuterAsync(CancellationToken cancellationToken = default)
    {
        var settings = options.Value;
        logger.LogInformation("Downloading Entur GTFS feed from {Url}", settings.GtfsUrl);

        using var request = new HttpRequestMessage(HttpMethod.Get, settings.GtfsUrl);
        request.Headers.Add("ET-Client-Name", settings.ClientName);

        using var response = await httpClient.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);
        response.EnsureSuccessStatusCode();

        var tempZipPath = Path.Combine(Path.GetTempPath(), $"entur-gtfs-{Guid.NewGuid():N}.zip");
        try
        {
            await using (var networkStream = await response.Content.ReadAsStreamAsync(cancellationToken))
            await using (var fileStream = File.Create(tempZipPath))
            {
                await networkStream.CopyToAsync(fileStream, cancellationToken);
            }

            logger.LogInformation("Extracting and parsing Ruter (RUT) GTFS data...");
            using var archive = ZipFile.OpenRead(tempZipPath);
            return GtfsCsvParser.ParseRuterFeed(archive);
        }
        finally
        {
            if (File.Exists(tempZipPath))
            {
                File.Delete(tempZipPath);
            }
        }
    }
}
