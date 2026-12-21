using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace server.Services.Gtfs;

public static class GtfsCsvParser
{
    public static GtfsFeedData ParseRuterFeed(ZipArchive archive)
    {
        var (agencies, totalAgencyCount) = ParseAgencies(archive);
        var ruterAgencyIds = agencies
            .Select(a => a.AgencyId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var singleRuterAgency = totalAgencyCount == 1 && agencies.Count == 1;

        var routes = ParseRoutes(archive, ruterAgencyIds, singleRuterAgency);
        var routeIds = routes
            .Select(r => r.RouteId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var trips = ParseTrips(archive, routeIds);
        var tripIds = trips
            .Select(t => t.TripId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var shapeIds = trips
            .Where(t => !string.IsNullOrWhiteSpace(t.ShapeId))
            .Select(t => t.ShapeId!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var stopTimes = ParseStopTimes(archive, tripIds);
        var stopIds = stopTimes
            .Select(st => st.StopId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var stops = ParseStops(archive, stopIds);
        var shapes = ParseShapes(archive, shapeIds);

        return new GtfsFeedData(agencies, routes, trips, stops, stopTimes, shapes);
    }

    private static (List<GtfsAgency> RuterAgencies, int TotalCount) ParseAgencies(ZipArchive archive)
    {
        var result = new List<GtfsAgency>();
        var totalCount = 0;
        foreach (var row in ReadCsv(archive, "agency.txt"))
        {
            totalCount++;
            var agencyId = Get(row, "agency_id");
            var agencyName = Get(row, "agency_name");
            if (IsRuterAgency(agencyId, agencyName))
            {
                result.Add(new GtfsAgency(agencyId, agencyName));
            }
        }
        return (result, totalCount);
    }

    private static bool IsRuterAgency(string agencyId, string agencyName) =>
        agencyId.StartsWith("RUT", StringComparison.OrdinalIgnoreCase)
        || agencyId.Contains(":RUT", StringComparison.OrdinalIgnoreCase)
        || agencyName.Contains("Ruter", StringComparison.OrdinalIgnoreCase);

    private static List<GtfsRoute> ParseRoutes(
        ZipArchive archive,
        HashSet<string> ruterAgencyIds,
        bool singleRuterAgency)
    {
        var result = new List<GtfsRoute>();
        foreach (var row in ReadCsv(archive, "routes.txt"))
        {
            var routeId = Get(row, "route_id");
            var agencyId = Get(row, "agency_id");
            var isRuterRoute = ruterAgencyIds.Contains(agencyId)
                || (singleRuterAgency && string.IsNullOrWhiteSpace(agencyId))
                || routeId.StartsWith("RUT", StringComparison.OrdinalIgnoreCase);

            if (!isRuterRoute)
            {
                continue;
            }

            _ = int.TryParse(Get(row, "route_type"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var routeType);
            var rawColor = Get(row, "route_color");
            var color = string.IsNullOrWhiteSpace(rawColor) ? "#6B7280" : $"#{rawColor.TrimStart('#')}";

            result.Add(new GtfsRoute(
                routeId,
                agencyId,
                Get(row, "route_short_name"),
                Get(row, "route_long_name"),
                routeType,
                color));
        }
        return result;
    }

    private static List<GtfsTrip> ParseTrips(ZipArchive archive, HashSet<string> routeIds)
    {
        var result = new List<GtfsTrip>();
        foreach (var row in ReadCsv(archive, "trips.txt"))
        {
            var routeId = Get(row, "route_id");
            if (!routeIds.Contains(routeId))
            {
                continue;
            }

            var tripId = Get(row, "trip_id");
            if (string.IsNullOrWhiteSpace(tripId))
            {
                continue;
            }

            _ = int.TryParse(Get(row, "direction_id"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var directionId);
            var shapeId = Get(row, "shape_id");

            result.Add(new GtfsTrip(
                routeId,
                tripId,
                Get(row, "trip_headsign"),
                directionId,
                string.IsNullOrWhiteSpace(shapeId) ? null : shapeId));
        }
        return result;
    }

    private static List<GtfsStopTime> ParseStopTimes(ZipArchive archive, HashSet<string> tripIds)
    {
        var result = new List<GtfsStopTime>();
        foreach (var row in ReadCsv(archive, "stop_times.txt"))
        {
            var tripId = Get(row, "trip_id");
            if (!tripIds.Contains(tripId))
            {
                continue;
            }

            var stopId = Get(row, "stop_id");
            if (!int.TryParse(Get(row, "stop_sequence"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var seq))
            {
                continue;
            }

            double? dist = double.TryParse(
                Get(row, "shape_dist_traveled"),
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out var parsedDist)
                ? parsedDist
                : null;

            result.Add(new GtfsStopTime(tripId, stopId, seq, dist));
        }
        return result;
    }

    private static List<GtfsStop> ParseStops(ZipArchive archive, HashSet<string> stopIds)
    {
        var result = new List<GtfsStop>();
        foreach (var row in ReadCsv(archive, "stops.txt"))
        {
            var stopId = Get(row, "stop_id");
            if (!stopIds.Contains(stopId))
            {
                continue;
            }

            if (!double.TryParse(Get(row, "stop_lat"), NumberStyles.Float, CultureInfo.InvariantCulture, out var lat) ||
                !double.TryParse(Get(row, "stop_lon"), NumberStyles.Float, CultureInfo.InvariantCulture, out var lon))
            {
                continue;
            }

            result.Add(new GtfsStop(stopId, Get(row, "stop_name"), lat, lon));
        }
        return result;
    }

    private static Dictionary<string, List<GtfsShapePoint>> ParseShapes(ZipArchive archive, HashSet<string> shapeIds)
    {
        var result = new Dictionary<string, List<GtfsShapePoint>>(StringComparer.OrdinalIgnoreCase);
        if (shapeIds.Count == 0 || archive.GetEntry("shapes.txt") is null)
        {
            return result;
        }

        foreach (var row in ReadCsv(archive, "shapes.txt"))
        {
            var shapeId = Get(row, "shape_id");
            if (!shapeIds.Contains(shapeId))
            {
                continue;
            }

            if (!double.TryParse(Get(row, "shape_pt_lat"), NumberStyles.Float, CultureInfo.InvariantCulture, out var lat) ||
                !double.TryParse(Get(row, "shape_pt_lon"), NumberStyles.Float, CultureInfo.InvariantCulture, out var lon) ||
                !int.TryParse(Get(row, "shape_pt_sequence"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var seq))
            {
                continue;
            }

            double? dist = double.TryParse(
                Get(row, "shape_dist_traveled"),
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out var parsedDist)
                ? parsedDist
                : null;

            if (!result.TryGetValue(shapeId, out var points))
            {
                points = [];
                result[shapeId] = points;
            }

            points.Add(new GtfsShapePoint(shapeId, lat, lon, seq, dist));
        }

        foreach (var points in result.Values)
        {
            points.Sort((a, b) => a.Sequence.CompareTo(b.Sequence));
        }

        return result;
    }

    private static string Get(Dictionary<string, string> row, string column) =>
        row.TryGetValue(column, out var value) ? value : string.Empty;

    private static IEnumerable<Dictionary<string, string>> ReadCsv(ZipArchive archive, string entryName)
    {
        var entry = archive.GetEntry(entryName)
            ?? throw new InvalidOperationException($"GTFS archive is missing required file '{entryName}'.");

        using var stream = entry.Open();
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);

        var headerLine = reader.ReadLine();
        if (headerLine is null)
        {
            yield break;
        }

        var headers = ParseCsvLine(headerLine);
        while (reader.ReadLine() is { } line)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            var fields = ParseCsvLine(line);
            var row = new Dictionary<string, string>(headers.Count, StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < headers.Count; i++)
            {
                row[headers[i]] = i < fields.Count ? fields[i] : string.Empty;
            }
            yield return row;
        }
    }

    private static List<string> ParseCsvLine(string line)
    {
        var fields = new List<string>();
        var current = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < line.Length && line[i + 1] == '"')
                    {
                        current.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    current.Append(c);
                }
            }
            else if (c == '"')
            {
                inQuotes = true;
            }
            else if (c == ',')
            {
                fields.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(c);
            }
        }

        fields.Add(current.ToString());
        return fields;
    }
}
