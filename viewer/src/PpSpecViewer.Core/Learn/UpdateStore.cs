using System.Text.Json;
using System.Text.Json.Serialization;

namespace PpSpecViewer.Core.Learn;

/// <summary>取得結果の保存先（JSON ファイル）。</summary>
public sealed class UpdateStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public UpdateStore(string rootFolder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootFolder);
        RootFolder = rootFolder;
        ArticleFolder = Path.Combine(rootFolder, "articles");
    }

    /// <summary>既定の保存先（%LOCALAPPDATA%\PpSpecViewer\learn）。</summary>
    public static UpdateStore CreateDefault() => new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "PpSpecViewer", "learn"));

    public string RootFolder { get; }

    public string ArticleFolder { get; }

    public string IndexPath => Path.Combine(RootFolder, "index.json");

    public string ArticlePath(string sourceId) =>
        Path.Combine(ArticleFolder, Sanitize(sourceId) + ".json");

    public string PreviousArticlePath(string sourceId) =>
        Path.Combine(ArticleFolder, Sanitize(sourceId) + ".prev.json");

    public string TextPath(string sourceId) =>
        Path.Combine(ArticleFolder, Sanitize(sourceId) + ".txt");

    public void EnsureFolders()
    {
        Directory.CreateDirectory(RootFolder);
        Directory.CreateDirectory(ArticleFolder);
    }

    /// <summary>最新の記事スナップショットを保存する（内容が変わっていれば前回分を残す）。</summary>
    public void SaveArticle(LearnArticle article)
    {
        ArgumentNullException.ThrowIfNull(article);
        EnsureFolders();

        var path = ArticlePath(article.SourceId);
        var previous = LoadArticle(article.SourceId);
        if (previous is not null &&
            !string.Equals(previous.TextHash, article.TextHash, StringComparison.Ordinal))
        {
            File.WriteAllText(PreviousArticlePath(article.SourceId),
                JsonSerializer.Serialize(previous, Options));
        }

        File.WriteAllText(path, JsonSerializer.Serialize(article, Options));

        // 本文はそのまま読めるようにテキストでも残す。
        File.WriteAllText(TextPath(article.SourceId), article.Text);
    }

    public LearnArticle? LoadArticle(string sourceId) => Read<LearnArticle>(ArticlePath(sourceId));

    public LearnArticle? LoadPreviousArticle(string sourceId) =>
        Read<LearnArticle>(PreviousArticlePath(sourceId));

    /// <summary>確認結果の一覧を保存する。</summary>
    public void SaveIndex(UpdateIndex index)
    {
        ArgumentNullException.ThrowIfNull(index);
        EnsureFolders();
        File.WriteAllText(IndexPath, JsonSerializer.Serialize(index, Options));
    }

    public UpdateIndex? LoadIndex() => Read<UpdateIndex>(IndexPath);

    private static T? Read<T>(string path)
        where T : class
    {
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string Sanitize(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var chars = name.Select(c => invalid.Contains(c) ? '_' : c).ToArray();
        return new string(chars);
    }
}

/// <summary>前回の確認結果（一覧）。</summary>
public sealed class UpdateIndex
{
    public DateTimeOffset? LastRunAt { get; set; }

    /// <summary>照合の基準にした調査版（spec-data の参照日）。</summary>
    public string BaselineReferencedOn { get; set; } = "";

    public List<SourceUpdateResult> Results { get; set; } = [];
}
