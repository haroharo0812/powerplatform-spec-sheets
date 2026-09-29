using PpSpecViewer.App;
using PpSpecViewer.Core.Learn;

namespace PpSpecViewer.Tests;

/// <summary>画面が例外なく組み立てられ、タブ切り替えと画面遷移が動くことを確認する。</summary>
public class UiSmokeTests
{
    [Fact]
    public void 全タブを表示しても例外が出ない()
    {
        RunOnStaThread(() =>
        {
            using var form = NewForm(out var temp);
            using var _ = temp;
            form.Show();
            Application.DoEvents();

            Assert.Equal(6, form.GetTabCount());
            for (var i = 0; i < form.GetTabCount(); i++)
            {
                form.SelectTab(i);
                Application.DoEvents();
            }

            form.Close();
        });
    }

    [Fact]
    public void 章とパラメータと出典へ移動できる()
    {
        RunOnStaThread(() =>
        {
            using var form = NewForm(out var temp);
            using var _ = temp;
            form.Show();
            Application.DoEvents();

            form.OpenChapter(4);
            Application.DoEvents();
            form.OpenParameter("DV-001");
            Application.DoEvents();
            form.OpenSource("S-31");
            Application.DoEvents();

            form.Close();
        });
    }

    [Fact]
    public void 横断検索を実行しても例外が出ない()
    {
        RunOnStaThread(() =>
        {
            using var form = NewForm(out var temp);
            using var _ = temp;
            form.Show();
            Application.DoEvents();

            form.RunSearch("行サイズ");
            Application.DoEvents();
            form.RunSearch("");
            Application.DoEvents();

            form.Close();
        });
    }

    /// <summary>ネットワークへ出ないよう、取得役を差し替えた画面を作る。</summary>
    private static MainForm NewForm(out TempFolder temp)
    {
        temp = new TempFolder();
        var service = new UpdateService(
            TestData.Data, new OfflineLearnClient(), new UpdateStore(temp.Path));
        return new MainForm(TestData.Data, service);
    }

    private sealed class OfflineLearnClient : ILearnClient
    {
        public Task<LearnFetchResult> GetAsync(string url, CancellationToken cancellationToken) =>
            Task.FromResult(LearnFetchResult.Fail(0, "テストでは取得しません。"));
    }

    /// <summary>WinForms は STA スレッドでしか動かないため、専用スレッドで実行する。</summary>
    private static void RunOnStaThread(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        // WebView2 の初期化を含むため、負荷が高いときのために余裕を持たせる。
        Assert.True(thread.Join(TimeSpan.FromMinutes(3)), "画面の表示が時間内に終わりませんでした。");

        if (failure is not null)
        {
            throw new InvalidOperationException("画面の組み立てで例外が発生しました。", failure);
        }
    }
}
