using System.Diagnostics;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using VnAddr.Core.Conversion;
using VnAddr.Core.Geo;
using VnAddr.Core.Model;
using VnAddr.Infrastructure;

// Usage:
//   dotnet run --project src/VnAddr.Cli -- convert "123 nguyen trai p2 q5 hcm"
//   dotnet run --project src/VnAddr.Cli -- eval eval/datasets/dev.csv [report.md]
//   --geocode: giải quyết phường bị chia bằng Amazon Location (cần AWS credentials, có phí theo lần gọi)
// Biến môi trường VNADDR_INDEX đổi đường dẫn index (mặc định data/index/index.json.gz);
// file ranh giới wards.wkb.bin nằm cùng thư mục.
Console.OutputEncoding = Encoding.UTF8;
var geocode = args.Contains("--geocode");
args = args.Where(a => a != "--geocode").ToArray();
if (args.Length < 2)
{
    Console.Error.WriteLine("Usage: convert <address> | eval <dataset.csv> [report.md]  [--geocode]");
    return 2;
}

var indexPath = Environment.GetEnvironmentVariable("VNADDR_INDEX") ?? Path.Combine("data", "index", "index.json.gz");
var sw = Stopwatch.StartNew();
SplitWardResolver? resolver = null;
if (geocode)
{
    var locator = new WardLocator(WardPolygonStore.Load(Path.Combine(Path.GetDirectoryName(indexPath)!, "wards.wkb.bin")));
    resolver = new SplitWardResolver(locator, new AmazonLocationGeocoder());
}
var converter = new AddressConverter(IndexStore.Load(indexPath), resolver);
var initMs = sw.ElapsedMilliseconds;

switch (args[0])
{
    case "convert":
        var json = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
        };
        Console.WriteLine(JsonSerializer.Serialize(await converter.ConvertAsync(args[1]), json));
        return 0;

    case "eval":
        var report = await Eval.RunAsync(converter, args[1], initMs);
        if (args.Length > 2) File.WriteAllText(args[2], report);
        Console.WriteLine(report);
        return 0;

    default:
        Console.Error.WriteLine($"Lệnh không hợp lệ: {args[0]}");
        return 2;
}

internal static class Eval
{
    /// <summary>Dataset CSV: id,variant,address,old_ward_code,expected_new_ward_code (address có thể có ngoặc kép).</summary>
    public static async Task<string> RunAsync(AddressConverter converter, string datasetPath, long initMs)
    {
        var rows = ReadDataset(datasetPath);
        foreach (var r in rows.Take(50)) converter.Convert(r.Address); // warm-up (không gọi geocoder)

        var stats = new Dictionary<string, VariantStats>();
        var splitOutcomes = new Dictionary<string, int>();
        var latencies = new List<double>();
        var failures = new List<string>();
        foreach (var r in rows)
        {
            var t = Stopwatch.GetTimestamp();
            var res = await converter.ConvertAsync(r.Address);
            latencies.Add(Stopwatch.GetElapsedTime(t).TotalMilliseconds);
            if (res.Trace?.Split is { } split)
            {
                var key = split.Outcome.ToString();
                splitOutcomes[key] = splitOutcomes.GetValueOrDefault(key) + 1;
            }

            var s = stats.TryGetValue(r.Variant, out var x) ? x : stats[r.Variant] = new VariantStats();
            var ok = res.Result?.WardCode == r.Expected;
            s.Total++;
            if (ok) s.Correct++;
            if (res.Status == ConvertStatus.Resolved)
            {
                s.Resolved++;
                if (ok) s.ResolvedCorrect++;
            }
            if (!ok && failures.Count < 40)
                failures.Add($"- [{r.Variant}] `{r.Address}` → `{res.Result?.Ward ?? "∅"}, {res.Result?.Province}` (conf {res.Confidence}, {res.Trace?.Tier}, split {res.Trace?.Split?.Outcome} {res.Trace?.Split?.GeocodePlaceType}); mong đợi mã {r.Expected}");
        }

        latencies.Sort();
        double P(double q) => latencies[Math.Min(latencies.Count - 1, (int)(latencies.Count * q))];
        var total = new VariantStats
        {
            Total = stats.Values.Sum(s => s.Total), Correct = stats.Values.Sum(s => s.Correct),
            Resolved = stats.Values.Sum(s => s.Resolved), ResolvedCorrect = stats.Values.Sum(s => s.ResolvedCorrect),
        };

        var sb = new StringBuilder();
        sb.AppendLine($"Dataset: `{Path.GetFileName(datasetPath)}` · {rows.Count} địa chỉ · nạp index {initMs} ms");
        sb.AppendLine();
        sb.AppendLine("| Biến thể | Đúng | Tỷ lệ | Tự tin (Resolved) | Đúng trong Resolved |");
        sb.AppendLine("|---|---|---|---|---|");
        foreach (var (k, s) in stats.Append(new("**Tổng**", total)))
            sb.AppendLine($"| {k} | {s.Correct}/{s.Total} | {s.Accuracy:P1} | {s.ResolvedRate:P0} | {s.Precision:P1} |");
        sb.AppendLine();
        sb.AppendLine($"Độ trễ (1 luồng): p50 {P(0.5):F3} ms · p95 {P(0.95):F3} ms · p99 {P(0.99):F3} ms");
        sb.AppendLine();
        if (splitOutcomes.Count > 0)
        {
            sb.AppendLine("Phường bị chia: " + string.Join(" · ", splitOutcomes.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key} {kv.Value}")));
            sb.AppendLine();
        }
        sb.AppendLine("### Ví dụ sai");
        failures.ForEach(f => sb.AppendLine(f));
        return sb.ToString();
    }

    private static List<(string Variant, string Address, int Expected)> ReadDataset(string path)
    {
        var list = new List<(string, string, int)>();
        foreach (var line in File.ReadLines(path, Encoding.UTF8).Skip(1))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            var first = line.IndexOf(',');
            var second = line.IndexOf(',', first + 1);
            var last = line.LastIndexOf(',');
            var beforeLast = line.LastIndexOf(',', last - 1); // cột old_ward_code
            var address = line[(second + 1)..beforeLast];
            if (address.StartsWith('"')) address = address[1..^1].Replace("\"\"", "\"");
            list.Add((line[(first + 1)..second], address, int.Parse(line[(last + 1)..])));
        }
        return list;
    }

    private sealed class VariantStats
    {
        public int Total, Correct, Resolved, ResolvedCorrect;
        public double Accuracy => Total == 0 ? 0 : (double)Correct / Total;
        public double ResolvedRate => Total == 0 ? 0 : (double)Resolved / Total;
        public double Precision => Resolved == 0 ? 0 : (double)ResolvedCorrect / Resolved;
    }
}
