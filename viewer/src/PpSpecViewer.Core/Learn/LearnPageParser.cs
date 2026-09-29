using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace PpSpecViewer.Core.Learn;

/// <summary>Microsoft Learn のページ HTML から、メタ情報と本文テキストを取り出す。</summary>
public static partial class LearnPageParser
{
    [GeneratedRegex("""<meta\s+[^>]*name\s*=\s*["']([^"']+)["'][^>]*content\s*=\s*["']([^"']*)["'][^>]*>""",
        RegexOptions.IgnoreCase)]
    private static partial Regex MetaNameFirst { get; }

    [GeneratedRegex("""<meta\s+[^>]*content\s*=\s*["']([^"']*)["'][^>]*name\s*=\s*["']([^"']+)["'][^>]*>""",
        RegexOptions.IgnoreCase)]
    private static partial Regex MetaContentFirst { get; }

    [GeneratedRegex("<title[^>]*>(.*?)</title>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex TitleTag { get; }

    [GeneratedRegex("<main\\b[^>]*>(.*?)</main>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex MainTag { get; }

    [GeneratedRegex("<(script|style|svg|nav|form|noscript)\\b[^>]*>.*?</\\1>",
        RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex DropBlocks { get; }

    [GeneratedRegex("<!--.*?-->", RegexOptions.Singleline)]
    private static partial Regex Comments { get; }

    [GeneratedRegex("</(p|div|li|tr|h[1-6]|section|article|table|thead|tbody|ul|ol|pre|blockquote)\\s*>",
        RegexOptions.IgnoreCase)]
    private static partial Regex BlockEnd { get; }

    [GeneratedRegex("<(br|hr)\\s*/?>", RegexOptions.IgnoreCase)]
    private static partial Regex LineBreak { get; }

    [GeneratedRegex("</(td|th)\\s*>", RegexOptions.IgnoreCase)]
    private static partial Regex CellEnd { get; }

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex AnyTag { get; }

    [GeneratedRegex("[ \\t\\u00a0]+")]
    private static partial Regex Spaces { get; }

    /// <summary>ページ HTML を解析して記事スナップショットにする。</summary>
    public static LearnArticle Parse(string sourceId, string url, string html, DateTimeOffset fetchedAt)
    {
        ArgumentNullException.ThrowIfNull(html);

        var meta = ReadMeta(html);
        var text = ExtractText(html);

        return new LearnArticle
        {
            SourceId = sourceId,
            Url = url,
            Title = CleanTitle(Value(TitleTag.Match(html), 1)),
            MsDate = NormalizeDate(meta.GetValueOrDefault("ms.date", "")),
            UpdatedAt = NormalizeDate(meta.GetValueOrDefault("updated_at", "")),
            OriginalGitUrl = meta.GetValueOrDefault("original_content_git_url", ""),
            Service = meta.GetValueOrDefault("ms.service", ""),
            Text = text,
            TextHash = Hash(text),
            LineCount = text.Length == 0 ? 0 : text.Split('\n').Length,
            FetchedAt = fetchedAt,
        };
    }

    /// <summary>meta タグを名前→内容の辞書にする（属性の順序はどちらでもよい）。</summary>
    public static Dictionary<string, string> ReadMeta(string html)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match m in MetaNameFirst.Matches(html))
        {
            map.TryAdd(WebUtility.HtmlDecode(m.Groups[1].Value), WebUtility.HtmlDecode(m.Groups[2].Value));
        }

        foreach (Match m in MetaContentFirst.Matches(html))
        {
            map.TryAdd(WebUtility.HtmlDecode(m.Groups[2].Value), WebUtility.HtmlDecode(m.Groups[1].Value));
        }

        return map;
    }

    /// <summary>記事の末尾に付く定型ブロック（ここから後ろは本文ではない）。</summary>
    private static readonly string[] TailMarkers =
    [
        "Was this page helpful?",
        "Need help with this topic?",
        "Submit and view feedback for",
        "Additional resources",
        "このページは役に立ちましたか?",
        "その他のリソース",
    ];

    /// <summary>本文（main 要素）をプレーンテキストにする。目次や操作ボタンなどの画面部品は落とす。</summary>
    public static string ExtractText(string html)
    {
        var body = MainTag.Match(html) is { Success: true } main ? main.Groups[1].Value : html;

        // 記事本体は h1 から始まる。手前にある目次・編集ボタン等の画面部品は対象外にする。
        var h1 = body.IndexOf("<h1", StringComparison.OrdinalIgnoreCase);
        if (h1 > 0)
        {
            body = body[h1..];
        }

        body = Comments.Replace(body, " ");
        body = DropBlocks.Replace(body, " ");
        body = LineBreak.Replace(body, "\n");
        body = CellEnd.Replace(body, "\t");
        body = BlockEnd.Replace(body, "\n");
        body = AnyTag.Replace(body, "");
        body = WebUtility.HtmlDecode(body);

        var lines = new List<string>();
        var blank = true;
        foreach (var raw in body.Split('\n'))
        {
            var line = Spaces.Replace(raw, " ").Trim().TrimEnd('\t').Trim();
            if (line.Length == 0)
            {
                // 空行が続くのを 1 行にまとめる。
                if (blank)
                {
                    continue;
                }

                blank = true;
                lines.Add("");
                continue;
            }

            if (ChromeLines.Contains(line))
            {
                continue;
            }

            blank = false;
            lines.Add(line);
        }

        return string.Join("\n", TrimTail(lines)).Trim('\n');
    }

    /// <summary>本文中に紛れ込む操作用の文言（ボタン名など）。完全一致のときだけ落とす。</summary>
    private static readonly HashSet<string> ChromeLines = new(StringComparer.OrdinalIgnoreCase)
    {
        "Feedback", "Ask Learn", "Summarize this article for me", "Read in English",
        "Table of contents", "Reading mode", "Exit editor mode", "Add to Plans",
        "Copy Markdown", "Suggest a fix?", "In this article", "Print", "Share via",
        "この記事の内容", "フィードバック",
    };

    /// <summary>フィードバック欄など、記事末尾の定型ブロックを落とす。</summary>
    private static List<string> TrimTail(List<string> lines)
    {
        for (var i = 10; i < lines.Count; i++)
        {
            foreach (var marker in TailMarkers)
            {
                if (lines[i].StartsWith(marker, StringComparison.OrdinalIgnoreCase))
                {
                    return lines.GetRange(0, i);
                }
            }
        }

        return lines;
    }

    /// <summary>「2026-09-08T00:00:00Z」「09/08/2026」などを yyyy-MM-dd に寄せる。</summary>
    public static string NormalizeDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "";
        }

        var text = value.Trim();
        if (DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var parsed))
        {
            return parsed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        var m = Regex.Match(text, @"(\d{4})[-/](\d{1,2})[-/](\d{1,2})");
        if (m.Success)
        {
            return $"{m.Groups[1].Value}-{int.Parse(m.Groups[2].Value):00}-{int.Parse(m.Groups[3].Value):00}";
        }

        return text;
    }

    /// <summary>記録済みの「2026-09-08 (2026-09-09)」から日付を取り出す。</summary>
    public static (string MsDate, string UpdatedAt) ParseRecordedDates(string? recorded)
    {
        if (string.IsNullOrWhiteSpace(recorded))
        {
            return ("", "");
        }

        var dates = Regex.Matches(recorded, @"\d{4}-\d{2}-\d{2}")
            .Select(m => m.Value)
            .ToList();
        return dates.Count switch
        {
            0 => ("", ""),
            1 => (dates[0], ""),
            _ => (dates[0], dates[1]),
        };
    }

    public static string Hash(string text)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(text ?? ""));
        return Convert.ToHexStringLower(bytes);
    }

    private static string CleanTitle(string title)
    {
        var text = WebUtility.HtmlDecode(title ?? "").Trim();
        return Spaces.Replace(text, " ");
    }

    private static string Value(Match match, int group) =>
        match.Success ? match.Groups[group].Value : "";
}
