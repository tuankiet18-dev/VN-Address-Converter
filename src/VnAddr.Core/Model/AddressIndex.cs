namespace VnAddr.Core.Model;

/// <summary>
/// Toàn bộ dữ liệu tra cứu: danh mục cũ (63 tỉnh, có cấp huyện), danh mục mới (34 tỉnh) và ánh xạ phường cũ → mới.
/// Được sinh bởi VnAddr.IndexBuilder và nạp toàn bộ vào RAM.
/// </summary>
public sealed record AddressIndex(
    string DatasetVersion,
    DateTimeOffset BuiltAt,
    IReadOnlyList<string> Sources,
    IReadOnlyList<OldProvince> OldProvinces,
    IReadOnlyList<OldDistrict> OldDistricts,
    IReadOnlyList<OldWard> OldWards,
    IReadOnlyList<NewProvince> NewProvinces,
    IReadOnlyList<NewWard> NewWards);

/// <param name="Name">Tên không có loại đơn vị, VD "Hồ Chí Minh".</param>
/// <param name="Aliases">Cách viết khác người dùng hay dùng, VD "hcm", "sài gòn".</param>
public sealed record OldProvince(int Code, string FullName, string Name, IReadOnlyList<string> Aliases);

/// <param name="Type">"Quận", "Huyện", "Thị xã", "Thành phố".</param>
public sealed record OldDistrict(int Code, int ProvinceCode, string Type, string FullName, string Name);

/// <param name="Type">"Phường", "Xã", "Thị trấn" hoặc rỗng (huyện đảo không có cấp xã).</param>
/// <param name="Targets">Phường mới mà phường cũ được sáp nhập vào; nhiều hơn 1 nghĩa là phường bị chia.</param>
public sealed record OldWard(
    int Code, int DistrictCode, int ProvinceCode,
    string Type, string FullName, string Name,
    double Lat, double Lon,
    IReadOnlyList<WardTarget> Targets);

/// <param name="IsDefault">Phường mới có tâm gần tâm phường cũ nhất (cách baseline chọn khi phường bị chia).</param>
public sealed record WardTarget(int NewWardCode, bool IsDefault);

public sealed record NewProvince(int Code, string FullName, string Name);

public sealed record NewWard(int Code, int ProvinceCode, string Type, string FullName, string Name, double Lat, double Lon);
