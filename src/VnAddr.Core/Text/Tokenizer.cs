using System.Text;
using System.Text.RegularExpressions;

namespace VnAddr.Core.Text;

/// <param name="Fold">Dạng so khớp: chữ thường, không dấu.</param>
/// <param name="Accented">Chữ thường có dấu (dùng để phân xử "Khánh Vân" và "Khánh Văn").</param>
/// <param name="Start">Vị trí trong chuỗi gốc (token sinh ra từ viết tắt dùng chung vị trí với token gốc).</param>
/// <param name="Synthetic">Token được sinh ra khi mở rộng viết tắt, VD "p2" → "phuong", "2".</param>
public readonly record struct Token(string Fold, string Accented, int Start, int End, bool Synthetic);

public static partial class Tokenizer
{
    [GeneratedRegex(@"[\p{L}\p{M}\p{N}]+")]
    private static partial Regex WordRegex();

    // "p2", "p.02", "f7", "q10", "phuong3", "quan 1" (đã tách) → loại + số
    [GeneratedRegex(@"^(p|f|ph|phuong|q|quan)0*(\d+)$")]
    private static partial Regex GluedNumberRegex();

    private static readonly Dictionary<string, string[]> TypeAbbreviations = new()
    {
        ["p"] = ["phuong"], ["f"] = ["phuong"], ["ph"] = ["phuong"],
        ["q"] = ["quan"],
        ["h"] = ["huyen"],
        ["x"] = ["xa"],
        ["tt"] = ["thi", "tran"],
        ["tx"] = ["thi", "xa"],
        ["tp"] = ["thanh", "pho"],
    };

    private static readonly Dictionary<string, string> GluedTypePrefix = new()
    {
        // Không có âm tiết tiếng Việt nào bắt đầu bằng "tp", "tx", "tt" nên tách an toàn: "tphcm" → "thanh pho" + "hcm".
        ["tp"] = "thanh pho",
        ["tx"] = "thi xa",
        ["tt"] = "thi tran",
    };

    public static IReadOnlyList<Token> Tokenize(string input)
    {
        var text = input.Normalize(NormalizationForm.FormC);
        var tokens = new List<Token>();
        foreach (Match m in WordRegex().Matches(text))
        {
            var start = m.Index;
            var end = m.Index + m.Length;
            var fold = VnText.Fold(m.Value);
            var accented = VnText.Accented(m.Value);

            var glued = GluedNumberRegex().Match(fold);
            if (glued.Success)
            {
                var type = glued.Groups[1].Value is "q" or "quan" ? "quan" : "phuong";
                tokens.Add(new Token(type, type, start, end, true));
                tokens.Add(new Token(glued.Groups[2].Value, glued.Groups[2].Value, start, end, true));
                continue;
            }

            if (TypeAbbreviations.TryGetValue(fold, out var expansion))
            {
                foreach (var e in expansion) tokens.Add(new Token(e, e, start, end, true));
                continue;
            }

            if (fold.Length > 3 && GluedTypePrefix.TryGetValue(fold[..2], out var prefix) && !IsAllDigits(fold[2..]))
            {
                foreach (var e in prefix.Split(' ')) tokens.Add(new Token(e, e, start, end, true));
                var rest = fold[2..];
                tokens.Add(new Token(rest, accented.Length > 2 ? accented[2..] : rest, start, end, true));
                continue;
            }

            if (IsAllDigits(fold) && fold.Length > 1)
            {
                var trimmed = fold.TrimStart('0');
                fold = trimmed.Length == 0 ? "0" : trimmed;
                accented = fold;
            }

            tokens.Add(new Token(fold, accented, start, end, false));
        }
        return tokens;
    }

    public static bool IsAllDigits(string s) => s.Length > 0 && s.All(char.IsAsciiDigit);
}
