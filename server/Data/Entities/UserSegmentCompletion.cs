namespace server.Data.Entities;

public class UserSegmentCompletion
{
    public int Id { get; set; }
    public required string UserId { get; set; }
    public int RouteSegmentId { get; set; }
    public RouteSegment RouteSegment { get; set; } = null!;
    public DateTimeOffset CompletedAt { get; set; } = DateTimeOffset.UtcNow;
}
