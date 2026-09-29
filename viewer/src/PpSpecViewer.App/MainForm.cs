using PpSpecViewer.App.Infrastructure;
using PpSpecViewer.App.Views;
using PpSpecViewer.Core;
using PpSpecViewer.Core.Learn;

namespace PpSpecViewer.App;

/// <summary>タブで各表示を切り替えるメイン画面。</summary>
internal sealed class MainForm : Form
{
    private readonly SpecData _data;
    private readonly TabControl _tabs = new() { Dock = DockStyle.Fill, Padding = new Point(14, 5) };
    private readonly DashboardView _dashboard;
    private readonly SpecView _spec;
    private readonly ParameterView _parameters;
    private readonly SourceView _sources;
    private readonly SearchView _search;
    private readonly UpdateView _update;
    private readonly UpdateService _updateService;
    private readonly StatusStrip _status = new();
    private readonly ToolStripStatusLabel _statusLeft = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
    private readonly ToolStripStatusLabel _statusRight = new() { TextAlign = ContentAlignment.MiddleRight };

    internal MainForm(SpecData data, UpdateService? updateService = null)
    {
        _data = data ?? throw new ArgumentNullException(nameof(data));
        _updateService = updateService
            ?? new UpdateService(data, new LearnFetcher(), UpdateStore.CreateDefault());
        _dashboard = new DashboardView(data);
        _spec = new SpecView(data);
        _parameters = new ParameterView(data);
        _sources = new SourceView(data);
        _search = new SearchView(data);
        _update = new UpdateView(data, _updateService);

        Text = "Power Platform 調査結果ビューア　-　" + data.Meta.Title;
        var icon = SpecStore.LoadAppIcon();
        if (icon is not null)
        {
            Icon = icon;
        }
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(1024, 700);
        Size = new Size(1360, 880);
        BackColor = Theme.Canvas;
        Font = Theme.UiFont;
        KeyPreview = true;

        BuildLayout();
        WireEvents();
    }

    /// <summary>タブ枚数（表示確認用）。</summary>
    internal int GetTabCount() => _tabs.TabPages.Count;

    /// <summary>タブを選ぶ（表示確認用）。</summary>
    internal void SelectTab(int index)
    {
        if (index >= 0 && index < _tabs.TabPages.Count)
        {
            _tabs.SelectedIndex = index;
        }
    }

    /// <summary>章を開く（表示確認用）。</summary>
    internal void OpenChapter(int chapterNo)
    {
        _spec.ShowChapter(chapterNo);
        _tabs.SelectedIndex = 1;
    }

    /// <summary>パラメータを選ぶ（表示確認用）。</summary>
    internal void OpenParameter(string parameterId)
    {
        _parameters.FocusParameter(parameterId);
        _tabs.SelectedIndex = 2;
    }

    /// <summary>出典を選ぶ（表示確認用）。</summary>
    internal void OpenSource(string sourceId)
    {
        _sources.FocusSource(sourceId);
        _tabs.SelectedIndex = 3;
    }

    /// <summary>横断検索を実行する（表示確認用）。</summary>
    internal void RunSearch(string keyword)
    {
        _search.RunSearch(keyword);
        _tabs.SelectedIndex = 4;
    }

    private void BuildLayout()
    {
        AddTab("① ダッシュボード", _dashboard);
        AddTab("② 技術仕様書", _spec);
        AddTab("③ パラメータ一覧", _parameters);
        AddTab("④ 出典一覧", _sources);
        AddTab("⑤ 横断検索", _search);
        AddTab("⑥ 最新情報の取得", _update);

        _status.Items.Add(_statusLeft);
        _status.Items.Add(_statusRight);
        _statusLeft.Text = $"章 {_data.Meta.ChapterCount}　パラメータ {_data.Meta.ParameterCount}　出典 {_data.Meta.SourceCount}";
        _statusRight.Text = $"{_data.Meta.SpecDocNo} v{_data.Meta.Version}　参照日 {_data.Meta.ReferencedOn}";

        // Dock.Fill を最初に追加し、その上にメニューとステータスバーを重ねる。
        Controls.Add(_tabs);
        Controls.Add(_status);
        Controls.Add(BuildMenu());
    }

    private void AddTab(string title, Control view)
    {
        var page = new TabPage(title) { BackColor = Theme.Canvas, Padding = new Padding(0) };
        page.Controls.Add(view);
        _tabs.TabPages.Add(page);
    }

