using System.Globalization;
using System.Text.Json;
using VnAddr.Core.Model;
using VnAddr.IndexBuilder;

// Sinh index tra cứu từ dữ liệu nguồn (MIT) trong data/raw.
// Usage: dotnet run --project src/VnAddr.IndexBuilder -- [rawDir] [outPath]
var rawDir = args.Length > 0 ? args[0] : Path.Combine("data", "raw");
var outPath = args.Length > 1 ? args[1] : Path.Combine("data", "index", "index.json.gz");
const string VpdVersion = "v5.2.0";

string RawFile(string name) => Path.Combine(rawDir, name);
static int ParseCode(string s) => (int)double.Parse(s, CultureInfo.InvariantCulture);
static double ParseDouble(string s) => double.TryParse(s, CultureInfo.InvariantCulture, out var v) ? v : double.NaN;

// "Phường 2" → "2", "Huyện Vị Xuyên" → "Vị Xuyên"
static string StripType(string fullName, string type) =>
    type.Length > 0 && fullName.StartsWith(type + " ", StringComparison.Ordinal) ? fullName[(type.Length + 1)..] : fullName;

// Cách viết khác của tên tỉnh cũ (theo mã tỉnh) mà người dùng hay dùng.
var provinceAliases = new Dictionary<int, string[]>
{
    [1] = ["hn"],
    [79] = ["hcm", "tp hcm", "sài gòn", "saigon", "sg", "hồ chí minh"],
    [46] = ["thừa thiên huế", "tt huế", "tth"],
    [77] = ["brvt", "br vt", "vũng tàu", "bà rịa vũng tàu"],
    [66] = ["daklak", "đắc lắc", "dak lak"],
    [67] = ["daknong", "đắc nông", "dak nong"],
    [62] = ["kontum"],
    [89] = ["an giang"],
};

// ---- 1. Danh mục cũ (vietnamadminunits)
var legacyRows = Csv.Read(RawFile("legacy_63-province-10040-ward_with_location.csv")).ToList();
var oldProvinces = legacyRows
    .GroupBy(r => ParseCode(r["provinceCode"]))
    .Select(g =>
    {
        var r = g.First();
        return new OldProvince(g.Key, r["province"], r["provinceShort"],
            provinceAliases.TryGetValue(g.Key, out var a) ? a : []);
    })
    .OrderBy(p => p.Code).ToList();

var oldDistricts = legacyRows
    .GroupBy(r => ParseCode(r["districtCode"]))
    .Select(g =>
    {
        var r = g.First();
        return new OldDistrict(g.Key, ParseCode(r["provinceCode"]), r["districtType"], r["district"],
            StripType(r["district"], r["districtType"]));
    })
    .OrderBy(d => d.Code).ToList();

// Huyện đảo không có cấp xã: tạo một "phường" đại diện, mã âm = −mã huyện.
static int OldWardKey(Dictionary<string, string> r) =>
    r["wardCode"].Length > 0 ? ParseCode(r["wardCode"]) : -ParseCode(r["districtCode"]);

// ---- 2. Ánh xạ cũ → mới
var targets = Csv.Read(RawFile("convert_legacy_2025_with_location_and_default_ward.csv"))
    .GroupBy(OldWardKey)
    .ToDictionary(g => g.Key, g =>
    {
        var rows = g.ToList();
        return (IReadOnlyList<WardTarget>)rows
            .Select(r => new WardTarget(ParseCode(r["newWardCode"]),
                rows.Count == 1 || r["isDefaultNewWard"] == "True"))
            .ToList();
    });

var oldWards = legacyRows.Select(r =>
{
    var key = OldWardKey(r);
    var isIsland = key < 0;
    var type = isIsland ? "" : r["wardType"];
    var full = isIsland ? r["district"] : r["ward"];
    var name = isIsland ? StripType(r["district"], r["districtType"]) : StripType(r["ward"], type);
    return new OldWard(key, ParseCode(r["districtCode"]), ParseCode(r["provinceCode"]), type, full, name,
        ParseDouble(isIsland ? r["districtLat"] : r["wardLat"]), ParseDouble(isIsland ? r["districtLon"] : r["wardLon"]),
        targets.TryGetValue(key, out var t) ? t : throw new InvalidDataException($"Không có ánh xạ cho phường cũ {key} ({full})"));
}).ToList();

