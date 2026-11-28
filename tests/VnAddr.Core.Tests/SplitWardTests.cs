using NetTopologySuite.Geometries;
using VnAddr.Core.Conversion;
using VnAddr.Core.Geo;

namespace VnAddr.Core.Tests;

public class SplitWardTests
{
    // Phường cũ Tây Thạnh (Quận Tân Phú) bị chia: nửa tây → Tây Thạnh mới, nửa đông → Tân Sơn Nhì
    private static readonly WardLocator Locator = new(
    [
        (TestIndex.TayThanh, Box(106.60, 10.80, 106.62, 10.82)),
        (TestIndex.TanSonNhi, Box(106.62, 10.80, 106.64, 10.82)),
    ]);

    private const string Address = "5 Lê Trọng Tấn, Phường Tây Thạnh, Quận Tân Phú, TP.HCM";

    [Fact]
    public async Task Picks_the_new_ward_containing_the_geocoded_point()
    {
        var geocoder = new FakeGeocoder(new GeocodeResult(10.81, 106.63, "PointAddress", 1, "5 Lê Trọng Tấn", "Hồ Chí Minh", "Quận Tân Phú"));
        var r = await Converter(geocoder).ConvertAsync(Address);

        Assert.Equal(TestIndex.TanSonNhi, r.Result?.WardCode);
        Assert.Equal(ConvertStatus.Resolved, r.Status);
        Assert.Equal(SplitOutcome.Inside, r.Trace?.Split?.Outcome);
        Assert.Contains(r.Alternatives, a => a.WardCode == TestIndex.TayThanh);
        Assert.Contains("5 Lê Trọng Tấn, Phường Tây Thạnh, Quận Tân Phú, Thành phố Hồ Chí Minh", geocoder.Queries);
    }

    [Fact]
    public async Task Snaps_point_just_outside_a_candidate()
    {
        // ~45 m về phía đông của Tân Sơn Nhì
        var geocoder = new FakeGeocoder(new GeocodeResult(10.81, 106.6404, "PointAddress", 1, null, "Hồ Chí Minh", "Quận Tân Phú"));
        var r = await Converter(geocoder).ConvertAsync(Address);

        Assert.Equal(TestIndex.TanSonNhi, r.Result?.WardCode);
        Assert.Equal(SplitOutcome.Snapped, r.Trace?.Split?.Outcome);
    }

    [Theory]
    [InlineData("PointAddress", "Quận 1", SplitOutcome.WrongArea)]        // geocoder ra quận khác
    [InlineData("District", "Quận Tân Phú", SplitOutcome.Imprecise)]     // chỉ ra tới cấp phường/quận
    public async Task Rejects_untrustworthy_geocode_and_keeps_default(string placeType, string district, SplitOutcome expected)
    {
        var geocoder = new FakeGeocoder(new GeocodeResult(10.81, 106.63, placeType, 1, null, "Hồ Chí Minh", district));
        var r = await Converter(geocoder).ConvertAsync(Address);

        Assert.Equal(TestIndex.TayThanh, r.Result?.WardCode); // phường mặc định
        Assert.Equal(ConvertStatus.NeedsReview, r.Status);
        Assert.Equal(expected, r.Trace?.Split?.Outcome);
    }

    [Fact]
    public async Task Rejects_geocode_landing_in_another_old_ward()
    {
        var geocoder = new FakeGeocoder(new GeocodeResult(10.81, 106.63, "PointAddress", 1, null, "Hồ Chí Minh", "Quận Tân Phú", "Phường Sơn Kỳ"));
        var r = await Converter(geocoder).ConvertAsync(Address);
        Assert.Equal(SplitOutcome.WrongArea, r.Trace?.Split?.Outcome);
        Assert.Equal(TestIndex.TayThanh, r.Result?.WardCode);
    }

    [Fact]
    public async Task Point_on_boundary_between_candidates_needs_review()
    {
        // ~10 m phía đông đường ranh giới 106.62
        var geocoder = new FakeGeocoder(new GeocodeResult(10.81, 106.6201, "PointAddress", 1, null, "Hồ Chí Minh", "Quận Tân Phú", "Phường Tây Thạnh"));
        var r = await Converter(geocoder).ConvertAsync(Address);
        Assert.Equal(SplitOutcome.NearBoundary, r.Trace?.Split?.Outcome);
        Assert.Equal(TestIndex.TanSonNhi, r.Result?.WardCode);
        Assert.Equal(ConvertStatus.NeedsReview, r.Status);
    }

    [Fact]
    public async Task Point_far_from_all_candidates_is_rejected()
    {
        var geocoder = new FakeGeocoder(new GeocodeResult(10.90, 106.70, "PointAddress", 1, null, "Hồ Chí Minh", "Quận Tân Phú"));
        var r = await Converter(geocoder).ConvertAsync(Address);
        Assert.Equal(SplitOutcome.OutsideCandidates, r.Trace?.Split?.Outcome);
        Assert.Equal(ConvertStatus.NeedsReview, r.Status);
    }

    [Fact]
    public async Task Skips_geocoding_without_street_name()
    {
        var geocoder = new FakeGeocoder(null);
        var r = await Converter(geocoder).ConvertAsync("Số 5, Phường Tây Thạnh, Quận Tân Phú, TP.HCM");
        Assert.Equal(SplitOutcome.SkippedNoStreet, r.Trace?.Split?.Outcome);
        Assert.Empty(geocoder.Queries);
    }

    [Fact]
    public async Task Does_not_geocode_wards_that_are_not_split()
    {
        var geocoder = new FakeGeocoder(null);
        var r = await Converter(geocoder).ConvertAsync("123 Nguyễn Trãi, Phường 2, Quận 5, TP.HCM");
        Assert.Equal(TestIndex.ChoQuan, r.Result?.WardCode);
        Assert.Empty(geocoder.Queries);
    }

    [Fact]
    public void Locator_finds_ward_and_distance()
    {
        Assert.Equal(TestIndex.TayThanh, Locator.Locate(10.81, 106.61));
        Assert.Null(Locator.Locate(11.5, 107.5));
        Assert.Equal(0, Locator.DistanceMeters(TestIndex.TayThanh, 10.81, 106.61));
        Assert.InRange(Locator.DistanceMeters(TestIndex.TanSonNhi, 10.81, 106.6404), 35, 55);
    }

    private static AddressConverter Converter(IGeocoder geocoder) =>
        new(TestIndex.Build(), new SplitWardResolver(Locator, geocoder));

    private static Geometry Box(double minLon, double minLat, double maxLon, double maxLat) =>
        new GeometryFactory().ToGeometry(new Envelope(minLon, maxLon, minLat, maxLat));

    private sealed class FakeGeocoder(GeocodeResult? result) : IGeocoder
    {
        public List<string> Queries { get; } = [];

        public Task<GeocodeResult?> GeocodeAsync(string query, CancellationToken cancellationToken = default)
        {
            Queries.Add(query);
            return Task.FromResult(result);
        }
    }
}
