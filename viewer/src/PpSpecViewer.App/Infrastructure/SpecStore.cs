using System.Diagnostics;
using System.Reflection;
using PpSpecViewer.Core;

namespace PpSpecViewer.App.Infrastructure;

/// <summary>埋め込みデータの読み込みと、関連文書（HTML／Word／Excel）の場所解決。</summary>
internal static class SpecStore
{
    internal static SpecData Load() =>
        SpecDataLoader.FromAssembly(Assembly.GetExecutingAssembly());

    /// <summary>埋め込みのアプリアイコン。読み込めない場合は null。</summary>
    internal static Icon? LoadAppIcon()
    {
        try
        {
            using var stream = Assembly.GetExecutingAssembly()
                .GetManifestResourceStream("PpSpecViewer.App.Resources.app.ico");
            return stream is null ? null : new Icon(stream);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    /// <summary>納品物のファイル名（表示名 → 実ファイル名）。</summary>
    internal static readonly (string Label, string FileName)[] Deliverables =
    [
        ("HTML 版 索引", "index.html"),
        ("HTML 版 技術仕様書", "01_technical_spec.html"),
        ("HTML 版 パラメータシート", "02_parameter_sheet.html"),
        ("HTML 版 出典一覧表", "03_source_list.html"),
        ("Word 版 技術仕様書", "01_Power_Platform技術仕様書.docx"),
        ("Excel 版 パラメータシート", "02_Power_Platformパラメータシート.xlsx"),
        ("Word 版 出典一覧表", "03_Power_Platform出典一覧表.docx"),
    ];

    /// <summary>実行ファイルの位置から上へ辿って納品物フォルダーを探す。</summary>
    internal static string? FindDeliverableFolder()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (var i = 0; i < 8 && dir is not null; i++, dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "01_technical_spec.html")))
            {
                return dir.FullName;
            }
        }

        return null;
    }

    /// <summary>納品物ファイルのフルパス。見つからない場合は null。</summary>
    internal static string? ResolveDeliverable(string fileName)
    {
        var folder = FindDeliverableFolder();
        if (folder is null)
        {
            return null;
        }

        var path = Path.Combine(folder, fileName);
        return File.Exists(path) ? path : null;
    }

    /// <summary>既定のアプリケーションで開く。</summary>
    internal static void OpenExternal(string pathOrUrl)
    {
        if (string.IsNullOrWhiteSpace(pathOrUrl))
        {
            return;
        }

        Process.Start(new ProcessStartInfo(pathOrUrl) { UseShellExecute = true });
    }
}
