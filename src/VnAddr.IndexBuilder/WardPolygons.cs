using System.IO.Compression;
using System.Text.Json;
using NetTopologySuite.Geometries;
using NetTopologySuite.Simplify;

namespace VnAddr.IndexBuilder;

/// <summary>Đọc ranh giới phường mới từ zip GeoJSON của vietnamese-provinces-database và giản lược.</summary>
internal static class WardPolygons
{
    /// <summary>~33 m. Spike S2: 9,9 MB, tra điểm đúng 99,67% so với polygon gốc.</summary>
    public const double Tolerance = 0.0003;

    private static readonly GeometryFactory Factory = new(new PrecisionModel(), 4326);

    public static List<(int Code, Geometry Geometry)> ReadFromZip(string zipPath)
    {
        using var zip = ZipFile.OpenRead(zipPath);
        var result = new List<(int, Geometry)>();
        foreach (var entry in zip.Entries)
        {
            // json/geojson/01_ha_noi/wards/00004_ba_dinh.geojson
            if (!entry.FullName.EndsWith(".geojson", StringComparison.Ordinal) || !entry.FullName.Contains("/wards/")) continue;

            using var stream = entry.Open();
            using var doc = JsonDocument.Parse(stream);
            var feature = doc.RootElement.GetProperty("type").GetString() == "FeatureCollection"
                ? doc.RootElement.GetProperty("features")[0]
                : doc.RootElement;
            var code = int.Parse(entry.Name.Split('_')[0]);
            var geometry = ParseGeometry(feature.GetProperty("geometry"));
            if (!geometry.IsValid) geometry = geometry.Buffer(0);
            result.Add((code, TopologyPreservingSimplifier.Simplify(geometry, Tolerance)));
        }
        return result;
    }

    private static Geometry ParseGeometry(JsonElement g)
    {
        var coords = g.GetProperty("coordinates");
        return g.GetProperty("type").GetString() switch
        {
            "Polygon" => ParsePolygon(coords),
            "MultiPolygon" => Factory.CreateMultiPolygon(coords.EnumerateArray().Select(ParsePolygon).ToArray()),
            var t => throw new InvalidDataException($"Không hỗ trợ geometry {t}"),
        };
    }

    private static Polygon ParsePolygon(JsonElement rings)
    {
        var all = rings.EnumerateArray().Select(r => Factory.CreateLinearRing(
            r.EnumerateArray().Select(p => new Coordinate(p[0].GetDouble(), p[1].GetDouble())).ToArray())).ToArray();
        return Factory.CreatePolygon(all[0], all[1..]);
    }
}
