using VnAddr.Core.Conversion;

namespace VnAddr.Core.Tests;

public class AddressConverterTests
{
    private static readonly AddressConverter Converter = new(TestIndex.Build());

    [Theory]
    [InlineData("123 Nguyễn Trãi, Phường 2, Quận 5, Thành phố Hồ Chí Minh")]
    [InlineData("123 nguyen trai, phuong 2, quan 5, ho chi minh")]
    [InlineData("123 nguyen trai p2 q5 hcm")]
    [InlineData("123 Nguyễn Trãi P.02 Q.5 TP.HCM")]
    public void Converts_numeric_ward_in_many_spellings(string input)
    {
        var r = Converter.Convert(input);
        Assert.Equal(TestIndex.ChoQuan, r.Result?.WardCode);
        Assert.Equal(ConvertStatus.Resolved, r.Status);
    }

    [Fact]
    public void Extracts_street_and_formats_new_address()
    {
        var r = Converter.Convert("123 Nguyễn Trãi, Phường 2, Quận 5, Thành phố Hồ Chí Minh");
        Assert.Equal("123 Nguyễn Trãi", r.Result!.Street);
        Assert.Equal("123 Nguyễn Trãi, Phường Chợ Quán, Thành phố Hồ Chí Minh", r.Result.Formatted);
        Assert.Equal("Quận 5", r.Parsed!.District);
    }

    [Fact]
    public void Resolves_address_without_district_when_ward_name_is_unique()
    {
        var r = Converter.Convert("Số 1, Phường Bến Nghé, TP. Hồ Chí Minh");
        Assert.Equal(TestIndex.SaiGon, r.Result?.WardCode);
    }

    [Fact]
    public void Tolerates_typo_in_ward_name()
    {
        var r = Converter.Convert("Thôn 3, Xã Khánh Vâ, Huyện Yên Khánh, Tỉnh Ninh Bình");
        Assert.Equal(TestIndex.XaKhanhVanNew, r.Result?.WardCode);
        Assert.Equal("fuzzy", r.Trace?.Tier);
    }

    [Fact]
    public void Glued_abbreviations_without_dots()
    {
        var r = Converter.Convert("12 le loi xkhanh van hyen khanh ninh binh");
        Assert.Equal(TestIndex.XaKhanhVanNew, r.Result?.WardCode);
    }

    [Fact]
    public void Street_named_like_a_ward_does_not_win()
    {
        // "Quang Trung" là tên đường, còn "Bình Gia" đứng sau "thị trấn" là tên thị trấn chứ không phải huyện
        var r = Converter.Convert("88 Quang Trung, Thị trấn Bình Gia, Tỉnh Lạng Sơn");
        Assert.Equal(TestIndex.BinhGiaNew, r.Result?.WardCode);
        Assert.Equal("88 Quang Trung", r.Result?.Street);
    }

    [Fact]
    public void Split_ward_returns_default_with_alternatives_and_needs_review()
    {
        var r = Converter.Convert("5 Lê Trọng Tấn, Phường Tây Thạnh, Quận Tân Phú, TP.HCM");
        Assert.Equal(TestIndex.TayThanh, r.Result?.WardCode);
        Assert.Equal(ConvertStatus.NeedsReview, r.Status);
        Assert.True(r.Trace!.SplitWard);
        Assert.Contains(r.Alternatives, a => a.WardCode == TestIndex.TanSonNhi);
    }

    [Fact]
    public void Garbage_is_unresolved()
    {
        var r = Converter.Convert("lorem ipsum dolor");
        Assert.Equal(ConvertStatus.Unresolved, r.Status);
        Assert.Null(r.Result);
    }
}
