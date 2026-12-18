namespace server.Services.Gtfs;

public class GtfsOptions
{
    public const string SectionName = "Entur";

    public string GtfsUrl { get; set; } =
        "https://storage.googleapis.com/marduk-production/outbound/gtfs/rb_rut-aggregated-gtfs.zip";

    public string ClientName { get; set; } = "ruter-route-completions-dev";
}
