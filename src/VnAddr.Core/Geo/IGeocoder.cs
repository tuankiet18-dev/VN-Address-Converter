namespace VnAddr.Core.Geo;

/// <param name="PlaceType">VD "PointAddress", "InterpolatedAddress", "Street", "District", "PointOfInterest".</param>
/// <param name="Score">Độ khớp tổng thể do geocoder trả về (0–1).</param>
/// <param name="Province">Tỉnh/thành theo geocoder (Amazon Location: SubRegion).</param>
/// <param name="District">Quận/huyện theo geocoder (Amazon Location: Locality, vẫn theo địa giới CŨ).</param>
/// <param name="Ward">Phường/xã theo geocoder (Amazon Location: District, vẫn theo địa giới CŨ).</param>
public sealed record GeocodeResult(
    double Lat, double Lon, string PlaceType, double Score,
    string? Label, string? Province, string? District, string? Ward = null);

public interface IGeocoder
{
    Task<GeocodeResult?> GeocodeAsync(string query, CancellationToken cancellationToken = default);
}
