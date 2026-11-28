using NetTopologySuite.Geometries;
using NetTopologySuite.Geometries.Prepared;
using NetTopologySuite.Index.Strtree;
using NetTopologySuite.Operation.Distance;

namespace VnAddr.Core.Geo;

/// <summary>Tìm phường mới chứa một tọa độ (STRtree + PreparedGeometry, ~6 µs/lần theo spike S2).</summary>
public sealed class WardLocator
{
    private readonly STRtree<(int Code, IPreparedGeometry Geometry)> _tree = new();
    private readonly Dictionary<int, Geometry> _byCode = new();
    private readonly GeometryFactory _factory = new(new PrecisionModel(), 4326);

    public WardLocator(IEnumerable<(int Code, Geometry Geometry)> wards)
    {
        foreach (var (code, geometry) in wards)
        {
            _byCode[code] = geometry;
            _tree.Insert(geometry.EnvelopeInternal, (code, PreparedGeometryFactory.Prepare(geometry)));
        }
        _tree.Build();
    }

    public int Count => _byCode.Count;

    /// <summary>Mã phường mới chứa điểm; null nếu điểm nằm ngoài mọi phường (biển, khe giữa polygon đã giản lược).</summary>
    public int? Locate(double lat, double lon)
    {
        var p = _factory.CreatePoint(new Coordinate(lon, lat));
        foreach (var (code, geometry) in _tree.Query(p.EnvelopeInternal))
        {
            if (geometry.Covers(p)) return code;
        }
        return null;
    }

    /// <summary>Khoảng cách (mét) từ điểm tới ranh giới phường; 0 nếu nằm trong.</summary>
    public double DistanceMeters(int wardCode, double lat, double lon)
    {
        if (!_byCode.TryGetValue(wardCode, out var geometry)) return double.PositiveInfinity;
        var p = _factory.CreatePoint(new Coordinate(lon, lat));
        if (geometry.Covers(p)) return 0;
        var nearest = DistanceOp.NearestPoints(geometry, p)[0];
        return Haversine(lat, lon, nearest.Y, nearest.X);
    }

    public static double Haversine(double lat1, double lon1, double lat2, double lon2)
    {
        const double r = 6_371_000;
        double Rad(double d) => d * Math.PI / 180;
        var dLat = Rad(lat2 - lat1);
        var dLon = Rad(lon2 - lon1);
        var a = Math.Pow(Math.Sin(dLat / 2), 2) + Math.Cos(Rad(lat1)) * Math.Cos(Rad(lat2)) * Math.Pow(Math.Sin(dLon / 2), 2);
        return 2 * r * Math.Asin(Math.Sqrt(a));
    }
}
