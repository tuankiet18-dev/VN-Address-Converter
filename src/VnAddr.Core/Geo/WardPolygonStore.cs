using NetTopologySuite.Geometries;
using NetTopologySuite.IO;

namespace VnAddr.Core.Geo;

/// <summary>
/// File ranh giới phường mới: lặp lại [int32 mã phường][int32 độ dài][WKB]. Tọa độ WGS84 (lon, lat).
/// </summary>
public static class WardPolygonStore
{
    public static void Save(IEnumerable<(int Code, Geometry Geometry)> wards, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var w = new BinaryWriter(File.Create(path));
        var writer = new WKBWriter();
        foreach (var (code, geometry) in wards)
        {
            var bytes = writer.Write(geometry);
            w.Write(code);
            w.Write(bytes.Length);
            w.Write(bytes);
        }
    }

    public static IReadOnlyList<(int Code, Geometry Geometry)> Load(string path)
    {
        using var file = File.OpenRead(path);
        return Load(file);
    }

    public static IReadOnlyList<(int Code, Geometry Geometry)> Load(Stream stream)
    {
        var reader = new WKBReader();
        var list = new List<(int, Geometry)>();
        using var r = new BinaryReader(stream);
        while (r.BaseStream.Position < r.BaseStream.Length)
        {
            var code = r.ReadInt32();
            var len = r.ReadInt32();
            list.Add((code, reader.Read(r.ReadBytes(len))));
        }
        return list;
    }
}
