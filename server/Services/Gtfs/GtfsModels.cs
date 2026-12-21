namespace server.Services.Gtfs;

public record GtfsAgency(string AgencyId, string AgencyName);

public record GtfsRoute(
    string RouteId,
    string AgencyId,
    string ShortName,
    string LongName,
    int RouteType,
    string Color);

public record GtfsTrip(
    string RouteId,
    string TripId,
    string Headsign,
    int DirectionId,
    string? ShapeId);

public record GtfsStop(
    string StopId,
    string Name,
    double Lat,
    double Lon);

public record GtfsStopTime(
    string TripId,
    string StopId,
    int StopSequence,
    double? ShapeDistTraveled);

public record GtfsShapePoint(
    string ShapeId,
    double Lat,
    double Lon,
    int Sequence,
    double? DistTraveled);

public record GtfsFeedData(
    IReadOnlyList<GtfsAgency> Agencies,
    IReadOnlyList<GtfsRoute> Routes,
    IReadOnlyList<GtfsTrip> Trips,
    IReadOnlyList<GtfsStop> Stops,
    IReadOnlyList<GtfsStopTime> StopTimes,
    IReadOnlyDictionary<string, List<GtfsShapePoint>> Shapes);