// ---- 3. Danh mục mới: tọa độ từ vietnamadminunits, tên hiện hành từ vietnamese-provinces-database
var newRows = Csv.Read(RawFile("2025_34-province-3221-ward_with_location.csv")).ToList();
using var vpdDoc = JsonDocument.Parse(File.ReadAllBytes(RawFile($"vpd_{VpdVersion}.json")));
var vpdProvinces = new Dictionary<int, (string Full, string Name)>();
var vpdWards = new Dictionary<int, (string Full, string Name, string Type)>();
foreach (var p in vpdDoc.RootElement.EnumerateArray())
{
    vpdProvinces[int.Parse(p.GetProperty("Code").GetString()!)] =
        (p.GetProperty("FullName").GetString()!, p.GetProperty("Name").GetString()!);
    foreach (var w in p.GetProperty("Wards").EnumerateArray())
    {
        vpdWards[int.Parse(w.GetProperty("Code").GetString()!)] = (
            w.GetProperty("FullName").GetString()!, w.GetProperty("Name").GetString()!,
            w.GetProperty("AdministrativeUnitShortName").GetString()!);
    }
}

var renamed = 0;
var newWards = newRows.Select(r =>
{
    var code = ParseCode(r["wardCode"]);
    var (full, name, type) = vpdWards.TryGetValue(code, out var v)
        ? v
        : throw new InvalidDataException($"Phường mới {code} ({r["ward"]}) không có trong {VpdVersion}");
    if (full != r["ward"]) renamed++;
    return new NewWard(code, ParseCode(r["provinceCode"]), type, full, name,
        ParseDouble(r["wardLat"]), ParseDouble(r["wardLon"]));
}).ToList();

var newProvinces = newRows
    .Select(r => ParseCode(r["provinceCode"])).Distinct()
    .Select(c => new NewProvince(c, vpdProvinces[c].Full, vpdProvinces[c].Name))
    .OrderBy(p => p.Code).ToList();

// ---- 4. Kiểm tra toàn vẹn
var newCodes = newWards.Select(w => w.Code).ToHashSet();
var missing = oldWards.SelectMany(w => w.Targets).Count(t => !newCodes.Contains(t.NewWardCode));
if (missing > 0) throw new InvalidDataException($"{missing} ánh xạ trỏ tới phường mới không tồn tại");
var noDefault = oldWards.Count(w => w.Targets.Count(t => t.IsDefault) != 1);
if (noDefault > 0) throw new InvalidDataException($"{noDefault} phường cũ không có đúng 1 phường mặc định");

var index = new AddressIndex(
    DatasetVersion: $"vau-2025.10+vpd-{VpdVersion}",
    BuiltAt: DateTimeOffset.UtcNow,
    Sources:
    [
        "https://github.com/tranngocminhhieu/vietnamadminunits (MIT)",
        $"https://github.com/thanglequoc/vietnamese-provinces-database {VpdVersion} (MIT)",
    ],
    oldProvinces, oldDistricts, oldWards, newProvinces, newWards);

IndexStore.Save(index, outPath);

// ---- 5. Ranh giới phường mới (cho phường bị chia)
var polygonsPath = Path.Combine(Path.GetDirectoryName(outPath)!, "wards.wkb.bin");
var gisZip = RawFile($"vpd_{VpdVersion}_json.zip");
var polygonInfo = "bỏ qua (không có " + Path.GetFileName(gisZip) + ")";
if (File.Exists(gisZip))
{
    var polygons = WardPolygons.ReadFromZip(gisZip);
    var noPolygon = newCodes.Except(polygons.Select(p => p.Code)).Count();
    if (noPolygon > 0) throw new InvalidDataException($"{noPolygon} phường mới không có ranh giới");
    VnAddr.Core.Geo.WardPolygonStore.Save(polygons, polygonsPath);
    polygonInfo = $"{Path.GetFullPath(polygonsPath)} ({new FileInfo(polygonsPath).Length / 1e6:F1} MB, {polygons.Count} phường, tolerance {WardPolygons.Tolerance}°)";
}

Console.WriteLine($"""
    Index: {Path.GetFullPath(outPath)} ({new FileInfo(outPath).Length / 1024.0:F0} KB), version {index.DatasetVersion}
    Cũ:  {oldProvinces.Count} tỉnh, {oldDistricts.Count} quận/huyện, {oldWards.Count} phường/xã ({oldWards.Count(w => w.Code < 0)} huyện đảo)
    Mới: {newProvinces.Count} tỉnh, {newWards.Count} phường/xã ({renamed} tên cập nhật theo {VpdVersion})
    Phường cũ bị chia: {oldWards.Count(w => w.Targets.Count > 1)}
    Ranh giới: {polygonInfo}
    """);
