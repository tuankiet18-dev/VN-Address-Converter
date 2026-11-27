using System.Diagnostics;
using NetTopologySuite.Geometries;
using NetTopologySuite.Geometries.Prepared;
using NetTopologySuite.Index.Strtree;
using NetTopologySuite.IO;

// Usage: dotnet run -c Release -- <wards_x.wkb.bin>
var path = args[0];
var gcBefore = GC.GetTotalMemory(true);
var sw = Stopwatch.StartNew();

var bytes = File.ReadAllBytes(path);
var tRead = sw.ElapsedMilliseconds;

var reader = new WKBReader();
var tree = new STRtree<(int Code, IPreparedGeometry Geom)>();
var all = new List<Geometry>();
using (var br = new BinaryReader(new MemoryStream(bytes)))
{
    while (br.BaseStream.Position < br.BaseStream.Length)
    {
        var code = br.ReadInt32();
        var len = br.ReadInt32();
        var g = reader.Read(br.ReadBytes(len));
        all.Add(g);
        tree.Insert(g.EnvelopeInternal, (code, PreparedGeometryFactory.Prepare(g)));
    }
}
var tParse = sw.ElapsedMilliseconds;
tree.Build();
var tBuild = sw.ElapsedMilliseconds;

// Lookups: điểm ngẫu nhiên trong bbox của các phường
var rnd = new Random(1);
var gf = new GeometryFactory();
var pts = Enumerable.Range(0, 100_000).Select(_ =>
{
    var e = all[rnd.Next(all.Count)].EnvelopeInternal;
    return gf.CreatePoint(new Coordinate(e.MinX + rnd.NextDouble() * e.Width, e.MinY + rnd.NextDouble() * e.Height));
}).ToArray();

int Lookup(Point p)
{
    foreach (var (code, geom) in tree.Query(p.EnvelopeInternal))
        if (geom.Covers(p)) return code;
    return -1;
}

for (int i = 0; i < 2000; i++) Lookup(pts[i]); // warm-up (prepared geometry builds indexes lazily)
var lsw = Stopwatch.StartNew();
int found = 0;
foreach (var p in pts) if (Lookup(p) >= 0) found++;
var lookupMs = lsw.Elapsed.TotalMilliseconds;

var gcAfter = GC.GetTotalMemory(true);
Console.WriteLine($"File: {Path.GetFileName(path)} ({bytes.Length / 1e6:F1} MB), phường: {all.Count}");
Console.WriteLine($"Đọc file: {tRead} ms · Parse WKB + insert: {tParse - tRead} ms · Build STRtree: {tBuild - tParse} ms · Tổng init: {tBuild} ms");
Console.WriteLine($"Managed heap tăng: {(gcAfter - gcBefore) / 1e6:F0} MB · Working set: {Environment.WorkingSet / 1e6:F0} MB");
Console.WriteLine($"100.000 lookup: {lookupMs:F0} ms ({lookupMs * 1000 / pts.Length:F1} µs/lookup), tìm thấy {found}");
