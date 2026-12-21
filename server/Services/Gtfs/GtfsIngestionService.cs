using Microsoft.EntityFrameworkCore;
using server.Data;
using server.Data.Entities;

namespace server.Services.Gtfs;

public class GtfsIngestionService(
    EnturGtfsDownloader downloader,
    AppDbContext db,
    ILogger<GtfsIngestionService> logger)
{
    private record CanonicalPattern(
        GtfsRoute Route,
        int DirectionId,
        string Headsign,
        string ShapeId,
        List<GtfsStopTime> OrderedStopTimes);

    public async Task<GtfsFeedData> IngestAsync(CancellationToken cancellationToken = default)
    {
        var feed = await downloader.DownloadAndParseRuterAsync(cancellationToken);

        logger.LogInformation(
            "Parsed Ruter GTFS feed: {Agencies} agencies, {Routes} routes, {Trips} trips, {Stops} stops, {StopTimes} stop_times, {Shapes} shapes.",
            feed.Agencies.Count,
            feed.Routes.Count,
            feed.Trips.Count,
            feed.Stops.Count,
            feed.StopTimes.Count,
            feed.Shapes.Count);

        var canonicalPatterns = SelectCanonicalPatterns(feed);
        logger.LogInformation("Selected {PatternCount} canonical (route, direction) patterns.", canonicalPatterns.Count);

        await UpsertFeedAsync(feed, canonicalPatterns, cancellationToken);
        logger.LogInformation("GTFS ingestion into PostgreSQL completed.");

        return feed;
    }

    private static List<CanonicalPattern> SelectCanonicalPatterns(GtfsFeedData feed)
    {
        var routesById = feed.Routes.ToDictionary(r => r.RouteId, StringComparer.OrdinalIgnoreCase);
        var stopTimesByTrip = feed.StopTimes
            .GroupBy(st => st.TripId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => g.OrderBy(st => st.StopSequence).ToList(),
                StringComparer.OrdinalIgnoreCase);

        var result = new List<CanonicalPattern>();

        foreach (var group in feed.Trips.GroupBy(t => (RouteId: t.RouteId.ToUpperInvariant(), t.DirectionId)))
        {
            if (!routesById.TryGetValue(group.First().RouteId, out var route))
            {
                continue;
            }

            var candidates = new List<(GtfsTrip Trip, List<GtfsStopTime> StopTimes, bool HasShape, string Signature)>();
            foreach (var trip in group)
            {
                if (!stopTimesByTrip.TryGetValue(trip.TripId, out var stopTimes) || stopTimes.Count < 2)
                {
                    continue;
                }

                var hasShape = !string.IsNullOrWhiteSpace(trip.ShapeId) && feed.Shapes.ContainsKey(trip.ShapeId);
                var signature = string.Join('|', stopTimes.Select(st => st.StopId));
                candidates.Add((trip, stopTimes, hasShape, signature));
            }

            if (candidates.Count == 0)
            {
                continue;
            }

            // Prefer trips with shapes if any exist in this direction
            var pool = candidates.Any(c => c.HasShape)
                ? candidates.Where(c => c.HasShape).ToList()
                : candidates;

            var winnerGroup = pool
                .GroupBy(c => (c.Signature, ShapeId: c.Trip.ShapeId ?? string.Empty))
                .OrderByDescending(g => g.Count())
                .ThenByDescending(g => g.First().StopTimes.Count)
                .First();

            var representative = winnerGroup.First();
            var headsign = !string.IsNullOrWhiteSpace(representative.Trip.Headsign)
                ? representative.Trip.Headsign
                : (!string.IsNullOrWhiteSpace(route.LongName) ? route.LongName : route.ShortName);

            result.Add(new CanonicalPattern(
                route,
                group.Key.DirectionId,
                headsign,
                representative.Trip.ShapeId ?? string.Empty,
                representative.StopTimes));
        }

        return result;
    }

    private async Task UpsertFeedAsync(
        GtfsFeedData feed,
        List<CanonicalPattern> canonicalPatterns,
        CancellationToken cancellationToken)
    {
        var gtfsStopsById = feed.Stops.ToDictionary(s => s.StopId, StringComparer.OrdinalIgnoreCase);

        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);

        // 1. Upsert only stops referenced by canonical patterns
        var referencedStopIds = canonicalPatterns
            .SelectMany(p => p.OrderedStopTimes)
            .Select(st => st.StopId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var existingStops = await db.Stops
            .ToDictionaryAsync(s => s.GtfsStopId, StringComparer.OrdinalIgnoreCase, cancellationToken);

        foreach (var gtfsStopId in referencedStopIds)
        {
            if (!gtfsStopsById.TryGetValue(gtfsStopId, out var gtfsStop))
            {
                continue;
            }

            var point = GtfsGeometryHelper.CreatePoint(gtfsStop.Lon, gtfsStop.Lat);
            if (existingStops.TryGetValue(gtfsStop.StopId, out var stopEntity))
            {
                stopEntity.Name = gtfsStop.Name;
                stopEntity.Location = point;
            }
            else
            {
                stopEntity = new Stop
                {
                    GtfsStopId = gtfsStop.StopId,
                    Name = gtfsStop.Name,
                    Location = point
                };
                db.Stops.Add(stopEntity);
                existingStops[gtfsStop.StopId] = stopEntity;
            }
        }

        // 2. Upsert TransitLines
        var existingLines = await db.TransitLines
            .ToDictionaryAsync(l => l.GtfsRouteId, StringComparer.OrdinalIgnoreCase, cancellationToken);

        foreach (var gtfsRoute in feed.Routes)
        {
            var mode = GtfsGeometryHelper.NormalizeMode(gtfsRoute.RouteType);
            var code = !string.IsNullOrWhiteSpace(gtfsRoute.ShortName) ? gtfsRoute.ShortName : gtfsRoute.RouteId;
            var name = !string.IsNullOrWhiteSpace(gtfsRoute.LongName) ? gtfsRoute.LongName : code;

            if (existingLines.TryGetValue(gtfsRoute.RouteId, out var lineEntity))
            {
                lineEntity.Code = code;
                lineEntity.Name = name;
                lineEntity.Mode = mode;
                lineEntity.Color = gtfsRoute.Color;
            }
            else
            {
                lineEntity = new TransitLine
                {
                    GtfsRouteId = gtfsRoute.RouteId,
                    Code = code,
                    Name = name,
                    Mode = mode,
                    Color = gtfsRoute.Color
                };
                db.TransitLines.Add(lineEntity);
                existingLines[gtfsRoute.RouteId] = lineEntity;
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        // 3. Upsert RoutePatterns
        var existingPatterns = await db.RoutePatterns
            .ToDictionaryAsync(p => (p.TransitLineId, p.DirectionId), cancellationToken);

        var patternEntities = new List<(CanonicalPattern Canonical, RoutePattern Entity)>(canonicalPatterns.Count);
        foreach (var canonical in canonicalPatterns)
        {
            var lineEntity = existingLines[canonical.Route.RouteId];
            var key = (lineEntity.Id, canonical.DirectionId);

            if (existingPatterns.TryGetValue(key, out var patternEntity))
            {
                patternEntity.Headsign = canonical.Headsign;
                patternEntity.GtfsShapeId = canonical.ShapeId;
            }
            else
            {
                patternEntity = new RoutePattern
                {
                    TransitLineId = lineEntity.Id,
                    DirectionId = canonical.DirectionId,
                    Headsign = canonical.Headsign,
                    GtfsShapeId = canonical.ShapeId
                };
                db.RoutePatterns.Add(patternEntity);
                existingPatterns[key] = patternEntity;
            }

            patternEntities.Add((canonical, patternEntity));
        }

        await db.SaveChangesAsync(cancellationToken);

        // 4. Upsert PatternStops & RouteSegments idempotently
        var existingPatternStops = (await db.PatternStops.ToListAsync(cancellationToken))
            .GroupBy(ps => ps.RoutePatternId)
            .ToDictionary(g => g.Key, g => g.ToDictionary(ps => ps.SequenceIndex));

        var existingSegments = (await db.RouteSegments.ToListAsync(cancellationToken))
            .GroupBy(s => s.RoutePatternId)
            .ToDictionary(g => g.Key, g => g.ToDictionary(s => s.SequenceIndex));

        var totalSegments = 0;

        foreach (var (canonical, patternEntity) in patternEntities)
        {
            var orderedStops = new List<(GtfsStop Stop, double? ShapeDistTraveled)>(canonical.OrderedStopTimes.Count);
            foreach (var st in canonical.OrderedStopTimes)
            {
                if (gtfsStopsById.TryGetValue(st.StopId, out var gtfsStop))
                {
                    orderedStops.Add((gtfsStop, st.ShapeDistTraveled));
                }
            }

            if (orderedStops.Count < 2)
            {
                continue;
            }

            existingPatternStops.TryGetValue(patternEntity.Id, out var patternStopMap);
            patternStopMap ??= [];

            for (var i = 0; i < orderedStops.Count; i++)
            {
                var (gtfsStop, shapeDist) = orderedStops[i];
                var stopEntity = existingStops[gtfsStop.StopId];

                if (patternStopMap.TryGetValue(i, out var psEntity))
                {
                    psEntity.StopId = stopEntity.Id;
                    psEntity.ShapeDistTraveled = shapeDist;
                }
                else
                {
                    db.PatternStops.Add(new PatternStop
                    {
                        RoutePatternId = patternEntity.Id,
                        StopId = stopEntity.Id,
                        SequenceIndex = i,
                        ShapeDistTraveled = shapeDist
                    });
                }
            }

            foreach (var extraPs in patternStopMap.Where(kv => kv.Key >= orderedStops.Count).Select(kv => kv.Value))
            {
                db.PatternStops.Remove(extraPs);
            }

            feed.Shapes.TryGetValue(canonical.ShapeId, out var shapePoints);
            var geometries = GtfsGeometryHelper.SliceSegmentsForPattern(orderedStops, shapePoints);

            existingSegments.TryGetValue(patternEntity.Id, out var segmentMap);
            segmentMap ??= [];

            for (var i = 0; i < geometries.Count; i++)
            {
                var fromStop = existingStops[orderedStops[i].Stop.StopId];
                var toStop = existingStops[orderedStops[i + 1].Stop.StopId];
                var geometry = geometries[i];
                var lengthMeters = GtfsGeometryHelper.CalculateLengthMeters(geometry);

                if (segmentMap.TryGetValue(i, out var segEntity))
                {
                    segEntity.FromStopId = fromStop.Id;
                    segEntity.ToStopId = toStop.Id;
                    segEntity.Geometry = geometry;
                    segEntity.LengthMeters = lengthMeters;
                }
                else
                {
                    db.RouteSegments.Add(new RouteSegment
                    {
                        RoutePatternId = patternEntity.Id,
                        SequenceIndex = i,
                        FromStopId = fromStop.Id,
                        ToStopId = toStop.Id,
                        Geometry = geometry,
                        LengthMeters = lengthMeters
                    });
                }

                totalSegments++;
            }

            foreach (var extraSeg in segmentMap.Where(kv => kv.Key >= geometries.Count).Select(kv => kv.Value))
            {
                db.RouteSegments.Remove(extraSeg);
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);

        logger.LogInformation(
            "Upserted {Lines} lines, {Stops} stops, {Patterns} patterns, and {Segments} segments.",
            existingLines.Count,
            existingStops.Count,
            patternEntities.Count,
            totalSegments);
    }
}
