namespace server.Data.Entities;

public class TransitLine
{
    public int Id { get; set; }
    public required string GtfsRouteId { get; set; }
    public required string Code { get; set; }
    public required string Name { get; set; }
    public required string Mode { get; set; }
    public required string Color { get; set; }

    public ICollection<RoutePattern> Patterns { get; set; } = [];
}
