using Microsoft.EntityFrameworkCore;
using server.Data;

namespace server.Endpoints;

public static class LineEndpoints
{
    public static RouteGroupBuilder MapLineEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/lines/{patternId:int}/stops", GetPatternStopsAsync)
            .WithName("GetPatternStops")
            .Produces<IReadOnlyList<PatternStopDto>>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound);

        return api;
    }

    private static async Task<IResult> GetPatternStopsAsync(
        AppDbContext db,
        int patternId,
        CancellationToken cancellationToken)
    {
        var patternExists = await db.RoutePatterns
            .AsNoTracking()
            .AnyAsync(p => p.Id == patternId, cancellationToken);

        if (!patternExists)
        {
            return Results.NotFound();
        }

        var stops = await db.PatternStops
            .AsNoTracking()
            .Where(ps => ps.RoutePatternId == patternId)
            .OrderBy(ps => ps.SequenceIndex)
            .Select(ps => new PatternStopDto(
                ps.StopId,
                ps.Stop.Name,
                ps.SequenceIndex,
                ps.Stop.Location.Y,
                ps.Stop.Location.X))
            .ToListAsync(cancellationToken);

        return Results.Ok(stops);
    }
}

public sealed record PatternStopDto(
    int StopId,
    string Name,
    int SequenceIndex,
    double Lat,
    double Lon);
