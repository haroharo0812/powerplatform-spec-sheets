namespace PpSpecViewer.Core;

/// <summary>パラメータ一覧の絞り込み条件。</summary>
public sealed class ParameterFilter
{
    /// <summary>区分コード（ENV 等）。null または空なら全区分。</summary>
    public string? Group { get; set; }

    /// <summary>キーワード（空白区切りの AND 条件）。</summary>
    public string? Keyword { get; set; }

    /// <summary>出典 ID（S-01 等）。指定すると、その出典を根拠とする行だけに絞る。</summary>
    public string? SourceId { get; set; }

    /// <summary>「非サポート」「変更不可」を含む行だけに絞る。</summary>
    public bool OnlyRestrictions { get; set; }
}

/// <summary>パラメータ一覧の検索・絞り込み。</summary>
public static class ParameterQuery
{
    private static readonly string[] RestrictionMarkers = ["【非サポート】", "【変更不可】"];

    public static IReadOnlyList<SpecParameter> Apply(
        IEnumerable<SpecParameter> parameters, ParameterFilter filter)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        ArgumentNullException.ThrowIfNull(filter);

        var terms = TextMatcher.SplitTerms(filter.Keyword);
        var result = new List<SpecParameter>();

        foreach (var p in parameters)
        {
            if (!string.IsNullOrEmpty(filter.Group) &&
                !string.Equals(p.Group, filter.Group, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (!string.IsNullOrEmpty(filter.SourceId) &&
                !p.Sources.Any(s => string.Equals(s, filter.SourceId, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            if (filter.OnlyRestrictions && !HasRestriction(p))
            {
                continue;
            }

            if (!TextMatcher.Matches(p.SearchText, terms))
            {
                continue;
            }

            result.Add(p);
        }

        return result;
    }

    /// <summary>「非サポート」「変更不可」の明示があるか。</summary>
    public static bool HasRestriction(SpecParameter parameter)
    {
        ArgumentNullException.ThrowIfNull(parameter);
        foreach (var marker in RestrictionMarkers)
        {
            if (parameter.Range.Contains(marker, StringComparison.Ordinal) ||
                parameter.Default.Contains(marker, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>区分ごとの件数を数える（区分コード → 件数）。</summary>
    public static IReadOnlyDictionary<string, int> CountByGroup(IEnumerable<SpecParameter> parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in parameters)
        {
            counts[p.Group] = counts.GetValueOrDefault(p.Group) + 1;
        }

        return counts;
    }
}
