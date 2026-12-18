using NetTopologySuite;
using NetTopologySuite.Geometries;

namespace server.Services.Gtfs;

public static class GtfsGeometryHelper
{
    private const double EarthRadiusMeters = 6_371_000.0;

    private static readonly GeometryFactory GeometryFactory =
        NtsGeometryServices.Instance.CreateGeometryFactory(srid: 4326);

    public static Point CreatePoint(double lon, double lat) =>
        GeometryFactory.CreatePoint(new Coordinate(lon, lat));

    public static LineString CreateLineString(IReadOnlyList<Coordinate> coordinates) =>
        GeometryFactory.CreateLineString(coordinates.ToArray());

    public static string NormalizeMode(int routeType) => routeType switch
    {
        1 or (>= 400 and <= 499) => "metro",
        0 or (>= 900 and <= 999) => "tram",
        2 or (>= 100 and <= 199) => "rail",
        4 or (>= 1000 and <= 1099) => "ferry",
        _ => "bus"
    };

    public static double CalculateLengthMeters(LineString lineString)
    {
        var coords = lineString.Coordinates;
        double total = 0;
        for (var i = 0; i < coords.Length - 1; i++)
        {
            total += HaversineMeters(coords[i].Y, coords[i].X, coords[i + 1].Y, coords[i + 1].X);
        }
        return total;
    }

    public static double HaversineMeters(double lat1, double lon1, double lat2, double lon2)
    {
        var dLat = DegreesToRadians(lat2 - lat1);
        var dLon = DegreesToRadians(lon2 - lon1);
        var rLat1 = DegreesToRadians(lat1);
        var rLat2 = DegreesToRadians(lat2);

        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(rLat1) * Math.Cos(rLat2) *
                Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        return EarthRadiusMeters * c;
    }

    /// <summary>
    /// Slices a shape polyline into segments between consecutive stops.
    /// Uses shape_dist_traveled when available on both stop_times and shape points;
    /// otherwise projects stops monotonically onto the shape polyline.
    /// </summary>
    public static List<LineString> SliceSegmentsForPattern(
        IReadOnlyList<(GtfsStop Stop, double? ShapeDistTraveled)> orderedStops,
        IReadOnlyList<GtfsShapePoint>? shapePoints)
    {
        var segmentCount = orderedStops.Count - 1;
        var segments = new List<LineString>(segmentCount);

        if (shapePoints is null || shapePoints.Count < 2)
        {
            for (var i = 0; i < segmentCount; i++)
            {
                segments.Add(FallbackSegment(orderedStops[i].Stop, orderedStops[i + 1].Stop));
            }
            return segments;
        }

        var useShapeDist =
            orderedStops.All(s => s.ShapeDistTraveled.HasValue) &&
            shapePoints.All(p => p.DistTraveled.HasValue);

        double[] shapeDistances;
        if (useShapeDist)
        {
            shapeDistances = shapePoints.Select(p => p.DistTraveled!.Value).ToArray();
        }
        else
        {
            shapeDistances = new double[shapePoints.Count];
            for (var i = 1; i < shapePoints.Count; i++)
            {
                shapeDistances[i] = shapeDistances[i - 1] + HaversineMeters(
                    shapePoints[i - 1].Lat, shapePoints[i - 1].Lon,
                    shapePoints[i].Lat, shapePoints[i].Lon);
            }
        }

        var stopPositions = new double[orderedStops.Count];
        if (useShapeDist)
        {
            for (var i = 0; i < orderedStops.Count; i++)
            {
                stopPositions[i] = orderedStops[i].ShapeDistTraveled!.Value;
            }
        }
        else
        {
            var minDistance = 0.0;
            for (var i = 0; i < orderedStops.Count; i++)
            {
                var projected = ProjectPointOntoPolyline(
                    orderedStops[i].Stop.Lat,
                    orderedStops[i].Stop.Lon,
                    shapePoints,
                    shapeDistances,
                    minDistance);
                stopPositions[i] = projected;
                minDistance = projected;
            }
        }

        for (var i = 0; i < segmentCount; i++)
        {
            var startDist = stopPositions[i];
            var endDist = stopPositions[i + 1];

            if (endDist <= startDist)
            {
                segments.Add(FallbackSegment(orderedStops[i].Stop, orderedStops[i + 1].Stop));
                continue;
            }

            var coords = ExtractSubPolyline(shapePoints, shapeDistances, startDist, endDist);
            segments.Add(coords.Count >= 2
                ? CreateLineString(coords)
                : FallbackSegment(orderedStops[i].Stop, orderedStops[i + 1].Stop));
        }

        return segments;
    }

