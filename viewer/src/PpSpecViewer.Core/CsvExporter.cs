using System.Text;

namespace PpSpecViewer.Core;

/// <summary>表示中の一覧を CSV（Excel で開ける UTF-8 BOM 付き）に書き出す。</summary>
public static class CsvExporter
{
    public static readonly string[] ParameterHeader =
    [
        "No", "区分", "区分名", "パラメータID", "パラメータ", "既定値",
        "設定可能範囲・上限", "単位", "適用スコープ", "出典ID",
    ];

    public static readonly string[] SourceHeader =
    [
        "出典ID", "文書タイトル", "内容", "発行者・サイト", "文書更新日", "URL", "主な参照箇所",
    ];

    public static string ToCsv(IEnumerable<SpecParameter> parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        var sb = new StringBuilder();
        sb.Append(JoinRow(ParameterHeader));
        foreach (var p in parameters)
        {
            sb.Append(JoinRow([
                p.No.ToString(), p.Group, p.GroupName, p.Id, p.Name, p.Default,
                p.Range, p.Unit, p.Scope, p.SourceText,
            ]));
        }

        return sb.ToString();
    }

    public static string ToCsv(IEnumerable<SpecSource> sources)
    {
        ArgumentNullException.ThrowIfNull(sources);
        var sb = new StringBuilder();
        sb.Append(JoinRow(SourceHeader));
        foreach (var s in sources)
        {
            sb.Append(JoinRow([
                s.Id, s.Title, s.Description, s.Publisher, s.Updated, s.Url, s.References,
            ]));
        }

        return sb.ToString();
    }

    /// <summary>UTF-8 BOM 付きで保存する（Excel の文字化けを避けるため）。</summary>
    public static void Save(string path, string csv)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        File.WriteAllText(path, csv, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    private static string JoinRow(IReadOnlyList<string> values)
    {
        var sb = new StringBuilder();
        for (var i = 0; i < values.Count; i++)
        {
            if (i > 0)
            {
                sb.Append(',');
            }

            sb.Append(Escape(values[i]));
        }

        sb.Append("\r\n");
        return sb.ToString();
    }

    private static string Escape(string? value)
    {
        var text = value ?? "";
        if (text.IndexOfAny([',', '"', '\r', '\n']) < 0)
        {
            return text;
        }

        return "\"" + text.Replace("\"", "\"\"") + "\"";
    }
}
