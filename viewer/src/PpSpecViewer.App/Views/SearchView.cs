using PpSpecViewer.App.Controls;
using PpSpecViewer.App.Infrastructure;
using PpSpecViewer.Core;

namespace PpSpecViewer.App.Views;

/// <summary>技術仕様書・パラメータ・出典を横断して検索する。</summary>
internal sealed class SearchView : UserControl
{
    private readonly SpecData _data;
    private readonly TextBox _keywordBox = UiFactory.Search("検索語（空白区切りで AND 検索）", 360);
    private readonly CheckBox _chapters = Check("技術仕様書");
    private readonly CheckBox _parameters = Check("パラメータ");
    private readonly CheckBox _sources = Check("出典");
    private readonly ListView _list = new()
    {
        Dock = DockStyle.Fill,
        View = View.Details,
        FullRowSelect = true,
        GridLines = false,
        HideSelection = false,
        Font = Theme.UiFont,
        BorderStyle = BorderStyle.None,
    };

    private readonly Label _count = UiFactory.Text("検索語を入力してください。", Theme.UiFont, Theme.InkSub);
    private IReadOnlyList<SearchHit> _hits = [];

    internal SearchView(SpecData data)
    {
        _data = data ?? throw new ArgumentNullException(nameof(data));
        Dock = DockStyle.Fill;
        BackColor = Theme.Canvas;
        BuildLayout();
    }

    internal event Action<int, string>? ChapterSelected;

    internal event Action<string>? ParameterSelected;

    internal event Action<string>? SourceSelected;

    private static CheckBox Check(string text) => new()
    {
        Text = text,
        Checked = true,
        AutoSize = true,
        Margin = new Padding(0, 6, 12, 0),
    };

    private void BuildLayout()
    {
        var host = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface, Padding = new Padding(0) };
        host.Controls.Add(_list);
        Controls.Add(host);
        Controls.Add(BuildToolbar());

        _list.Columns.Add("種別", 90);
        _list.Columns.Add("ID", 110);
        _list.Columns.Add("見出し", 300);
        _list.Columns.Add("該当箇所", 620);
        _list.DoubleClick += (_, _) => OpenSelected();
        _list.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                OpenSelected();
            }
        };
    }

    private Control BuildToolbar()
    {
        var bar = new Panel { Dock = DockStyle.Top, Height = 66, BackColor = Theme.Canvas, Padding = new Padding(8, 8, 8, 4) };

        var line1 = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 32, WrapContents = false };
        _keywordBox.Margin = new Padding(0, 2, 8, 0);
        _keywordBox.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                Run();
            }
        };

        var run = UiFactory.Action("検索", 90);
        run.Margin = new Padding(0, 1, 16, 0);
        run.Click += (_, _) => Run();

        line1.Controls.Add(_keywordBox);
        line1.Controls.Add(run);
        line1.Controls.Add(_chapters);
        line1.Controls.Add(_parameters);
        line1.Controls.Add(_sources);

        var line2 = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 24, WrapContents = false };
        _count.Margin = new Padding(4, 4, 0, 0);
        var hint = UiFactory.Text("　（行をダブルクリックすると該当のタブへ移動します）", Theme.SmallFont, Theme.InkSub);
        hint.Margin = new Padding(0, 5, 0, 0);
        line2.Controls.Add(_count);
        line2.Controls.Add(hint);

        bar.Controls.Add(line2);
        bar.Controls.Add(line1);
        return bar;
    }

    private void Run()
    {
        var keyword = _keywordBox.Text;
        _hits = CrossSearch.Search(_data, keyword, _chapters.Checked, _parameters.Checked, _sources.Checked);

        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var hit in _hits)
        {
            var item = new ListViewItem(hit.KindLabel) { Tag = hit };
            item.SubItems.Add(hit.Key);
            item.SubItems.Add(hit.Title);
            item.SubItems.Add(hit.Snippet);
            item.UseItemStyleForSubItems = false;
            item.SubItems[0].ForeColor = hit.Kind switch
            {
                HitKind.Chapter => Theme.Accent,
                HitKind.Parameter => Color.FromArgb(0x1F, 0x6B, 0x3B),
                _ => Color.FromArgb(0x8F, 0x2B, 0x2B),
            };
            _list.Items.Add(item);
        }

        _list.EndUpdate();

        if (string.IsNullOrWhiteSpace(keyword))
        {
            _count.Text = "検索語を入力してください。";
        }
        else
        {
            var chapters = _hits.Count(h => h.Kind == HitKind.Chapter);
            var parameters = _hits.Count(h => h.Kind == HitKind.Parameter);
            var sources = _hits.Count(h => h.Kind == HitKind.Source);
            _count.Text = $"{_hits.Count} 件（技術仕様書 {chapters} ／ パラメータ {parameters} ／ 出典 {sources}）";
        }
    }

    private void OpenSelected()
    {
        if (_list.SelectedItems.Count == 0 || _list.SelectedItems[0].Tag is not SearchHit hit)
        {
            return;
        }

        switch (hit.Kind)
        {
            case HitKind.Chapter:
                ChapterSelected?.Invoke(hit.ChapterNo, _keywordBox.Text);
                break;
            case HitKind.Parameter:
                ParameterSelected?.Invoke(hit.Key);
                break;
            case HitKind.Source:
                SourceSelected?.Invoke(hit.Key);
                break;
        }
    }

    /// <summary>外部から検索語を渡して実行する。</summary>
    internal void RunSearch(string keyword)
    {
        _keywordBox.Text = keyword;
        Run();
        _keywordBox.Focus();
        _keywordBox.SelectionStart = _keywordBox.TextLength;
    }
}
