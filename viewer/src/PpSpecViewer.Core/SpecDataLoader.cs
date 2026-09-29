using System.Reflection;
using System.Text.Json;

namespace PpSpecViewer.Core;

/// <summary>調査結果データ（spec-data.json）の読み込み。</summary>
public static class SpecDataLoader
{
    /// <summary>埋め込みリソースの論理名。</summary>
    public const string ResourceName = "PpSpecViewer.App.Resources.spec-data.json";

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    public static SpecData FromJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("データが空です。");
        }

        var data = JsonSerializer.Deserialize<SpecData>(json, Options)
                   ?? throw new InvalidDataException("データを解釈できませんでした。");
        Validate(data);
        return data;
    }

    public static SpecData FromStream(Stream stream)
    {
        using var reader = new StreamReader(stream);
        return FromJson(reader.ReadToEnd());
    }

    public static SpecData FromFile(string path) => FromJson(File.ReadAllText(path));

    /// <summary>指定アセンブリの埋め込みリソースから読み込む。</summary>
    public static SpecData FromAssembly(Assembly assembly, string resourceName = ResourceName)
    {
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new FileNotFoundException(
                $"埋め込みリソース '{resourceName}' が見つかりません。", resourceName);
        return FromStream(stream);
    }

    private static void Validate(SpecData data)
    {
        if (data.Chapters.Count == 0)
        {
            throw new InvalidDataException("章データが含まれていません。");
        }

        if (data.Parameters.Count == 0)
        {
            throw new InvalidDataException("パラメータデータが含まれていません。");
        }

        if (data.Sources.Count == 0)
        {
            throw new InvalidDataException("出典データが含まれていません。");
        }
    }
}
