using System.Text;
using System.Text.RegularExpressions;

namespace PpSpecViewer.Core;

/// <summary>章本文を表示用の HTML 文書に組み立てる。</summary>
public static partial class HtmlComposer
{
    [GeneratedRegex("(<[^>]+>)")]
    private static partial Regex TagSplitter { get; }

    /// <summary>章 1 つ分の完成した HTML 文書を返す。</summary>
    public static string BuildChapter(SpecData data, Chapter chapter, string? highlight = null)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(chapter);

        var body = chapter.Html;
        var terms = TextMatcher.SplitTerms(highlight);
        if (terms.Length > 0)
        {
            body = Highlight(body, terms);
        }

        var sb = new StringBuilder();
        sb.Append("<!DOCTYPE html><html lang=\"ja\"><head><meta charset=\"utf-8\">");
        sb.Append("<meta http-equiv=\"X-UA-Compatible\" content=\"IE=edge\">");
        sb.Append("<style>").Append(data.Css).Append(ViewerCss).Append("</style>");
        sb.Append("</head><body><div class=\"doc\">");
        sb.Append("<h2>").Append(WebUtility(chapter.Title)).Append("</h2>");
        sb.Append(body);
        sb.Append("</div></body></html>");
        return sb.ToString();
    }

    /// <summary>章が選ばれていないときの案内。</summary>
    public static string BuildPlaceholder(SpecData data, string message)
    {
        ArgumentNullException.ThrowIfNull(data);
        return "<!DOCTYPE html><html lang=\"ja\"><head><meta charset=\"utf-8\"><style>" +
               data.Css + ViewerCss +
               "</style></head><body><div class=\"doc\"><p class=\"placeholder\">" +
               WebUtility(message) + "</p></div></body></html>";
    }

    /// <summary>HTML のタグを壊さずに、テキスト部分だけを &lt;mark&gt; で囲む。</summary>
    public static string Highlight(string html, string[] terms)
    {
        if (string.IsNullOrEmpty(html) || terms.Length == 0)
        {
            return html;
        }

        var parts = TagSplitter.Split(html);
        var sb = new StringBuilder(html.Length + 64);
        foreach (var part in parts)
        {
            if (part.Length == 0)
            {
                continue;
            }

            if (part[0] == '<')
            {
                sb.Append(part);
                continue;
            }

            sb.Append(HighlightText(part, terms));
        }

        return sb.ToString();
    }

    private static string HighlightText(string text, string[] terms)
    {
        var normalized = TextMatcher.Normalize(text);

        // 正規化で文字数が変わると位置がずれるため、長さが一致する場合のみ強調する。
        if (normalized.Length != text.Length)
        {
            return text;
        }

        var marks = new bool[text.Length];
        var found = false;
        foreach (var term in terms)
        {
            var index = 0;
            while (true)
            {
                index = normalized.IndexOf(term, index, StringComparison.Ordinal);
                if (index < 0)
                {
                    break;
                }

                for (var i = index; i < index + term.Length && i < marks.Length; i++)
                {
                    marks[i] = true;
                }

                found = true;
                index += term.Length;
            }
        }

        if (!found)
        {
            return text;
        }

        var sb = new StringBuilder(text.Length + 32);
        var inMark = false;
        for (var i = 0; i < text.Length; i++)
        {
            if (marks[i] && !inMark)
            {
                sb.Append("<mark>");
                inMark = true;
            }
            else if (!marks[i] && inMark)
            {
                sb.Append("</mark>");
                inMark = false;
            }

            sb.Append(text[i]);
        }

        if (inMark)
        {
            sb.Append("</mark>");
        }

        return sb.ToString();
    }

    private static string WebUtility(string text) => System.Net.WebUtility.HtmlEncode(text);

    /// <summary>閲覧アプリ用の上書きスタイル。</summary>
    private const string ViewerCss = """
        body { background:#fff; }
        .doc { max-width:none; border:none; padding:18px 26px 60px; min-height:0; }
        h2:first-of-type { margin-top:0; }
        mark { background:#ffe89a; padding:0 1px; }
        .placeholder { color:#44556a; font-size:14px; margin-top:40px; text-align:center; }
        table.tbl thead th { position:static; }
        """;
}
