namespace server.Data.Entities;

public class RoutePattern
{
    public int Id { get; set; }
    public int TransitLineId { get; set; }
    public TransitLine TransitLine { get; set; } = null!;
    public int DirectionId { get; set; }
    public required string Headsign { get; set; }
    public required string GtfsShapeId { get; set; }

    public ICollection<PatternStop> PatternStops { get; set; } = [];
    public ICollection<RouteSegment> Segments { get; set; } = [];
}
