using PpSpecViewer.Core;

namespace PpSpecViewer.Tests;

/// <summary>テストで使う調査結果データ（実際の spec-data.json）。</summary>
internal static class TestData
{
    private static readonly Lazy<SpecData> Lazy = new(() => SpecDataLoader.FromFile(FindJsonPath()));

    internal static SpecData Data => Lazy.Value;

    internal static string FindJsonPath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (var i = 0; i < 10 && dir is not null; i++, dir = dir.Parent)
        {
            var candidate = Path.Combine(
                dir.FullName, "src", "PpSpecViewer.App", "Resources", "spec-data.json");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException("spec-data.json が見つかりません。");
    }
}
