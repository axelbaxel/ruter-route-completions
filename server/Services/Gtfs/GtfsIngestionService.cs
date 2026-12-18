namespace server.Services.Gtfs;

public class GtfsIngestionService(
    EnturGtfsDownloader downloader,
    ILogger<GtfsIngestionService> logger)
{
    public async Task<GtfsFeedData> IngestAsync(CancellationToken cancellationToken = default)
    {
        var feed = await downloader.DownloadAndParseRuterAsync(cancellationToken);

        logger.LogInformation(
            "Parsed Ruter GTFS feed: {Agencies} agencies, {Routes} routes, {Trips} trips, {Stops} stops, {StopTimes} stop_times, {Shapes} shapes.",
            feed.Agencies.Count,
            feed.Routes.Count,
            feed.Trips.Count,
            feed.Stops.Count,
            feed.StopTimes.Count,
            feed.Shapes.Count);

        return feed;
    }
}