    private MenuStrip BuildMenu()
    {
        var menu = new MenuStrip { Font = Theme.UiFont };

        var file = new ToolStripMenuItem("ファイル(&F)");
        var openFolder = new ToolStripMenuItem("納品物フォルダーを開く(&O)");
        openFolder.Click += (_, _) =>
        {
            var folder = SpecStore.FindDeliverableFolder();
            if (folder is null)
            {
                MessageBox.Show(this, "納品物フォルダーが見つかりませんでした。", "納品物",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            SpecStore.OpenExternal(folder);
        };
        var exit = new ToolStripMenuItem("終了(&X)");
        exit.Click += (_, _) => Close();
        file.DropDownItems.Add(openFolder);
        file.DropDownItems.Add(new ToolStripSeparator());
        file.DropDownItems.Add(exit);

        var view = new ToolStripMenuItem("表示(&V)");
        for (var i = 0; i < _tabs.TabPages.Count; i++)
        {
            var index = i;
            var item = new ToolStripMenuItem(_tabs.TabPages[i].Text)
            {
                ShortcutKeys = Keys.Control | (Keys.D1 + i),
            };
            item.Click += (_, _) => _tabs.SelectedIndex = index;
            view.DropDownItems.Add(item);
        }

        var help = new ToolStripMenuItem("ヘルプ(&H)");
        var about = new ToolStripMenuItem("バージョン情報(&A)");
        about.Click += (_, _) => ShowAbout();
        help.DropDownItems.Add(about);

        menu.Items.Add(file);
        menu.Items.Add(view);
        menu.Items.Add(help);
        MainMenuStrip = menu;
        return menu;
    }

    private void WireEvents()
    {
        _dashboard.GroupSelected += code =>
        {
            _parameters.FilterByGroup(code);
            _tabs.SelectedIndex = 2;
        };
        _dashboard.ParameterSelected += id =>
        {
            _parameters.FocusParameter(id);
            _tabs.SelectedIndex = 2;
        };

        _parameters.SourceSelected += id =>
        {
            _sources.FocusSource(id);
            _tabs.SelectedIndex = 3;
        };

        _sources.ParameterSelected += id =>
        {
            _parameters.FocusParameter(id);
            _tabs.SelectedIndex = 2;
        };
        _sources.FilterParametersRequested += id =>
        {
            _parameters.FilterBySource(id);
            _tabs.SelectedIndex = 2;
        };

        _search.ChapterSelected += (no, keyword) =>
        {
            _spec.ShowChapter(no, keyword);
            _tabs.SelectedIndex = 1;
        };
        _search.ParameterSelected += id =>
        {
            _parameters.FocusParameter(id);
            _tabs.SelectedIndex = 2;
        };
        _search.SourceSelected += id =>
        {
            _sources.FocusSource(id);
            _tabs.SelectedIndex = 3;
        };

        _dashboard.UpdateCheckRequested += () => _tabs.SelectedIndex = 5;
        _update.ParameterSelected += id =>
        {
            _parameters.FocusParameter(id);
            _tabs.SelectedIndex = 2;
        };
        _update.ResultsChanged += ApplyUpdateResults;
        ApplyUpdateResults(_update.CurrentResults);

        _tabs.SelectedIndexChanged += (_, _) =>
            _statusLeft.Text = _tabs.SelectedIndex switch
            {
                0 => "調査結果の全体像。区分の棒グラフや重点事項をクリックすると該当の一覧へ移動します。",
                1 => "左の章立てを選ぶと本文を表示します。語句を入力して強調表示できます。",
                2 => "区分・キーワード・出典で絞り込めます。表示中の内容は CSV 出力できます。",
                3 => "出典から、その出典を根拠とするパラメータを逆引きできます。",
                4 => "技術仕様書・パラメータ・出典をまとめて検索します。",
                5 => "Microsoft Learn から出典ページの最新版を取得し、調査時点との差を確認します。",
                _ => "",
            };

        KeyDown += (_, e) =>
        {
            if (e.Control && e.KeyCode == Keys.F)
            {
                _tabs.SelectedIndex = 4;
                e.Handled = true;
            }
        };
    }

    /// <summary>取得結果を出典一覧とダッシュボードへ反映する。</summary>
    private void ApplyUpdateResults(IReadOnlyList<SourceUpdateResult> results)
    {
        var map = results.ToDictionary(r => r.SourceId, StringComparer.OrdinalIgnoreCase);
        foreach (var source in _data.Sources)
        {
            if (!map.TryGetValue(source.Id, out var result))
            {
                continue;
            }

            source.LatestUpdatedLabel = result.Status == SourceCheckStatus.NotChecked ? "" : result.LatestLabel;
            source.UpdateStatusLabel = result.Status == SourceCheckStatus.NotChecked ? "" : result.StatusLabel;
        }

        _sources.ApplyUpdateResults();
        _dashboard.ShowUpdateSummary(results, _updateService.LastRunAt);
        var updated = results.Count(r => r.Status == SourceCheckStatus.Updated);
        _statusRight.Text = updated > 0
            ? $"{_data.Meta.SpecDocNo} v{_data.Meta.Version}　更新あり {updated} 件"
            : $"{_data.Meta.SpecDocNo} v{_data.Meta.Version}　参照日 {_data.Meta.ReferencedOn}";
    }

    private void ShowAbout()
    {
        var meta = _data.Meta;
        MessageBox.Show(
            this,
            $"""
             {meta.Title}

             技術仕様書　　　{meta.SpecDocNo}（{meta.ChapterCount} 章）
             パラメータシート　{meta.ParamDocNo}（{meta.ParameterCount} 件 ／ {meta.GroupCount} 区分）
             出典一覧表　　　{meta.SourceDocNo}（{meta.SourceCount} 件）

             版数　　{meta.Version}
             作成日　{meta.CreatedOn}
             参照日　{meta.ReferencedOn}

             収録データは HTML 版・Word 版・Excel 版と同一です。
             """,
            "バージョン情報",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);
    }
}
