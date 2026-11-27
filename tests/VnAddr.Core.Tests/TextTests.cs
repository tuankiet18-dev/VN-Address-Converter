using VnAddr.Core.Text;

namespace VnAddr.Core.Tests;

public class TextTests
{
    [Theory]
    [InlineData("Thủy Nguyên", "thuy nguyen")]
    [InlineData("ĐẮK LẮK", "dak lak")]
    [InlineData("Phường Bến Nghé", "phuong ben nghe")]
    public void Fold_removes_diacritics_and_lowercases(string input, string expected) =>
        Assert.Equal(expected, VnText.Fold(input));

    [Theory]
    [InlineData("Hoà", "Hòa")]
    [InlineData("Thuỷ", "Thủy")]
    [InlineData("THANH HOÁ", "thanh hóa")]
    public void Accented_unifies_tone_mark_placement(string newStyle, string oldStyle) =>
        Assert.Equal(VnText.Accented(oldStyle), VnText.Accented(newStyle));

    [Fact]
    public void Accented_keeps_qu_words() => Assert.Equal("quý", VnText.Accented("Quý"));

    [Theory]
    [InlineData("p2", new[] { "phuong", "2" })]
    [InlineData("P.02", new[] { "phuong", "2" })]
    [InlineData("q10", new[] { "quan", "10" })]
    [InlineData("TT. Bình Gia", new[] { "thi", "tran", "binh", "gia" })]
    [InlineData("tphcm", new[] { "thanh", "pho", "hcm" })]
    [InlineData("TX.Kinh Môn", new[] { "thi", "xa", "kinh", "mon" })]
    public void Tokenizer_expands_abbreviations(string input, string[] expected) =>
        Assert.Equal(expected, Tokenizer.Tokenize(input).Select(t => t.Fold));

    [Fact]
    public void Tokenizer_keeps_original_offsets()
    {
        const string input = "12 Lê Lợi, P.Bến Nghé";
        var tokens = Tokenizer.Tokenize(input);
        var ben = tokens.Single(t => t.Fold == "ben");
        Assert.Equal("Bến", input[ben.Start..ben.End]);
    }

    [Theory]
    [InlineData("tungba", "tungba", 1.0)]
    [InlineData("tugnba", "tungba", 1 - 1.0 / 6)] // đảo 2 ký tự = 1 lỗi
    [InlineData("abc", "xyz", 0.0)]
    public void Similarity_ratio_counts_transposition_as_one_edit(string a, string b, double expected) =>
        Assert.Equal(expected, Similarity.Ratio(a, b), 3);
}
