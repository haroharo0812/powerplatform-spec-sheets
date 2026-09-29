using System.Text.Json.Serialization;

namespace PpSpecViewer.Core;

/// <summary>調査結果（技術仕様書・パラメータシート・出典一覧表）の全データ。</summary>
public sealed class SpecData
{
    public SpecMeta Meta { get; set; } = new();
    public List<GroupInfo> Groups { get; set; } = [];
    public List<KeyPoint> KeyPoints { get; set; } = [];
    public List<Chapter> Chapters { get; set; } = [];
    public List<SpecParameter> Parameters { get; set; } = [];
    public List<SpecSource> Sources { get; set; } = [];

    /// <summary>章表示に使う CSS（HTML 版と同一）。</summary>
    public string Css { get; set; } = "";

    /// <summary>出典 ID から出典を引く。見つからない場合は null。</summary>
    public SpecSource? FindSource(string id) =>
        Sources.FirstOrDefault(s => string.Equals(s.Id, id, StringComparison.OrdinalIgnoreCase));

    /// <summary>パラメータ ID からパラメータを引く。見つからない場合は null。</summary>
    public SpecParameter? FindParameter(string id) =>
        Parameters.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));

    /// <summary>章番号から章を引く。見つからない場合は null。</summary>
    public Chapter? FindChapter(int no) => Chapters.FirstOrDefault(c => c.No == no);
}

public sealed class SpecMeta
{
    public string Title { get; set; } = "";
    public string SpecDocNo { get; set; } = "";
    public string ParamDocNo { get; set; } = "";
    public string SourceDocNo { get; set; } = "";
    public string Version { get; set; } = "";
    public string CreatedOn { get; set; } = "";
    public string ReferencedOn { get; set; } = "";
    public int ChapterCount { get; set; }
    public int ParameterCount { get; set; }
    public int SourceCount { get; set; }
    public int GroupCount { get; set; }
}

/// <summary>パラメータ区分（ENV／DV／APP…）。</summary>
public sealed class GroupInfo
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public int Count { get; set; }
    public string Summary { get; set; } = "";
}

/// <summary>設計時にとくに注意すべき事項。</summary>
public sealed class KeyPoint
{
    public List<string> Ids { get; set; } = [];
    public string Text { get; set; } = "";
}

/// <summary>技術仕様書の章。</summary>
public sealed class Chapter
{
    public int No { get; set; }
    public string Title { get; set; } = "";
    public string Anchor { get; set; } = "";
    public List<ChapterSection> Sections { get; set; } = [];

    /// <summary>章本文の HTML 断片。</summary>
    public string Html { get; set; } = "";

    /// <summary>検索用のプレーンテキスト。</summary>
    public string Text { get; set; } = "";
}

public sealed class ChapterSection
{
    /// <summary>2 = 節（h3）、3 = 項（h4）。</summary>
    public int Level { get; set; }
    public string Title { get; set; } = "";
    public string Anchor { get; set; } = "";
}

/// <summary>パラメータシートの 1 行。</summary>
public sealed class SpecParameter
{
    public int No { get; set; }
    public string Id { get; set; } = "";
    public string Group { get; set; } = "";
    public string GroupName { get; set; } = "";
    public string Name { get; set; } = "";
    public string Default { get; set; } = "";
    public string Range { get; set; } = "";
    public string Unit { get; set; } = "";
    public string Scope { get; set; } = "";

    /// <summary>出典 ID の原文（例: "S-01, S-02"）。</summary>
    public string SourceText { get; set; } = "";

    public List<string> Sources { get; set; } = [];

    /// <summary>検索対象を 1 本につないだ文字列。</summary>
    [JsonIgnore]
    public string SearchText =>
        _searchText ??= string.Join(" ", Id, GroupName, Name, Default, Range, Unit, Scope, SourceText);

    private string? _searchText;
}

/// <summary>出典一覧表の 1 件。</summary>
public sealed class SpecSource
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string Publisher { get; set; } = "";
    public string Updated { get; set; } = "";
    public string Url { get; set; } = "";
    public string References { get; set; } = "";

    /// <summary>この出典を根拠にしているパラメータ ID。</summary>
    public List<string> UsedBy { get; set; } = [];

    /// <summary>最新情報の取得で分かった更新日（表示用。保存データには含めない）。</summary>
    [JsonIgnore]
    public string LatestUpdatedLabel { get; set; } = "";

    /// <summary>最新情報の取得結果（表示用）。</summary>
    [JsonIgnore]
    public string UpdateStatusLabel { get; set; } = "";

    [JsonIgnore]
    public string SearchText =>
        _searchText ??= string.Join(" ", Id, Title, Description, Publisher, Updated, Url, References);

    private string? _searchText;
}
