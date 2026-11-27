using VnAddr.Core.Model;
using VnAddr.Core.Text;

namespace VnAddr.Core.Matching;

/// <param name="WardSim">Độ tương đồng tên phường (0–1).</param>
/// <param name="DistrictSim">Độ tương đồng tên quận/huyện; null nếu địa chỉ không nhắc tới quận/huyện của phường này.</param>
/// <param name="ProvinceSim">Độ tương đồng tên tỉnh; null nếu không tìm thấy tỉnh trong địa chỉ.</param>
/// <param name="StreetEnd">Vị trí (trong chuỗi gốc) kết thúc phần số nhà/đường.</param>
public sealed record MatchCandidate(
    OldWard Ward,
    double Score,
    double WardSim,
    double? DistrictSim,
    double? ProvinceSim,
    bool WardNameUniqueInProvince,
    int StreetEnd,
    bool TypeMismatch);

public sealed record MatchResult(IReadOnlyList<Token> Tokens, IReadOnlyList<MatchCandidate> Candidates)
{
    public MatchCandidate? Best => Candidates.Count > 0 ? Candidates[0] : null;
}

/// <summary>
/// Tách và khớp địa chỉ theo hệ thống CŨ (63 tỉnh, có cấp huyện) với danh mục phường cũ.
/// Tầng 1 + 2 của thiết kế: không gọi mạng, không dùng LLM.
/// </summary>
public sealed class LegacyAddressMatcher
{
    private const double ProvinceThreshold = 0.85;
    private const double MentionThreshold = 0.9;
    private const int MaxProvinceCandidates = 4;
    private const int MaxCandidates = 5;

    private static readonly HashSet<string> TypeWords =
        ["phuong", "xa", "thi", "tran", "quan", "huyen", "thanh", "pho", "tinh"];

    private readonly List<ProvinceEntry> _provinces;

    public LegacyAddressMatcher(AddressIndex index)
    {
        var districts = index.OldDistricts.ToDictionary(d => d.Code, d => new DistrictEntry(d));
        _provinces = index.OldProvinces.Select(p =>
        {
            var forms = new[] { p.Name, p.FullName }.Concat(p.Aliases)
                .Select(f => new NameForm(f))
                .Where(f => f.Tokens.Length > 0)
                .GroupBy(f => f.Joined).Select(g => g.First())
                .ToArray();
            var wards = index.OldWards.Where(w => w.ProvinceCode == p.Code).ToList();
            var nameCounts = wards.GroupBy(w => VnText.Fold(w.FullName)).ToDictionary(g => g.Key, g => g.Count());
            var wardEntries = wards
                .Select(w => new WardEntry(w, districts[w.DistrictCode], nameCounts[VnText.Fold(w.FullName)] == 1))
                .ToList();
            var provinceDistricts = wardEntries.Select(w => w.District).Distinct().ToList();
            return new ProvinceEntry(p, forms, wardEntries, provinceDistricts);
        }).ToList();
    }

    public MatchResult Match(string input)
    {
        var tokens = Tokenizer.Tokenize(input);
        var windows = new TokenWindows(tokens);
        var candidates = new Dictionary<int, MatchCandidate>();

        foreach (var (province, pw) in FindProvinces(windows))
        {
            var hi = pw?.Start ?? tokens.Count;
            MatchInProvince(windows, province, pw, hi, candidates);
        }

        var ranked = candidates.Values
            .OrderByDescending(c => c.Score)
            .Take(MaxCandidates)
            .ToList();
        return new MatchResult(tokens, ranked);
    }

    private IEnumerable<(ProvinceEntry Province, WindowMatch? Window)> FindProvinces(TokenWindows windows)
    {
        var tokens = windows.Tokens;
        var hits = new List<(ProvinceEntry, WindowMatch)>();
        foreach (var p in _provinces)
        {
            WindowMatch? best = null;
            foreach (var form in p.Forms)
            {
                foreach (var w in WindowSearch.Find(form, windows, 0, tokens.Count, Math.Max(ProvinceThreshold, form.Threshold)))
                {
                    if (best is null || w.Sim > best.Value.Sim || (w.Sim == best.Value.Sim && w.End > best.Value.End))
                        best = w;
                }
            }
            if (best is not null) hits.Add((p, best.Value));
        }

        if (hits.Count == 0)
            return _provinces.Select(p => (p, (WindowMatch?)null));

        return hits
            .OrderByDescending(h => h.Item2.Sim)
            .ThenByDescending(h => h.Item2.End)
            .Take(MaxProvinceCandidates)
            .Select(h => (h.Item1, (WindowMatch?)h.Item2));
    }

