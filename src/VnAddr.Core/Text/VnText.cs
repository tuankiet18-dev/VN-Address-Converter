using System.Globalization;
using System.Text;

namespace VnAddr.Core.Text;

public static class VnText
{
    /// <summary>Chữ thường, bỏ dấu, "đ" → "d". VD "Thủy Nguyên" → "thuy nguyen".</summary>
    public static string Fold(string s)
    {
        var lower = s.ToLowerInvariant().Replace('đ', 'd').Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(lower.Length);
        foreach (var c in lower)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                sb.Append(c);
        }
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    // Kiểu đặt dấu "mới" (oà, uỷ) → kiểu "cũ" (òa, ủy). Hai nguồn dữ liệu dùng hai kiểu khác nhau.
    private static readonly (string From, string To)[] ToneMarkPairs =
    [
        ("oà", "òa"), ("oá", "óa"), ("oả", "ỏa"), ("oã", "õa"), ("oạ", "ọa"),
        ("oè", "òe"), ("oé", "óe"), ("oẻ", "ỏe"), ("oẽ", "õe"), ("oẹ", "ọe"),
        ("uỳ", "ùy"), ("uý", "úy"), ("uỷ", "ủy"), ("uỹ", "ũy"), ("uỵ", "ụy"),
    ];

    /// <summary>Chữ thường NFC, đặt dấu thanh theo một kiểu thống nhất. VD "Hoà" và "Hòa" → "hòa".</summary>
    public static string Accented(string s)
    {
        var lower = s.ToLowerInvariant().Normalize(NormalizationForm.FormC);
        foreach (var (from, to) in ToneMarkPairs)
        {
            var i = lower.IndexOf(from, StringComparison.Ordinal);
            while (i >= 0)
            {
                // "quý", "quả": "u" thuộc phụ âm "qu", giữ nguyên.
                if (from[0] == 'u' && i > 0 && lower[i - 1] == 'q')
                {
                    i = lower.IndexOf(from, i + 1, StringComparison.Ordinal);
                    continue;
                }
                lower = string.Concat(lower.AsSpan(0, i), to, lower.AsSpan(i + from.Length));
                i = lower.IndexOf(from, i + to.Length, StringComparison.Ordinal);
            }
        }
        return lower;
    }
}
