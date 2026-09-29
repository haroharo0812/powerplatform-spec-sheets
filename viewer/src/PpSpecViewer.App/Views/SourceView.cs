using System.ComponentModel;
using PpSpecViewer.App.Controls;
using PpSpecViewer.App.Infrastructure;
using PpSpecViewer.Core;

namespace PpSpecViewer.App.Views;

/// <summary>出典一覧と、その出典を根拠にしているパラメータの逆引き。</summary>
internal sealed class SourceView : UserControl
{
    private readonly SpecData _data;
    private readonly DataGridView _grid = UiFactory.Grid();
    private readonly BindingList<SpecSource> _rows = [];
    private readonly TextBox _keywordBox = UiFactory.Search("キーワード（タイトル・内容・URL）", 300);
    private readonly Label _count = UiFactory.Text("", Theme.UiFont, Theme.InkSub);
    private readonly SplitContainer _split = new()
    {
        Dock = DockStyle.Fill,
        Orientation = Orientation.Horizontal,
        BorderStyle = BorderStyle.None,
    };

    private readonly TextBox _title = ReadOnlyBox(Theme.HeadFont, 24);
    private readonly TextBox _description = ReadOnlyBox(Theme.UiFont, 42);
    private readonly TextBox _meta = ReadOnlyBox(Theme.UiFont, 20);
    private readonly LinkLabel _url = new()
    {
        AutoSize = false,
        Height = 20,
        Dock = DockStyle.Top,
        LinkColor = Theme.Link,
        Font = Theme.UiFont,
    };

    private readonly TextBox _references = ReadOnlyBox(Theme.UiFont, 38);
    private readonly ListBox _usedBy = new()
    {
        Dock = DockStyle.Fill,
        Font = Theme.MonoFont,
        BorderStyle = BorderStyle.FixedSingle,
        IntegralHeight = false,
    };

    private bool _splitInitialized;
    private SpecSource? _current;

    internal SourceView(SpecData data)
    {
        _data = data ?? throw new ArgumentNullException(nameof(data));
        Dock = DockStyle.Fill;
        BackColor = Theme.Canvas;
        BuildLayout();
        ApplyFilter();
    }

    /// <summary>パラメータ ID が選ばれたとき。</summary>
    internal event Action<string>? ParameterSelected;

    /// <summary>この出典で絞り込んだ一覧を見たいとき。</summary>
    internal event Action<string>? FilterParametersRequested;

