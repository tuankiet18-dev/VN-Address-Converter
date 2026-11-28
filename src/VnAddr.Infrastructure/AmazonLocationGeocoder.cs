using Amazon;
using Amazon.GeoPlaces;
using Amazon.GeoPlaces.Model;
using VnAddr.Core.Geo;

namespace VnAddr.Infrastructure;

/// <summary>
/// Geocode bằng Amazon Location Service (geo-places v2).
/// Spike S1: API Geocode KHÔNG có ở ap-southeast-1 → mặc định gọi ap-northeast-1 (Tokyo).
/// <para>
/// <paramref name="intendedUse"/>: "SingleUse" (mặc định, rẻ hơn) không được lưu kết quả;
/// muốn cache/lưu kết quả geocode thì phải dùng "Storage" (theo điều khoản Amazon Location).
/// </para>
/// </summary>
public sealed class AmazonLocationGeocoder(IAmazonGeoPlaces client, string intendedUse = "SingleUse") : IGeocoder
{
    public const string DefaultRegion = "ap-northeast-1";

    public AmazonLocationGeocoder(string region = DefaultRegion, string intendedUse = "SingleUse")
        : this(new AmazonGeoPlacesClient(RegionEndpoint.GetBySystemName(region)), intendedUse)
    {
    }

    public async Task<GeocodeResult?> GeocodeAsync(string query, CancellationToken cancellationToken = default)
    {
        var response = await client.GeocodeAsync(new GeocodeRequest
        {
            QueryText = query,
            Filter = new GeocodeFilter { IncludeCountries = ["VNM"] },
            MaxResults = 1,
            Language = "vi",
            IntendedUse = intendedUse,
        }, cancellationToken);

        var item = response.ResultItems?.FirstOrDefault();
        if (item?.Position is not { Count: 2 } position) return null;

        return new GeocodeResult(
            Lat: position[1],
            Lon: position[0],
            PlaceType: item.PlaceType?.Value ?? "",
            Score: item.MatchScores?.Overall ?? 0,
            Label: item.Address?.Label,
            Province: item.Address?.SubRegion?.Name,
            District: item.Address?.Locality,
            Ward: item.Address?.District);
    }
}
