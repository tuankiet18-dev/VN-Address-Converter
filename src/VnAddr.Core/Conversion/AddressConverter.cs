using VnAddr.Core.Geo;
using VnAddr.Core.Matching;
using VnAddr.Core.Model;

namespace VnAddr.Core.Conversion;

public enum ConvertStatus { Resolved, NeedsReview, Unresolved }

public sealed record OldAddress(
    string? Street, string Ward, int WardCode, string District, string Province);

public sealed record NewAddress(
    string? Street, string Ward, int WardCode, string Province, int ProvinceCode, string Formatted);

/// <param name="MatchConfidence">Độ tin cậy của bước khớp phường cũ (chưa tính phường bị chia).</param>
/// <param name="Split">Kết quả giải quyết phường bị chia; null nếu phường không bị chia hoặc chưa chạy.</param>
public sealed record ConvertTrace(
    string Tier, double WardSim, double? DistrictSim, double? ProvinceSim,
    bool SplitWard, bool LlmUsed, double MatchConfidence, SplitTrace? Split = null);

public sealed record SplitTrace(SplitOutcome Outcome, string? GeocodePlaceType, string? GeocodeLabel, double? Lat, double? Lon);

public sealed record ConvertResult(
    string Input,
    ConvertStatus Status,
    OldAddress? Parsed,
    NewAddress? Result,
    double Confidence,
    IReadOnlyList<NewAddress> Alternatives,
    ConvertTrace? Trace,
    string DatasetVersion);

/// <summary>Chuyển địa chỉ cũ (63 tỉnh) → mới (34 tỉnh).</summary>
public sealed class AddressConverter
{
    /// <summary>Dưới ngưỡng này kết quả được đánh dấu cần kiểm tra lại.</summary>
    public const double ReviewThreshold = 0.8;

    private readonly AddressIndex _index;
    private readonly LegacyAddressMatcher _matcher;
    private readonly Dictionary<int, OldDistrict> _oldDistricts;
    private readonly Dictionary<int, OldWard> _oldWardsByCode;
    private readonly Dictionary<int, OldProvince> _oldProvinces;
    private readonly Dictionary<int, NewWard> _newWards;
    private readonly Dictionary<int, NewProvince> _newProvinces;
    private readonly SplitWardResolver? _splitResolver;

    /// <param name="splitResolver">Không truyền thì phường bị chia trả về phường mặc định + needsReview.</param>
    public AddressConverter(AddressIndex index, SplitWardResolver? splitResolver = null)
    {
        _index = index;
        _splitResolver = splitResolver;
        _matcher = new LegacyAddressMatcher(index);
        _oldDistricts = index.OldDistricts.ToDictionary(d => d.Code);
        _oldWardsByCode = index.OldWards.ToDictionary(w => w.Code);
        _oldProvinces = index.OldProvinces.ToDictionary(p => p.Code);
        _newWards = index.NewWards.ToDictionary(w => w.Code);
        _newProvinces = index.NewProvinces.ToDictionary(p => p.Code);
    }

    public string DatasetVersion => _index.DatasetVersion;

    /// <summary>Có giải quyết phường bị chia bằng geocode hay không.</summary>
    public bool SplitResolutionEnabled => _splitResolver is not null;

    public ConvertResult Convert(string input)
    {
        // Vị trí token tính trên chuỗi NFC, nên chuẩn hóa trước để cắt phần đường cho đúng.
        input = input.Normalize(System.Text.NormalizationForm.FormC);
        var match = _matcher.Match(input);
        var best = match.Best;
        if (best is null)
        {
            return new ConvertResult(input, ConvertStatus.Unresolved, null, null, 0, [], null, _index.DatasetVersion);
        }

        var street = ExtractStreet(input, best.StreetEnd);
        var oldWard = best.Ward;
        var parsed = new OldAddress(
            street, oldWard.FullName, oldWard.Code,
            _oldDistricts[oldWard.DistrictCode].FullName,
            _oldProvinces[oldWard.ProvinceCode].FullName);

        var targets = oldWard.Targets
            .OrderByDescending(t => t.IsDefault)
            .Select(t => ToNewAddress(street, _newWards[t.NewWardCode]))
            .ToList();
        var split = targets.Count > 1;

        var matchConfidence = Confidence(best, match.Candidates);
        var confidence = split ? Math.Min(matchConfidence, 0.5) : matchConfidence;

        // Ứng viên khác (phường cũ khác) cũng được đưa vào lựa chọn thay thế khi kết quả chưa chắc chắn
        var alternatives = targets.Skip(1).ToList();
        if (confidence < ReviewThreshold)
        {
            alternatives.AddRange(match.Candidates.Skip(1).Take(2)
                .SelectMany(c => c.Ward.Targets.Where(t => t.IsDefault || c.Ward.Targets.Count == 1))
                .Select(t => ToNewAddress(street, _newWards[t.NewWardCode]))
                .Where(a => a.WardCode != targets[0].WardCode));
        }

        var tier = best.WardSim == 1 && (best.DistrictSim is null or 1) && best.ProvinceSim == 1 ? "exact" : "fuzzy";
        return new ConvertResult(
            input,
            confidence >= ReviewThreshold ? ConvertStatus.Resolved : ConvertStatus.NeedsReview,
            parsed,
            targets[0],
            Math.Round(confidence, 3),
            alternatives.DistinctBy(a => a.WardCode).ToList(),
            new ConvertTrace(tier, best.WardSim, best.DistrictSim, best.ProvinceSim, split, false, Math.Round(matchConfidence, 3)),
            _index.DatasetVersion);
    }

