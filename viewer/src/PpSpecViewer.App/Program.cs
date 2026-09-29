using System.Runtime.InteropServices;
using PpSpecViewer.App.Infrastructure;
using PpSpecViewer.Core.Learn;

namespace PpSpecViewer.App;

internal static class Program
{
    // LibraryImport は AllowUnsafeBlocks を要求するため、ここは DllImport を使う。
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AttachConsole(int processId);

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Any(a => string.Equals(a, "--check-updates", StringComparison.OrdinalIgnoreCase)))
        {
            return RunUpdateCheck(args);
        }

        ApplicationConfiguration.Initialize();
        Application.SetDefaultFont(Theme.UiFont);

        try
        {
            var data = SpecStore.Load();
            Application.Run(new MainForm(data));
            return 0;
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "調査結果データの読み込みに失敗しました。" + Environment.NewLine + Environment.NewLine + ex.Message,
                "Power Platform 調査結果ビューア",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return 1;
        }
    }

    /// <summary>
    /// 画面を出さずに最新情報の取得だけを行う（定期確認やバッチ向け）。
    ///   PpSpecViewer.exe --check-updates [--limit N]
    /// </summary>
    private static int RunUpdateCheck(string[] args)
    {
        AttachConsole(-1);   // 呼び出し元のコンソールへ出力する

        try
        {
            var limit = ReadLimit(args);
            var data = SpecStore.Load();
            var store = UpdateStore.CreateDefault();
            using var fetcher = new LearnFetcher();
            var service = new UpdateService(data, fetcher, store);

            var targets = limit is null ? data.Sources : data.Sources.Take(limit.Value).ToList();
            Console.WriteLine();
            Console.WriteLine($"Microsoft Learn から出典 {targets.Count} 件を確認します（保存先: {store.RootFolder}）");

            var progress = new Progress<UpdateProgress>(p =>
                Console.WriteLine($"  [{p.Done,3}/{p.Total}] {p.SourceId,-6} {p.Message}"));
            var results = service.RunAsync(targets, progress).GetAwaiter().GetResult();

            var updated = results.Count(r => r.Status == SourceCheckStatus.Updated);
            var failed = results.Count(r => r.Status == SourceCheckStatus.Failed);
            var mismatch = results.Sum(r => r.ValueMismatchCount);

            Console.WriteLine();
            Console.WriteLine($"更新あり {updated} 件／変更なし {results.Count - updated - failed} 件／取得失敗 {failed} 件");
            Console.WriteLine($"記録値が最新本文に見つからないパラメータ: {mismatch} 件");

            foreach (var r in results.Where(r => r.Status == SourceCheckStatus.Updated || r.ValueMismatchCount > 0))
            {
                Console.WriteLine();
                Console.WriteLine($"{r.SourceId}  {r.Title}");
                Console.WriteLine($"  記録: {r.RecordedUpdated}  →  最新: {r.LatestLabel}  [{r.StatusLabel}]");
                if (r.HasPreviousSnapshot)
                {
                    Console.WriteLine($"  前回取得との差分: {r.ChangedLines} 行");
                }

                foreach (var check in r.ValueChecks.Where(v => v.HasNumericValue && !v.AllFound))
                {
                    Console.WriteLine($"  要確認 {check.ParameterId} {check.ParameterName}: {string.Join(" / ", check.MissingValues)}");
                }
            }

            foreach (var r in results.Where(r => r.Status == SourceCheckStatus.Failed))
            {
                Console.WriteLine($"取得失敗 {r.SourceId}: {r.Error}");
            }

            return failed > 0 ? 2 : 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine("エラー: " + ex.Message);
            return 1;
        }
    }

    private static int? ReadLimit(string[] args)
    {
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], "--limit", StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(args[i + 1], out var value) && value > 0)
            {
                return value;
            }
        }

        return null;
    }
}
