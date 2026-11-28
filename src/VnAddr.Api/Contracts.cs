using VnAddr.Core.Conversion;

namespace VnAddr.Api;

public sealed class ApiOptions
{
    /// <summary>Thư mục chứa index.json.gz và wards.wkb.bin; mặc định &lt;app&gt;/data (đóng gói cùng Lambda).</summary>
    public string? DataDir { get; set; }

    /// <summary>Bật geocode cho phường bị chia (cần quyền geo-places:Geocode).</summary>
    public bool GeocodingEnabled { get; set; }

    /// <summary>Geocode không có ở ap-southeast-1 (spike S1).</summary>
    public string GeoRegion { get; set; } = "ap-northeast-1";

    public int MaxAddressLength { get; set; } = 300;
    public int MaxBatchSize { get; set; } = 100;
    public int GeocodeConcurrency { get; set; } = 4;
}

public sealed record ConvertRequest(string? Address);

public sealed record BatchConvertRequest(IReadOnlyList<string>? Addresses);

public sealed record BatchConvertResponse(IReadOnlyList<ConvertResult> Results);

public sealed record HealthResponse(string Status, string DatasetVersion, bool GeocodingEnabled);