    /// <summary>
    /// Như <see cref="Convert"/>, thêm bước geocode cho phường bị chia (nếu có <see cref="SplitWardResolver"/>).
    /// </summary>
    public async Task<ConvertResult> ConvertAsync(string input, CancellationToken cancellationToken = default)
    {
        var r = Convert(input);
        if (_splitResolver is null || r.Trace is not { SplitWard: true } trace || r.Parsed is null) return r;

        var oldWard = _oldWardsByCode[r.Parsed.WardCode];
        var district = _oldDistricts[oldWard.DistrictCode];
        var province = _oldProvinces[oldWard.ProvinceCode];
        var res = await _splitResolver.ResolveAsync(
            r.Parsed.Street, oldWard.FullName, oldWard.Name, district.FullName, district.Name, province.FullName, province.Name,
            oldWard.Targets.Select(t => t.NewWardCode).ToList(), cancellationToken);

        var splitTrace = new SplitTrace(res.Outcome, res.Geocode?.PlaceType, res.Geocode?.Label, res.Geocode?.Lat, res.Geocode?.Lon);
        if (res.WardCode is not { } chosen)
        {
            return r with { Trace = trace with { Split = splitTrace } };
        }

        var all = oldWard.Targets.Select(t => ToNewAddress(r.Parsed.Street, _newWards[t.NewWardCode])).ToList();
        var confidence = Math.Round(Math.Min(trace.MatchConfidence, res.Confidence), 3);
        return r with
        {
            Status = confidence >= ReviewThreshold ? ConvertStatus.Resolved : ConvertStatus.NeedsReview,
            Result = all.Single(a => a.WardCode == chosen),
            Alternatives = all.Where(a => a.WardCode != chosen).ToList(),
            Confidence = confidence,
            Trace = trace with { Split = splitTrace },
        };
    }

    /// <summary>
    /// Heuristic, sẽ hiệu chỉnh bằng bộ test: tích của độ khớp từng cấp và khoảng cách với ứng viên thứ 2.
    /// </summary>
    private static double Confidence(MatchCandidate best, IReadOnlyList<MatchCandidate> candidates)
    {
        var district = best.DistrictSim ?? (best.WardNameUniqueInProvince ? 0.95 : 0.5);
        var province = best.ProvinceSim ?? 0.6;
        var conf = best.WardSim * (0.6 + 0.4 * district) * (0.7 + 0.3 * province);
        if (best.TypeMismatch) conf *= 0.5;

        var second = candidates.Skip(1).FirstOrDefault();
        if (second is not null)
        {
            var margin = best.Score - second.Score;
            if (margin < 0.15) conf *= 0.6;
            else if (margin < 0.4) conf *= 0.85;
        }
        return Math.Clamp(conf, 0, 1);
    }

    private NewAddress ToNewAddress(string? street, NewWard ward)
    {
        var province = _newProvinces[ward.ProvinceCode];
        var formatted = string.Join(", ", new[] { street, ward.FullName, province.FullName }.Where(s => !string.IsNullOrEmpty(s)));
        return new NewAddress(street, ward.FullName, ward.Code, province.FullName, province.Code, formatted);
    }

    private static string? ExtractStreet(string input, int end)
    {
        var s = input[..Math.Min(end, input.Length)].Trim().TrimEnd(',', '.', '-', ';', ' ').Trim();
        return s.Length == 0 ? null : s;
    }
}
