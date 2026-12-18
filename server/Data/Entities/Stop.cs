using NetTopologySuite.Geometries;

namespace server.Data.Entities;

public class Stop
{
    public int Id { get; set; }
    public required string GtfsStopId { get; set; }
    public required string Name { get; set; }
    public required Point Location { get; set; }

    public ICollection<PatternStop> PatternStops { get; set; } = [];
}
