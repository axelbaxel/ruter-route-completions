using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using server.Data;

namespace server.Endpoints;

public static class CompletionEndpoints
{
    public static RouteGroupBuilder MapCompletionEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/completions", GetCompletionsAsync)
            .WithName("GetCompletions")
            .RequireAuthorization()
            .Produces<CompletionsResponseDto>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized);

        return api;
    }

    private static async Task<IResult> GetCompletionsAsync(
        AppDbContext db,
        CancellationToken cancellationToken,
        ClaimsPrincipal user)
    {
        var userId = user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue("sub");

        if (string.IsNullOrWhiteSpace(userId))
        {
          return Results.Unauthorized();
        }

        var completedSegments = await db.UserSegmentCompletions
            .AsNoTracking()
            .Where(c => c.UserId == userId)
            .Select(c => new 
            {
                c.RouteSegmentId,
                c.RouteSegment.LengthMeters,
                c.RouteSegment.RoutePattern.TransitLine.Mode
            }
            )
            .ToListAsync(cancellationToken);
        
        var trips = await db.UserTripLogs
            .AsNoTracking()
            .Where(t => t.UserId == userId)
            .OrderByDescending(t => t.CreatedAt)
            .Select(t => new TripLogDto(
                t.Id,
                t.RoutePatternId,
                t.RoutePattern.TransitLine.Code,
                t.RoutePattern.TransitLine.Mode,
                t.RoutePattern.Headsign,
                t.BoardingStopId,
                t.BoardingStop.Name,
                t.DeboardingStopId,
                t.DeboardingStop.Name,
                t.CreatedAt
            ))
            .ToListAsync(cancellationToken);

        var networkMetersByMode = await db.RouteSegments
            .AsNoTracking()
            .GroupBy(s => s.RoutePattern.TransitLine.Mode)
            .Select(g => new
            {
              Mode = g.Key,
              TotalMeters = g.Sum(s => s.LengthMeters)
            })
            .ToListAsync(cancellationToken);

        var completedMetersByMode = completedSegments
            .GroupBy(s => s.Mode)
            .ToDictionary(g => g.Key, g => g.Sum(s => s.LengthMeters));
        
        var completedMeters = completedSegments.Sum(s => s.LengthMeters);
        var totalNetworkMeters = networkMetersByMode.Sum(m => m.TotalMeters);

        var completedKm = completedMeters / 1000.0;
        var totalNetworkKm = totalNetworkMeters / 1000.0;

        var completionPercent = totalNetworkMeters > 0
            ? completedMeters / totalNetworkMeters * 100.0
            : 0.0;
        
        var byMode = networkMetersByMode
            .OrderBy(m => m.Mode)
            .Select(m =>
            {
                var modeCompletedMeters = completedMetersByMode.GetValueOrDefault(m.Mode);
                var modePercent = m.TotalMeters > 0
                    ? modeCompletedMeters / m.TotalMeters * 100.0
                    : 0.0;
                
                return new ModeCompletionDto(
                    m.Mode,
                    modeCompletedMeters / 1000.0,
                    m.TotalMeters / 1000.0,
                    modePercent);
                
            })
            .ToList();
        var completedSegmentIds = completedSegments
            .Select(s => s.RouteSegmentId)
            .ToList();

        return Results.Ok(new CompletionsResponseDto(
            completedSegmentIds,
            trips,
            completedKm,
            totalNetworkKm,
            completionPercent,
            byMode));
    }
}

public sealed record CompletionsResponseDto(
    IReadOnlyList<int> CompletedSegmentIds,
    IReadOnlyList<TripLogDto> Trips,
    double CompletedKm,
    double TotalNetworkKm,
    double CompletionPercent,
    IReadOnlyList<ModeCompletionDto> ByMode);
public sealed record ModeCompletionDto(
    string Mode,
    double CompletedKm,
    double TotalKm,
    double CompletionPercent);

public sealed record TripLogDto(
    int TripId,
    int PatternId,
    string LineCode,
    string Mode,
    string Headsign,
    int BoardingStopId,
    string BoardingStopName,
    int DeboardingStopId,
    string DeboardingStopName,
    DateTimeOffset CreatedAt);
