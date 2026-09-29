using System.Globalization;
using System.Text;

namespace PpSpecViewer.Core;

/// <summary>
/// 検索語の突き合わせ。空白区切りの語をすべて含む場合に一致（AND 条件）とする。
/// 全角英数・半角カナの違いと大文字小文字は無視する。
/// </summary>
public static class TextMatcher
{
    /// <summary>検索語を正規化して分割する。</summary>
    public static string[] SplitTerms(string? keyword)
    {
        if (string.IsNullOrWhiteSpace(keyword))
        {
            return [];
        }

        return Normalize(keyword)
            .Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries)
            .Distinct()
            .ToArray();
    }

    /// <summary>全角→半角、大文字→小文字に寄せる。</summary>
    public static string Normalize(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return "";
        }

        // 全角英数字・記号を半角へ、半角カナを全角へ寄せてから小文字化する。
        var normalized = text.Normalize(NormalizationForm.FormKC);
        var sb = new StringBuilder(normalized.Length);
        foreach (var ch in normalized)
        {
            sb.Append(char.ToLowerInvariant(ch));
        }

        return sb.ToString();
    }

    /// <summary>正規化済みの本文に、すべての語が含まれるか。</summary>
    public static bool MatchesAll(string normalizedHaystack, string[] terms)
    {
        if (terms.Length == 0)
        {
            return true;
        }

        foreach (var term in terms)
        {
            if (!normalizedHaystack.Contains(term, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>未正規化の本文に、すべての語が含まれるか。</summary>
    public static bool Matches(string? haystack, string[] terms) =>
        MatchesAll(Normalize(haystack), terms);

    /// <summary>最初に一致した語の前後を切り出した抜粋を作る。</summary>
    public static string Snippet(string? text, string[] terms, int radius = 40)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return "";
        }

        var compact = System.Text.RegularExpressions.Regex.Replace(text, @"\s+", " ").Trim();
        if (terms.Length == 0)
        {
            return Truncate(compact, radius * 2);
        }

        var normalized = Normalize(compact);
        var index = -1;
        foreach (var term in terms)
        {
            var i = normalized.IndexOf(term, StringComparison.Ordinal);
            if (i >= 0 && (index < 0 || i < index))
            {
                index = i;
            }
        }

        if (index < 0)
        {
            return Truncate(compact, radius * 2);
        }

        // 正規化で文字数が変わる場合があるため、元文字列側の位置は近似で扱う。
        var start = Math.Max(0, Math.Min(compact.Length - 1, index) - radius);
        var length = Math.Min(compact.Length - start, radius * 2);
        var snippet = compact.Substring(start, length);
        if (start > 0)
        {
            snippet = "…" + snippet;
        }

        if (start + length < compact.Length)
        {
            snippet += "…";
        }

        return snippet;
    }

    private static string Truncate(string text, int max) =>
        text.Length <= max ? text : text[..max] + "…";
}
