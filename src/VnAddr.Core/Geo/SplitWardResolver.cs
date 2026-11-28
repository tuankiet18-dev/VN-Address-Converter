using VnAddr.Core.Text;

namespace VnAddr.Core.Geo;

public enum SplitOutcome
{
    /// <summary>Điểm geocode nằm trong một phường mới ứng viên.</summary>
    Inside,
    /// <summary>Điểm nằm trong một phường ứng viên nhưng sát ranh giới với phường ứng viên khác: cần kiểm tra lại.</summary>
    NearBoundary,
    /// <summary>Điểm nằm ngay ngoài (≤ <see cref="SplitWardResolver.MaxSnapMeters"/>) một phường ứng viên.</summary>
    Snapped,
    SkippedNoStreet,
    NoResult,
    Imprecise,
    WrongArea,
    OutsideCandidates,
}

public sealed record SplitResolution(SplitOutcome Outcome, int? WardCode, double Confidence, GeocodeResult? Geocode);

/// <summary>
/// Phường cũ bị chia thành nhiều phường mới: geocode địa chỉ (số nhà + đường) rồi xem điểm rơi vào phường mới nào.
/// Kết quả geocode luôn được kiểm tra lại (spike S1: có ca lệch hơn 1.000 km).
/// </summary>
public sealed class SplitWardResolver(WardLocator locator, IGeocoder geocoder)
{
    public const double MaxSnapMeters = 150;

    /// <summary>Điểm cách phường ứng viên khác dưới mức này (đường ranh giới) → không đủ chắc chắn.</summary>
    public const double BoundaryMeters = 40;

    private static readonly Dictionary<string, double> PlaceTypeConfidence = new()
    {
        ["PointAddress"] = 0.95,
        ["InterpolatedAddress"] = 0.9,
        // Tâm của cả con đường: đường dài có thể đi qua nhiều phường mới
        ["Street"] = 0.7,
    };

    public async Task<SplitResolution> ResolveAsync(
        string? street, string oldWardFullName, string oldWardName, string oldDistrictFullName, string oldDistrictName,
        string oldProvinceFullName, string oldProvinceName,
        IReadOnlyCollection<int> candidateWardCodes, CancellationToken cancellationToken = default)
    {
        // Cần tên đường (có chữ), số nhà không thôi thì geocode chỉ ra tâm phường cũ, không giúp gì
        if (!HasStreetName(street))
            return new SplitResolution(SplitOutcome.SkippedNoStreet, null, 0, null);

        var query = $"{street}, {oldWardFullName}, {oldDistrictFullName}, {oldProvinceFullName}";
        var geo = await geocoder.GeocodeAsync(query, cancellationToken);
        if (geo is null) return new SplitResolution(SplitOutcome.NoResult, null, 0, null);

        if (!PlaceTypeConfidence.TryGetValue(geo.PlaceType, out var confidence))
            return new SplitResolution(SplitOutcome.Imprecise, null, 0, geo);

        if (!SameArea(geo.District, oldDistrictName) && !SameArea(geo.Province, oldProvinceName))
            return new SplitResolution(SplitOutcome.WrongArea, null, 0, geo);
        if (geo.District is not null && !SameArea(geo.District, oldDistrictName))
            return new SplitResolution(SplitOutcome.WrongArea, null, 0, geo);
        // Geocoder trả địa chỉ ở phường cũ khác (VD "Đường Thanh Liệt" → "Đường Tựu Liệt, Xã Tam Hiệp")
        if (geo.Ward is not null && !SameArea(geo.Ward, oldWardName))
            return new SplitResolution(SplitOutcome.WrongArea, null, 0, geo);

        var inside = locator.Locate(geo.Lat, geo.Lon);
        if (inside is { } code && candidateWardCodes.Contains(code))
        {
            var nearOther = candidateWardCodes.Where(c => c != code)
                .Any(c => locator.DistanceMeters(c, geo.Lat, geo.Lon) < BoundaryMeters);
            return nearOther
                ? new SplitResolution(SplitOutcome.NearBoundary, code, Math.Min(confidence, 0.6), geo)
                : new SplitResolution(SplitOutcome.Inside, code, confidence, geo);
        }

        var nearest = candidateWardCodes
            .Select(c => (Code: c, Meters: locator.DistanceMeters(c, geo.Lat, geo.Lon)))
            .MinBy(x => x.Meters);
        if (nearest.Meters <= MaxSnapMeters)
            return new SplitResolution(SplitOutcome.Snapped, nearest.Code, confidence * 0.85, geo);

        return new SplitResolution(SplitOutcome.OutsideCandidates, null, 0, geo);
    }

    // Từ chung không phải tên đường: "Số 5", "Tổ 3", "Nhà 12", "Ngõ 4"…
    private static readonly HashSet<string> GenericStreetWords =
        ["so", "nha", "to", "lo", "can", "ho", "kiot", "ngo", "ngach", "hem", "kiet", "duong", "pho", "ap", "khu", "xom"];

    internal static bool HasStreetName(string? street) =>
        street is not null &&
        Tokenizer.Tokenize(street).Any(t => t.Fold.Any(char.IsLetter) && !GenericStreetWords.Contains(t.Fold));

    /// <summary>"Quận Ba Đình" ~ "Ba Đình", "Thành phố Hồ Chí Minh" ~ "Hồ Chí Minh".</summary>
    private static bool SameArea(string? geocoderName, string expectedName)
    {
        if (string.IsNullOrWhiteSpace(geocoderName)) return false;
        // So theo từ trọn vẹn: "Quận 15" không được khớp "5"
        var a = $" {VnText.Fold(geocoderName)} ";
        var b = $" {VnText.Fold(expectedName)} ";
        return a.Contains(b, StringComparison.Ordinal) || b.Contains(a, StringComparison.Ordinal);
    }
}
