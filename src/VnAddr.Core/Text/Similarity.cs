namespace VnAddr.Core.Text;

public static class Similarity
{
    /// <summary>1 − khoảng cách OSA (Levenshtein + đảo 2 ký tự liền kề) / độ dài lớn hơn.</summary>
    public static double Ratio(string a, string b)
    {
        if (a.Length == 0 && b.Length == 0) return 1;
        if (a == b) return 1;
        var max = Math.Max(a.Length, b.Length);
        // Chênh độ dài quá lớn thì không thể giống: thoát sớm.
        if (Math.Abs(a.Length - b.Length) > max / 2) return 0;
        return 1.0 - (double)OsaDistance(a, b) / max;
    }

    public static int OsaDistance(string a, string b)
    {
        var n = a.Length;
        var m = b.Length;
        Span<int> prev2 = stackalloc int[m + 1];
        Span<int> prev = stackalloc int[m + 1];
        Span<int> cur = stackalloc int[m + 1];
        for (var j = 0; j <= m; j++) prev[j] = j;

        for (var i = 1; i <= n; i++)
        {
            cur[0] = i;
            for (var j = 1; j <= m; j++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                var v = Math.Min(Math.Min(prev[j] + 1, cur[j - 1] + 1), prev[j - 1] + cost);
                if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1])
                    v = Math.Min(v, prev2[j - 2] + 1);
                cur[j] = v;
            }
            var tmp = prev2;
            prev2 = prev;
            prev = cur;
            cur = tmp;
        }
        return prev[m];
    }
}