    private static LineString FallbackSegment(GtfsStop from, GtfsStop to) =>
        CreateLineString(
        [
            new Coordinate(from.Lon, from.Lat),
            new Coordinate(to.Lon, to.Lat)
        ]);

    private static double ProjectPointOntoPolyline(
        double lat,
        double lon,
        IReadOnlyList<GtfsShapePoint> shapePoints,
        double[] shapeDistances,
        double minDistance)
    {
        var bestDistAlongShape = minDistance;
        var bestErrorSq = double.MaxValue;

        // Equirectangular scale at Oslo's latitude (~60 deg) for fast local projection
        var cosLat = Math.Cos(DegreesToRadians(lat));

        for (var i = 0; i < shapePoints.Count - 1; i++)
        {
            if (shapeDistances[i + 1] < minDistance)
            {
                continue;
            }

            var ax = shapePoints[i].Lon * cosLat;
            var ay = shapePoints[i].Lat;
            var bx = shapePoints[i + 1].Lon * cosLat;
            var by = shapePoints[i + 1].Lat;
            var px = lon * cosLat;
            var py = lat;

            var dx = bx - ax;
            var dy = by - ay;
            var lenSq = dx * dx + dy * dy;

            var t = lenSq > 0
                ? Math.Clamp(((px - ax) * dx + (py - ay) * dy) / lenSq, 0.0, 1.0)
                : 0.0;

            var projDist = shapeDistances[i] + t * (shapeDistances[i + 1] - shapeDistances[i]);
            if (projDist < minDistance)
            {
                projDist = minDistance;
            }

            var cx = ax + t * dx;
            var cy = ay + t * dy;
            var errSq = (px - cx) * (px - cx) + (py - cy) * (py - cy);

            if (errSq < bestErrorSq)
            {
                bestErrorSq = errSq;
                bestDistAlongShape = projDist;
            }
        }

        return bestDistAlongShape;
    }

    private static List<Coordinate> ExtractSubPolyline(
        IReadOnlyList<GtfsShapePoint> shapePoints,
        double[] shapeDistances,
        double startDist,
        double endDist)
    {
        var coords = new List<Coordinate>();
        coords.Add(InterpolateAt(shapePoints, shapeDistances, startDist));

        for (var i = 0; i < shapePoints.Count; i++)
        {
            if (shapeDistances[i] > startDist && shapeDistances[i] < endDist)
            {
                var coord = new Coordinate(shapePoints[i].Lon, shapePoints[i].Lat);
                if (!coord.Equals2D(coords[^1]))
                {
                    coords.Add(coord);
                }
            }
        }

        var endCoord = InterpolateAt(shapePoints, shapeDistances, endDist);
        if (!endCoord.Equals2D(coords[^1]))
        {
            coords.Add(endCoord);
        }

        return coords;
    }

    private static Coordinate InterpolateAt(
        IReadOnlyList<GtfsShapePoint> shapePoints,
        double[] shapeDistances,
        double targetDist)
    {
        if (targetDist <= shapeDistances[0])
        {
            return new Coordinate(shapePoints[0].Lon, shapePoints[0].Lat);
        }

        var last = shapePoints.Count - 1;
        if (targetDist >= shapeDistances[last])
        {
            return new Coordinate(shapePoints[last].Lon, shapePoints[last].Lat);
        }

        var idx = Array.BinarySearch(shapeDistances, targetDist);
        if (idx >= 0)
        {
            return new Coordinate(shapePoints[idx].Lon, shapePoints[idx].Lat);
        }

        var nextIdx = ~idx;
        var prevIdx = nextIdx - 1;
        var span = shapeDistances[nextIdx] - shapeDistances[prevIdx];
        var t = span > 0 ? (targetDist - shapeDistances[prevIdx]) / span : 0.0;

        var lon = shapePoints[prevIdx].Lon + t * (shapePoints[nextIdx].Lon - shapePoints[prevIdx].Lon);
        var lat = shapePoints[prevIdx].Lat + t * (shapePoints[nextIdx].Lat - shapePoints[prevIdx].Lat);
        return new Coordinate(lon, lat);
    }

    private static double DegreesToRadians(double degrees) => degrees * (Math.PI / 180.0);
}
