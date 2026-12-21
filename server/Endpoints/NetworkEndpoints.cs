using Microsoft.EntityFrameworkCore;
using server.Data;

namespace server.Endpoints;

public static class NetworkEndpoints
{
    private static readonly HashSet<string> AllowedModes =
    [
        "metro",
        "tram",
        "bus",
        "ferry",
        "rail"
    ];

    public static RouteGroupBuilder MapNetworkEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/network", GetNetworkAsync)
            .WithName("GetNetwork")
            .Produces<GeoJsonFeatureCollection>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        return api;
    }

    private static async Task<IResult> GetNetworkAsync(
        AppDbContext db,
        string? mode,
        CancellationToken cancellationToken)
    {
        List<string>? requestedModes = null;
        if (!string.IsNullOrWhiteSpace(mode))
        {
            requestedModes = mode
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(m => m.ToLowerInvariant())
                .Distinct()
                .ToList();

            var invalidModes = requestedModes.Where(m => !AllowedModes.Contains(m)).ToList();
            if (invalidModes.Count > 0)
            {
                return Results.BadRequest(new
                {
                    error = $"Invalid mode(s): {string.Join(", ", invalidModes)}. Allowed values: {string.Join(", ", AllowedModes)}."
                });
            }
        }

        var query = db.RouteSegments.AsNoTracking();

        if (requestedModes is { Count: > 0 })
        {
            query = query.Where(s => requestedModes.Contains(s.RoutePattern.TransitLine.Mode));
        }

        var segments = await query
            .Select(s => new
            {
                s.Id,
                s.RoutePatternId,
                s.SequenceIndex,
                s.FromStopId,
                s.ToStopId,
                s.LengthMeters,
                LineId = s.RoutePattern.TransitLineId,
                LineCode = s.RoutePattern.TransitLine.Code,
                LineName = s.RoutePattern.TransitLine.Name,
                Mode = s.RoutePattern.TransitLine.Mode,
                Color = s.RoutePattern.TransitLine.Color,
                Headsign = s.RoutePattern.Headsign,
                s.Geometry
            })
            .ToListAsync(cancellationToken);

        var features = segments.Select(s => new GeoJsonFeature(
            Type: "Feature",
            Id: s.Id,
            Geometry: new GeoJsonLineString(
                Type: "LineString",
                Coordinates: s.Geometry.Coordinates.Select(c => new[] { c.X, c.Y }).ToArray()),
            Properties: new NetworkSegmentProperties(
                Id: s.Id,
                LineId: s.LineId,
                LineCode: s.LineCode,
                LineName: s.LineName,
                Mode: s.Mode,
                Color: s.Color,
                PatternId: s.RoutePatternId,
                Headsign: s.Headsign,
                SequenceIndex: s.SequenceIndex,
                FromStopId: s.FromStopId,
                ToStopId: s.ToStopId,
                LengthMeters: s.LengthMeters)))
            .ToList();

        return Results.Ok(new GeoJsonFeatureCollection("FeatureCollection", features));
    }
}

public sealed record GeoJsonFeatureCollection(
    string Type,
    IReadOnlyList<GeoJsonFeature> Features);

public sealed record GeoJsonFeature(
    string Type,
    int Id,
    GeoJsonLineString Geometry,
    NetworkSegmentProperties Properties);

public sealed record GeoJsonLineString(
    string Type,
    double[][] Coordinates);

public sealed record NetworkSegmentProperties(
    int Id,
    int LineId,
    string LineCode,
    string LineName,
    string Mode,
    string Color,
    int PatternId,
    string Headsign,
    int SequenceIndex,
    int FromStopId,
    int ToStopId,
    double LengthMeters);