    private static void MatchInProvince(
        TokenWindows windows, ProvinceEntry province, WindowMatch? pw, int hi,
        Dictionary<int, MatchCandidate> candidates)
    {
        var tokens = windows.Tokens;
        // Quận/huyện được nhắc tới trong phần trước tên tỉnh
        var districtHits = new Dictionary<int, List<(WindowMatch W, int TypeLen)>>();
        foreach (var d in province.Districts)
        {
            var list = new List<(WindowMatch, int)>();
            foreach (var w in WindowSearch.Find(d.Form, windows, 0, hi))
            {
                var typeLen = WindowSearch.TypePrefixLength(tokens, w.Start, d.TypeTokens);
                if (d.Form.IsNumeric && typeLen == 0) continue;
                // "thị trấn Bình Gia": tên đứng sau loại cấp xã là tên phường/xã, không phải huyện Bình Gia
                if (typeLen == 0 && PrecededByWardLevelType(tokens, w.Start)) continue;
                list.Add((w, typeLen));
            }
            if (list.Count > 0) districtHits[d.District.Code] = list;
        }

        foreach (var ward in province.Wards)
        {
            MatchCandidate? best = null;
            foreach (var ww in WindowSearch.Find(ward.Form, windows, 0, hi))
            {
                var wType = WindowSearch.TypePrefixLength(tokens, ww.Start, ward.TypeTokens);
                if (ward.Form.IsNumeric && wType == 0) continue;
                // Tên đứng sau "huyện", "quận"…: đây là tên quận/huyện chứ không phải tên phường
                // ("thị xã X": chữ "xã" ở đây không phải loại của phường)
                var typeMismatch = (wType == 0 || ward.Ward.Type == "Xã") && PrecededByHigherLevelType(tokens, ww.Start);

                // Quận/huyện của chính phường này, nằm sau tên phường
                (WindowMatch W, int TypeLen)? own = null;
                if (districtHits.TryGetValue(ward.District.District.Code, out var ownHits))
                {
                    foreach (var h in ownHits.Where(h => h.W.Start >= ww.End))
                    {
                        if (own is null || h.W.Sim > own.Value.W.Sim) own = h;
                    }
                }

                // Quận/huyện KHÁC được nhắc rõ sau tên phường → nhiều khả năng sai phường
                var otherSim = districtHits
                    .Where(kv => kv.Key != ward.District.District.Code)
                    .SelectMany(kv => kv.Value)
                    .Where(h => h.W.Start >= ww.End && h.W.Sim >= MentionThreshold)
                    .Select(h => h.W.Sim)
                    .DefaultIfEmpty(0)
                    .Max();

                var score = 2.0 * ww.Sim + 0.5 * (pw?.Sim ?? 0);
                if (wType > 0) score += 0.15;
                if (ww.AccentExact) score += 0.05;

                int gapEnd;
                if (own is { } o)
                {
                    score += 1.0 * o.W.Sim;
                    if (o.TypeLen > 0) score += 0.1;
                    if (o.W.AccentExact) score += 0.03;
                    gapEnd = o.W.Start - o.TypeLen;
                }
                else
                {
                    gapEnd = hi;
                }
                if (CountContentTokens(tokens, ww.End, gapEnd) == 0) score += 0.3;
                if (otherSim > 0 && (own is null || own.Value.W.Sim < otherSim)) score -= 1.0;
                if (typeMismatch) score -= 0.8;

                var streetEnd = tokens[ww.Start - wType].Start;
                var candidate = new MatchCandidate(
                    ward.Ward, score, ww.Sim, own?.W.Sim, pw?.Sim, ward.UniqueInProvince, streetEnd, typeMismatch);
                if (best is null || candidate.Score > best.Score) best = candidate;
            }

            if (best is not null &&
                (!candidates.TryGetValue(ward.Ward.Code, out var existing) || best.Score > existing.Score))
            {
                candidates[ward.Ward.Code] = best;
            }
        }
    }

    private static readonly string[][] HigherLevelTypes =
        [["thi", "xa"], ["thanh", "pho"], ["quan"], ["huyen"], ["tinh"]];

    private static bool PrecededByHigherLevelType(IReadOnlyList<Token> tokens, int start) =>
        HigherLevelTypes.Any(t => WindowSearch.TypePrefixLength(tokens, start, t) > 0);

    private static bool PrecededByWardLevelType(IReadOnlyList<Token> tokens, int start) =>
        WindowSearch.TypePrefixLength(tokens, start, ["thi", "xa"]) == 0 && // "thị xã" là cấp huyện
        (WindowSearch.TypePrefixLength(tokens, start, ["thi", "tran"]) > 0 ||
         WindowSearch.TypePrefixLength(tokens, start, ["phuong"]) > 0 ||
         WindowSearch.TypePrefixLength(tokens, start, ["xa"]) > 0);

    private static int CountContentTokens(IReadOnlyList<Token> tokens, int from, int to)
    {
        var count = 0;
        for (var i = from; i < to && i < tokens.Count; i++)
        {
            if (!TypeWords.Contains(tokens[i].Fold)) count++;
        }
        return count;
    }

    private static string[] TypeTokens(string type) =>
        Tokenizer.Tokenize(type).Select(t => t.Fold).ToArray();

    private sealed class DistrictEntry(OldDistrict district)
    {
        public OldDistrict District { get; } = district;
        public NameForm Form { get; } = new(district.Name);
        public string[] TypeTokens { get; } = LegacyAddressMatcher.TypeTokens(district.Type);
    }

    private sealed class WardEntry(OldWard ward, DistrictEntry district, bool uniqueInProvince)
    {
        public OldWard Ward { get; } = ward;
        public DistrictEntry District { get; } = district;
        public bool UniqueInProvince { get; } = uniqueInProvince;
        public NameForm Form { get; } = new(ward.Name);
        public string[] TypeTokens { get; } = LegacyAddressMatcher.TypeTokens(ward.Type);
    }

    private sealed record ProvinceEntry(
        OldProvince Province, NameForm[] Forms, List<WardEntry> Wards, List<DistrictEntry> Districts);
}
