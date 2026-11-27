using VnAddr.Core.Text;

namespace VnAddr.Core.Matching;

/// <summary>Một cách viết tên đơn vị, đã tách token để so khớp với cửa sổ token của địa chỉ.</summary>
internal sealed class NameForm
{
    public string[] Tokens { get; }
    public string Joined { get; }
    public string AccentedJoined { get; }

    /// <summary>Tên là số (VD "Phường 2", "Quận 5"): bắt buộc khớp chính xác và có loại đơn vị đứng trước.</summary>
    public bool IsNumeric { get; }

    /// <summary>Ngưỡng tương đồng tối thiểu, theo độ dài: tên càng ngắn càng phải khớp chính xác.</summary>
    public double Threshold { get; }

    public NameForm(string name)
    {
        Tokens = Tokenizer.Tokenize(name).Select(t => t.Fold).ToArray();
        Joined = string.Concat(Tokens);
        AccentedJoined = string.Concat(Tokenizer.Tokenize(name).Select(t => t.Accented));
        IsNumeric = Tokens.Length == 1 && Tokenizer.IsAllDigits(Tokens[0]);
        Threshold = Joined.Length switch
        {
            <= 3 => 1.0,
            <= 5 => 0.8,
            <= 8 => 0.78,
            _ => 0.75,
        };
    }
}

internal readonly record struct WindowMatch(double Sim, int Start, int End, bool AccentExact);

/// <summary>Chuỗi ghép sẵn của mọi cửa sổ token (tính một lần cho mỗi địa chỉ, dùng lại cho hàng nghìn tên).</summary>
internal sealed class TokenWindows
{
    public const int MaxLen = 6;
    private readonly string?[,] _fold;
    private readonly string?[,] _accented;

    public IReadOnlyList<Token> Tokens { get; }

    public TokenWindows(IReadOnlyList<Token> tokens)
    {
        Tokens = tokens;
        _fold = new string?[tokens.Count, MaxLen + 1];
        _accented = new string?[tokens.Count, MaxLen + 1];
    }

    public string Fold(int start, int len) =>
        _fold[start, len] ??= len == 1 ? Tokens[start].Fold : Fold(start, len - 1) + Tokens[start + len - 1].Fold;

    public string Accented(int start, int len) =>
        _accented[start, len] ??= len == 1 ? Tokens[start].Accented : Accented(start, len - 1) + Tokens[start + len - 1].Accented;
}

internal static class WindowSearch
{
    /// <summary>
    /// Mọi cửa sổ token trong [lo, hi) khớp <paramref name="form"/> với độ tương đồng ≥ ngưỡng.
    /// Mỗi vị trí bắt đầu chỉ giữ độ dài cửa sổ tốt nhất.
    /// </summary>
    public static List<WindowMatch> Find(NameForm form, TokenWindows windows, int lo, int hi, double? threshold = null)
    {
        var result = new List<WindowMatch>();
        var tokens = windows.Tokens;
        var thr = threshold ?? form.Threshold;
        var k = form.Tokens.Length;
        if (k == 0) return result;

        for (var start = lo; start < hi; start++)
        {
            WindowMatch? best = null;
            for (var len = Math.Max(1, k - 1); len <= k + 1 && len <= TokenWindows.MaxLen && start + len <= hi; len++)
            {
                double sim;
                if (form.IsNumeric)
                {
                    if (len != 1 || tokens[start].Fold != form.Joined) continue;
                    sim = 1;
                }
                else
                {
                    // Cửa sổ không được "ăn" sang từ chỉ loại đơn vị ("nguyen tinh" ≠ "Nguyên Bình")
                    if (IsTypeWord(tokens[start].Fold) && tokens[start].Fold != form.Tokens[0]) continue;
                    if (IsTypeWord(tokens[start + len - 1].Fold) && tokens[start + len - 1].Fold != form.Tokens[^1]) continue;
                    sim = Similarity.Ratio(windows.Fold(start, len), form.Joined);
                }
                if (sim < thr) continue;
                if (best is null || sim > best.Value.Sim)
                {
                    best = new WindowMatch(sim, start, start + len, windows.Accented(start, len) == form.AccentedJoined);
                }
            }
            if (best is not null) result.Add(best.Value);
        }
        return result;
    }

    private static readonly HashSet<string> TypeWords =
        ["phuong", "xa", "thi", "tran", "quan", "huyen", "thanh", "pho", "tinh"];

    public static bool IsTypeWord(string fold) => TypeWords.Contains(fold);

    /// <summary>Số token loại đơn vị (VD "phuong", "thi tran") đứng ngay trước <paramref name="start"/>; 0 nếu không có.</summary>
    public static int TypePrefixLength(IReadOnlyList<Token> tokens, int start, string[] typeTokens)
    {
        var k = typeTokens.Length;
        if (k == 0 || start - k < 0) return 0;
        for (var i = 0; i < k; i++)
        {
            if (tokens[start - k + i].Fold != typeTokens[i]) return 0;
        }
        return k;
    }
}
