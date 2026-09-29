using PpSpecViewer.App;

namespace PpSpecViewer.Tests;

/// <summary>画面が例外なく組み立てられ、タブ切り替えと画面遷移が動くことを確認する。</summary>
public class UiSmokeTests
{
    [Fact]
    public void 全タブを表示しても例外が出ない()
    {
        RunOnStaThread(() =>
        {
            using var form = new MainForm(TestData.Data);
            form.Show();
            Application.DoEvents();

            Assert.Equal(5, form.GetTabCount());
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
            using var form = new MainForm(TestData.Data);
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
            using var form = new MainForm(TestData.Data);
            form.Show();
            Application.DoEvents();

            form.RunSearch("行サイズ");
            Application.DoEvents();
            form.RunSearch("");
            Application.DoEvents();

            form.Close();
        });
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
