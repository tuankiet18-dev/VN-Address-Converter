using VnAddr.Core.Model;

namespace VnAddr.Core.Tests;

/// <summary>Index nhỏ dựng tay: đủ các tình huống khó mà không phụ thuộc dữ liệu tải về.</summary>
internal static class TestIndex
{
    // Mã mới
    public const int ChoQuan = 27301, BenThanh = 26743, SaiGon = 26734, TayThanh = 1001, TanSonNhi = 1002;
    public const int XaKhanhVan = 2001, XaKhanhVanNew = 3001, BinhGiaNew = 3002, QuangTrungNew = 3003;

    public static AddressIndex Build() => new(
        "test", DateTimeOffset.UnixEpoch, [],
        OldProvinces:
        [
            new(79, "Thành phố Hồ Chí Minh", "Hồ Chí Minh", ["hcm", "sài gòn"]),
            new(37, "Tỉnh Ninh Bình", "Ninh Bình", []),
            new(20, "Tỉnh Lạng Sơn", "Lạng Sơn", []),
        ],
        OldDistricts:
        [
            new(774, 79, "Quận", "Quận 5", "5"),
            new(760, 79, "Quận", "Quận 1", "1"),
            new(767, 79, "Quận", "Quận Tân Phú", "Tân Phú"),
            new(373, 37, "Huyện", "Huyện Yên Khánh", "Yên Khánh"),
            new(180, 20, "Huyện", "Huyện Bình Gia", "Bình Gia"),
        ],
        OldWards:
        [
            new(27307, 774, 79, "Phường", "Phường 2", "2", 0, 0, [new(ChoQuan, true)]),
            new(26740, 760, 79, "Phường", "Phường Bến Nghé", "Bến Nghé", 0, 0, [new(SaiGon, true)]),
            new(26743, 760, 79, "Phường", "Phường Bến Thành", "Bến Thành", 0, 0, [new(BenThanh, true)]),
            // phường bị chia
            new(27000, 767, 79, "Phường", "Phường Tây Thạnh", "Tây Thạnh", 0, 0, [new(TayThanh, true), new(TanSonNhi, false)]),
            new(14000, 373, 37, "Xã", "Xã Khánh Vân", "Khánh Vân", 0, 0, [new(XaKhanhVanNew, true)]),
            new(6112, 180, 20, "Thị trấn", "Thị trấn Bình Gia", "Bình Gia", 0, 0, [new(BinhGiaNew, true)]),
            new(6088, 180, 20, "Xã", "Xã Quang Trung", "Quang Trung", 0, 0, [new(QuangTrungNew, true)]),
        ],
        NewProvinces:
        [
            new(79, "Thành phố Hồ Chí Minh", "Hồ Chí Minh"),
            new(37, "Tỉnh Ninh Bình", "Ninh Bình"),
            new(20, "Tỉnh Lạng Sơn", "Lạng Sơn"),
        ],
        NewWards:
        [
            new(ChoQuan, 79, "Phường", "Phường Chợ Quán", "Chợ Quán", 0, 0),
            new(SaiGon, 79, "Phường", "Phường Sài Gòn", "Sài Gòn", 0, 0),
            new(BenThanh, 79, "Phường", "Phường Bến Thành", "Bến Thành", 0, 0),
            new(TayThanh, 79, "Phường", "Phường Tây Thạnh", "Tây Thạnh", 0, 0),
            new(TanSonNhi, 79, "Phường", "Phường Tân Sơn Nhì", "Tân Sơn Nhì", 0, 0),
            new(XaKhanhVanNew, 37, "Xã", "Xã Yên Khánh", "Yên Khánh", 0, 0),
            new(BinhGiaNew, 20, "Xã", "Xã Bình Gia", "Bình Gia", 0, 0),
            new(QuangTrungNew, 20, "Xã", "Xã Thiện Thuật", "Thiện Thuật", 0, 0),
        ]);
}
