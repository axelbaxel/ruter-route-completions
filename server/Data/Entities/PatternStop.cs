namespace server.Data.Entities;

public class PatternStop
{
    public int Id { get; set; }
    public int RoutePatternId { get; set; }
    public RoutePattern RoutePattern { get; set; } = null!;
    public int StopId { get; set; }
    public Stop Stop { get; set; } = null!;
    public int SequenceIndex { get; set; }
    public double? ShapeDistTraveled { get; set; }
}