    private void BuildLayout()
    {
        Controls.Add(_split);
        Controls.Add(BuildToolbar());

        _grid.DataSource = _rows;
        _grid.Columns.AddRange(
            UiFactory.Column("出典ID", nameof(SpecSource.Id), 70, font: Theme.MonoFont),
            UiFactory.Column("文書タイトル（原題）", nameof(SpecSource.Title), 330),
            UiFactory.Column("発行者・サイト", nameof(SpecSource.Publisher), 150),
            UiFactory.Column("文書更新日", nameof(SpecSource.Updated), 150),
            UiFactory.Column("最新の更新日", nameof(SpecSource.LatestUpdatedLabel), 150),
            UiFactory.Column("取得状態", nameof(SpecSource.UpdateStatusLabel), 80),
            UiFactory.Column("主な参照箇所", nameof(SpecSource.References), 300, fill: true));
        _grid.SelectionChanged += (_, _) => ShowDetail(_grid.CurrentRow?.DataBoundItem as SpecSource);
        _grid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0 && _current is not null && !string.IsNullOrWhiteSpace(_current.Url))
            {
                SpecStore.OpenExternal(_current.Url);
            }
        };

        _split.Panel1.Controls.Add(_grid);
        _split.Panel1.BackColor = Theme.Surface;
        _split.Panel2.Controls.Add(BuildDetail());
        _split.Panel2.BackColor = Theme.Surface;
        _split.SizeChanged += (_, _) =>
        {
            if (_splitInitialized)
            {
                return;
            }

            _splitInitialized = UiFactory.TrySetSplitterDistance(_split, 0.5, 180, 700);
        };
    }

    private Control BuildToolbar()
    {
        var bar = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = Theme.Canvas, Padding = new Padding(8, 6, 8, 4) };
        var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };

        _keywordBox.Margin = new Padding(0, 2, 10, 0);
        _keywordBox.TextChanged += (_, _) => ApplyFilter();

        var open = UiFactory.Action("URL を開く", 110);
        open.Margin = new Padding(0, 1, 8, 0);
        open.Click += (_, _) =>
        {
            if (_current is not null && !string.IsNullOrWhiteSpace(_current.Url))
            {
                SpecStore.OpenExternal(_current.Url);
            }
        };

        var filter = UiFactory.Action("この出典のパラメータを見る", 180);
        filter.Margin = new Padding(0, 1, 8, 0);
        filter.Click += (_, _) =>
        {
            if (_current is not null)
            {
                FilterParametersRequested?.Invoke(_current.Id);
            }
        };

        var csv = UiFactory.Action("CSV 出力", 100);
        csv.Margin = new Padding(0, 1, 12, 0);
        csv.Click += (_, _) => ExportCsv();

        _count.Margin = new Padding(0, 6, 0, 0);

        flow.Controls.Add(_keywordBox);
        flow.Controls.Add(open);
        flow.Controls.Add(filter);
        flow.Controls.Add(csv);
        flow.Controls.Add(_count);
        bar.Controls.Add(flow);
        return bar;
    }

    private Control BuildDetail()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Theme.Surface,
            Padding = new Padding(10, 8, 10, 8),
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 70));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30));

        var left = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface };

        // Dock.Top は後から追加した順に上へ積まれるため、下に置きたいものから追加する。
        _references.Dock = DockStyle.Top;
        _url.Dock = DockStyle.Top;
        _meta.Dock = DockStyle.Top;
        _description.Dock = DockStyle.Top;
        _title.Dock = DockStyle.Top;

        _url.LinkClicked += (_, _) =>
        {
            if (_current is not null && !string.IsNullOrWhiteSpace(_current.Url))
            {
                SpecStore.OpenExternal(_current.Url);
            }
        };

        left.Controls.Add(LabeledBlock("主な参照箇所", _references));
        left.Controls.Add(LabeledBlock("URL", _url));
        left.Controls.Add(LabeledBlock("発行者・更新日", _meta));
        left.Controls.Add(LabeledBlock("内容", _description));
        left.Controls.Add(LabeledBlock("文書タイトル", _title));

        var right = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10, 0, 0, 0), BackColor = Theme.Surface };
        var usedByLabel = UiFactory.Text("この出典を根拠とするパラメータ（ダブルクリックで移動）", Theme.SmallFont, Theme.InkSub);
        usedByLabel.Dock = DockStyle.Top;
        usedByLabel.Height = 18;
        _usedBy.DoubleClick += (_, _) =>
        {
            if (_usedBy.SelectedItem is string id)
            {
                ParameterSelected?.Invoke(id);
            }
        };
        right.Controls.Add(_usedBy);
        right.Controls.Add(usedByLabel);

        root.Controls.Add(left, 0, 0);
        root.Controls.Add(right, 1, 0);
        return root;
    }

    private static Control LabeledBlock(string caption, Control control)
    {
        var host = new Panel { Dock = DockStyle.Top, Height = control.Height + 20, BackColor = Theme.Surface };
        var label = UiFactory.Text(caption, Theme.SmallFont, Theme.InkSub);
        label.Dock = DockStyle.Top;
        label.Height = 16;
        host.Controls.Add(control);
        host.Controls.Add(label);
        return host;
    }

    private static TextBox ReadOnlyBox(Font font, int height) => new()
    {
        ReadOnly = true,
        BorderStyle = BorderStyle.None,
        BackColor = Theme.Surface,
        Font = font,
        Multiline = true,
        Height = height,
        ScrollBars = ScrollBars.None,
    };

    private void ApplyFilter()
    {
        var terms = TextMatcher.SplitTerms(_keywordBox.Text);
        var result = _data.Sources.Where(s => TextMatcher.Matches(s.SearchText, terms)).ToList();

        _rows.RaiseListChangedEvents = false;
        _rows.Clear();
        foreach (var s in result)
        {
            _rows.Add(s);
        }

        _rows.RaiseListChangedEvents = true;
        _rows.ResetBindings();
        _count.Text = $"{result.Count} 件表示 ／ 全 {_data.Sources.Count} 件";
        ShowDetail(_grid.CurrentRow?.DataBoundItem as SpecSource);
    }

    private void ShowDetail(SpecSource? source)
    {
        _current = source;
        if (source is null)
        {
            _title.Text = "";
            _description.Text = "";
            _meta.Text = "";
            _url.Text = "";
            _references.Text = "";
            _usedBy.DataSource = null;
            return;
        }

        _title.Text = $"{source.Id}　{source.Title}";
        _description.Text = source.Description;
        _meta.Text = $"{source.Publisher}　／　文書更新日 {source.Updated}";
        _url.Text = source.Url;
        _references.Text = source.References;
        _usedBy.DataSource = source.UsedBy.ToList();
    }

    private void ExportCsv()
    {
        using var dialog = new SaveFileDialog
        {
            Title = "表示中の出典を CSV 出力",
            Filter = "CSV ファイル (*.csv)|*.csv",
            FileName = $"PowerPlatform出典一覧_{DateTime.Now:yyyyMMdd}.csv",
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        try
        {
            CsvExporter.Save(dialog.FileName, CsvExporter.ToCsv(_rows));
            MessageBox.Show(this, $"{_rows.Count} 件を出力しました。", "CSV 出力",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "出力に失敗しました。" + Environment.NewLine + ex.Message,
                "CSV 出力", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    /// <summary>最新情報の取得結果を一覧へ反映する。</summary>
    internal void ApplyUpdateResults()
    {
        _grid.Refresh();
        ShowDetail(_current);
    }

    /// <summary>指定した出典を選択して表示する。</summary>
    internal void FocusSource(string sourceId)
    {
        for (var i = 0; i < _rows.Count; i++)
        {
            if (!string.Equals(_rows[i].Id, sourceId, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            _grid.ClearSelection();
            _grid.Rows[i].Selected = true;
            _grid.CurrentCell = _grid.Rows[i].Cells[0];
            _grid.FirstDisplayedScrollingRowIndex = Math.Max(0, i - 3);
            ShowDetail(_rows[i]);
            return;
        }

        // 絞り込みで隠れている場合は解除して選び直す。
        if (!string.IsNullOrEmpty(_keywordBox.Text))
        {
            _keywordBox.Text = "";
            FocusSource(sourceId);
        }
    }
}
