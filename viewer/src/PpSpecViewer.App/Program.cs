using PpSpecViewer.App.Infrastructure;

namespace PpSpecViewer.App;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.SetDefaultFont(Theme.UiFont);

        try
        {
            var data = SpecStore.Load();
            Application.Run(new MainForm(data));
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "調査結果データの読み込みに失敗しました。" + Environment.NewLine + Environment.NewLine + ex.Message,
                "Power Platform 調査結果ビューア",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }
}
