using NetTopologySuite.Geometries;

namespace server.Data.Entities;

public class RouteSegment
{
    public int Id { get; set; }
    public int RoutePatternId { get; set; }
    public RoutePattern RoutePattern { get; set; } = null!;
    public int SequenceIndex { get; set; }
    public int FromStopId { get; set; }
    public Stop FromStop { get; set; } = null!;
    public int ToStopId { get; set; }
    public Stop ToStop { get; set; } = null!;
    public required LineString Geometry { get; set; }
    public double LengthMeters { get; set; }
}
