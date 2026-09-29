namespace PpSpecViewer.Core;

public enum HitKind
{
    /// <summary>技術仕様書の章。</summary>
    Chapter,

    /// <summary>パラメータシートの行。</summary>
    Parameter,

    /// <summary>出典一覧表の 1 件。</summary>
    Source,
}

/// <summary>横断検索の 1 件。</summary>
public sealed class SearchHit
{
    public HitKind Kind { get; init; }

    /// <summary>種別の表示名。</summary>
    public string KindLabel => Kind switch
    {
        HitKind.Chapter => "技術仕様書",
        HitKind.Parameter => "パラメータ",
        HitKind.Source => "出典",
        _ => "",
    };

    /// <summary>章番号／パラメータ ID／出典 ID。</summary>
    public string Key { get; init; } = "";

    public string Title { get; init; } = "";

    public string Snippet { get; init; } = "";

    /// <summary>並び順の基準（一致数が多いほど上位）。</summary>
    public int Score { get; init; }

    /// <summary>ジャンプ先の章番号（Chapter のとき）。</summary>
    public int ChapterNo { get; init; }
}

/// <summary>章本文・パラメータ・出典を横断して検索する。</summary>
public static class CrossSearch
{
    public static IReadOnlyList<SearchHit> Search(
        SpecData data, string? keyword,
        bool includeChapters = true, bool includeParameters = true, bool includeSources = true)
    {
        ArgumentNullException.ThrowIfNull(data);

        var terms = TextMatcher.SplitTerms(keyword);
        if (terms.Length == 0)
        {
            return [];
        }

        var hits = new List<SearchHit>();

        if (includeChapters)
        {
            foreach (var chapter in data.Chapters)
            {
                var normalized = TextMatcher.Normalize(chapter.Title + " " + chapter.Text);
                if (!TextMatcher.MatchesAll(normalized, terms))
                {
                    continue;
                }

                hits.Add(new SearchHit
                {
                    Kind = HitKind.Chapter,
                    Key = chapter.No.ToString() + " 章",
                    Title = chapter.Title,
                    Snippet = TextMatcher.Snippet(chapter.Text, terms),
                    Score = CountOccurrences(normalized, terms),
                    ChapterNo = chapter.No,
                });
            }
        }

        if (includeParameters)
        {
            foreach (var p in data.Parameters)
            {
                var normalized = TextMatcher.Normalize(p.SearchText);
                if (!TextMatcher.MatchesAll(normalized, terms))
                {
                    continue;
                }

                hits.Add(new SearchHit
                {
                    Kind = HitKind.Parameter,
                    Key = p.Id,
                    Title = p.Name,
                    Snippet = Compose(p),
                    Score = CountOccurrences(normalized, terms),
                });
            }
        }

        if (includeSources)
        {
            foreach (var s in data.Sources)
            {
                var normalized = TextMatcher.Normalize(s.SearchText);
                if (!TextMatcher.MatchesAll(normalized, terms))
                {
                    continue;
                }

                hits.Add(new SearchHit
                {
                    Kind = HitKind.Source,
                    Key = s.Id,
                    Title = s.Title,
                    Snippet = TextMatcher.Snippet(s.Description, terms),
                    Score = CountOccurrences(normalized, terms),
                });
            }
        }

        return hits
            .OrderByDescending(h => h.Score)
            .ThenBy(h => h.Kind)
            .ThenBy(h => h.Key, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string Compose(SpecParameter p)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(p.Default))
        {
            parts.Add("既定値: " + p.Default);
        }

        if (!string.IsNullOrWhiteSpace(p.Range))
        {
            parts.Add("範囲・上限: " + p.Range);
        }

        return string.Join(" ／ ", parts);
    }

    private static int CountOccurrences(string normalizedText, string[] terms)
    {
        var total = 0;
        foreach (var term in terms)
        {
            var index = 0;
            while (true)
            {
                index = normalizedText.IndexOf(term, index, StringComparison.Ordinal);
                if (index < 0)
                {
                    break;
                }

                total++;
                index += term.Length;
            }
        }

        return total;
    }
}
