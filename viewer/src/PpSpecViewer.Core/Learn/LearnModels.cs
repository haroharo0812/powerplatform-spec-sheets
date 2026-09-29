namespace PpSpecViewer.Core.Learn;

/// <summary>Microsoft Learn から取得した記事のスナップショット。</summary>
public sealed class LearnArticle
{
    public string SourceId { get; set; } = "";
    public string Url { get; set; } = "";
    public string Title { get; set; } = "";

    /// <summary>記事の内容更新日（meta name="ms.date"）。</summary>
    public string MsDate { get; set; } = "";

    /// <summary>公開反映日時（meta name="updated_at"）。</summary>
    public string UpdatedAt { get; set; } = "";

    /// <summary>原典（GitHub）の URL（meta name="original_content_git_url"）。</summary>
    public string OriginalGitUrl { get; set; } = "";

    public string Service { get; set; } = "";

    /// <summary>本文のプレーンテキスト。</summary>
    public string Text { get; set; } = "";

    /// <summary>本文テキストの SHA-256（変更検知用）。</summary>
    public string TextHash { get; set; } = "";

    public int LineCount { get; set; }

    public DateTimeOffset FetchedAt { get; set; }
}

/// <summary>1 件の取得結果。</summary>
public sealed record LearnFetchResult(bool Success, int StatusCode, string? Html, string? Error)
{
    public static LearnFetchResult Ok(int status, string html) => new(true, status, html, null);

    public static LearnFetchResult Fail(int status, string error) => new(false, status, null, error);
}

/// <summary>出典ページの状態。</summary>
public enum SourceCheckStatus
{
    /// <summary>まだ取得していない。</summary>
    NotChecked,

    /// <summary>調査時点から変わっていない。</summary>
    Unchanged,

    /// <summary>調査時点より新しい版になっている。</summary>
    Updated,

    /// <summary>取得に失敗した。</summary>
    Failed,
}

/// <summary>パラメータに記録した数値が、最新の本文にまだ存在するか。</summary>
public sealed class ParameterValueCheck
{
    public string ParameterId { get; set; } = "";
    public string ParameterName { get; set; } = "";

    /// <summary>照合した数値（「8,060」「40,000」など）。</summary>
    public List<string> CheckedValues { get; set; } = [];

    /// <summary>最新の本文で見つからなかった数値。</summary>
    public List<string> MissingValues { get; set; } = [];

    public bool HasNumericValue => CheckedValues.Count > 0;

    public bool AllFound => MissingValues.Count == 0;

    public string Summary => !HasNumericValue
        ? "数値なし"
        : AllFound ? "一致" : "要確認: " + string.Join(" / ", MissingValues);
}

/// <summary>出典 1 件分の更新確認結果。</summary>
public sealed class SourceUpdateResult
{
    public string SourceId { get; set; } = "";
    public string Title { get; set; } = "";
    public string Url { get; set; } = "";

    public SourceCheckStatus Status { get; set; } = SourceCheckStatus.NotChecked;

    /// <summary>調査時に記録した文書更新日（spec-data の値）。</summary>
    public string RecordedUpdated { get; set; } = "";

    public string LatestMsDate { get; set; } = "";
    public string LatestUpdatedAt { get; set; } = "";
    public DateTimeOffset? FetchedAt { get; set; }
    public string? Error { get; set; }

    /// <summary>前回取得分との差分行数（前回が無い場合は 0）。</summary>
    public int ChangedLines { get; set; }

    public bool HasPreviousSnapshot { get; set; }

    /// <summary>この出典を根拠にしているパラメータ。</summary>
    public List<string> AffectedParameterIds { get; set; } = [];

    /// <summary>記録値と最新本文の照合結果。</summary>
    public List<ParameterValueCheck> ValueChecks { get; set; } = [];

    /// <summary>照合で「見つからない数値」があったパラメータ数。</summary>
    public int ValueMismatchCount => ValueChecks.Count(v => v.HasNumericValue && !v.AllFound);

    public string StatusLabel => Status switch
    {
        SourceCheckStatus.Unchanged => "変更なし",
        SourceCheckStatus.Updated => "更新あり",
        SourceCheckStatus.Failed => "取得失敗",
        _ => "未取得",
    };

    /// <summary>一覧表示用（最新更新日）。</summary>
    public string LatestLabel => Status switch
    {
        SourceCheckStatus.Failed => "－",
        SourceCheckStatus.NotChecked => "－",
        _ => string.IsNullOrEmpty(LatestUpdatedAt)
            ? LatestMsDate
            : $"{LatestMsDate}（{LatestUpdatedAt}）",
    };
}

/// <summary>取得の進捗。</summary>
public sealed record UpdateProgress(int Done, int Total, string SourceId, string Message);
