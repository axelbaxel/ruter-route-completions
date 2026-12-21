namespace server.Data.Entities;

public class UserTripLog
{
    public int Id { get; set; }
    public required string UserId { get; set; }
    public int RoutePatternId { get; set; }
    public RoutePattern RoutePattern { get; set; } = null!;
    public int BoardingStopId { get; set; }
    public Stop BoardingStop { get; set; } = null!;
    public int DeboardingStopId { get; set; }
    public Stop DeboardingStop { get; set; } = null!;
    public int BoardingSequenceIndex { get; set; }
    public int DeboardingSequenceIndex { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
