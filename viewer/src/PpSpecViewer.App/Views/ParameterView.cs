using System.ComponentModel;
using PpSpecViewer.App.Controls;
using PpSpecViewer.App.Infrastructure;
using PpSpecViewer.Core;

namespace PpSpecViewer.App.Views;

/// <summary>パラメータ一覧の絞り込みと詳細表示。</summary>
internal sealed class ParameterView : UserControl
{
    private readonly SpecData _data;
    private readonly DataGridView _grid = UiFactory.Grid();
    private readonly BindingList<SpecParameter> _rows = [];
    private readonly ComboBox _groupBox = new() { Width = 220, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox _sourceBox = new() { Width = 150, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox _keywordBox = UiFactory.Search("キーワード（空白区切りで AND 検索）", 280);
    private readonly CheckBox _restrictionBox = new()
    {
        Text = "非サポート・変更不可のみ",
        AutoSize = true,
        Margin = new Padding(0, 6, 12, 0),
    };

    private readonly Label _count = UiFactory.Text("", Theme.UiFont, Theme.InkSub);
    private readonly TableLayoutPanel _detail = UiFactory.DetailTable(9);
    private readonly SplitContainer _split = new()
    {
        Dock = DockStyle.Fill,
        Orientation = Orientation.Horizontal,
        BorderStyle = BorderStyle.None,
    };

    private bool _splitInitialized;
    private bool _suspendFilter;

    internal ParameterView(SpecData data)
    {
        _data = data ?? throw new ArgumentNullException(nameof(data));
        Dock = DockStyle.Fill;
        BackColor = Theme.Canvas;
        BuildLayout();
        LoadChoices();
        ApplyFilter();
    }

    /// <summary>出典 ID が選ばれたとき（出典タブへ移動する）。</summary>
    internal event Action<string>? SourceSelected;

    private void BuildLayout()
    {
        Controls.Add(_split);
        Controls.Add(BuildToolbar());

        _grid.DataSource = _rows;
        _grid.Columns.AddRange(
            UiFactory.Column("No", nameof(SpecParameter.No), 48),
            UiFactory.Column("区分", nameof(SpecParameter.Group), 58, font: Theme.MonoFont),
            UiFactory.Column("パラメータID", nameof(SpecParameter.Id), 104, font: Theme.MonoFont),
            UiFactory.Column("パラメータ", nameof(SpecParameter.Name), 230),
            UiFactory.Column("既定値", nameof(SpecParameter.Default), 130),
            UiFactory.Column("設定可能範囲・上限", nameof(SpecParameter.Range), 300, fill: true),
            UiFactory.Column("単位", nameof(SpecParameter.Unit), 70),
            UiFactory.Column("適用スコープ", nameof(SpecParameter.Scope), 110),
            UiFactory.Column("出典ID", nameof(SpecParameter.SourceText), 92, font: Theme.MonoFont));
        _grid.SelectionChanged += (_, _) => ShowDetail(CurrentParameter());
        _grid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0)
            {
                ShowDetail(CurrentParameter());
            }
        };

        _split.Panel1.Controls.Add(_grid);
        _split.Panel1.BackColor = Theme.Surface;
        _split.Panel2.Controls.Add(_detail);
        _split.Panel2.BackColor = Theme.Surface;
        _split.SizeChanged += (_, _) =>
        {
            if (_splitInitialized)
            {
                return;
            }

            _splitInitialized = UiFactory.TrySetSplitterDistance(_split, 0.74, 200, 1100);
        };
    }

    private Control BuildToolbar()
    {
        var bar = new Panel { Dock = DockStyle.Top, Height = 72, BackColor = Theme.Canvas, Padding = new Padding(8, 6, 8, 4) };

        var line1 = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 34, WrapContents = false, AutoSize = false };
        line1.Controls.Add(Labeled("区分", _groupBox));
        line1.Controls.Add(Labeled("キーワード", _keywordBox));
        line1.Controls.Add(Labeled("出典", _sourceBox));
        line1.Controls.Add(_restrictionBox);

        var reset = UiFactory.Action("絞り込み解除", 110);
        reset.Margin = new Padding(0, 2, 8, 0);
        reset.Click += (_, _) => ResetFilter();
        var csv = UiFactory.Action("CSV 出力", 100);
        csv.Margin = new Padding(0, 2, 0, 0);
        csv.Click += (_, _) => ExportCsv();
        line1.Controls.Add(reset);
        line1.Controls.Add(csv);

        var line2 = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 24, WrapContents = false };
        _count.Margin = new Padding(4, 4, 0, 0);
        line2.Controls.Add(_count);

        bar.Controls.Add(line2);
        bar.Controls.Add(line1);

        _groupBox.SelectedIndexChanged += (_, _) => ApplyFilter();
        _sourceBox.SelectedIndexChanged += (_, _) => ApplyFilter();
        _restrictionBox.CheckedChanged += (_, _) => ApplyFilter();
        _keywordBox.TextChanged += (_, _) => ApplyFilter();
        return bar;
    }

    private static Control Labeled(string caption, Control control)
    {
        var panel = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            Margin = new Padding(0, 0, 14, 0),
        };
        var label = UiFactory.Text(caption, Theme.UiFont, Theme.InkSub);
        label.Margin = new Padding(0, 6, 6, 0);
        control.Margin = new Padding(0, 2, 0, 0);
        panel.Controls.Add(label);
        panel.Controls.Add(control);
        return panel;
    }

    private void LoadChoices()
    {
        _suspendFilter = true;
        _groupBox.Items.Add(new Choice("", $"すべて（{_data.Parameters.Count} 件）"));
        foreach (var g in _data.Groups)
        {
            _groupBox.Items.Add(new Choice(g.Code, $"{g.Code}　{g.Name}（{g.Count}）"));
        }

        _groupBox.SelectedIndex = 0;

        _sourceBox.Items.Add(new Choice("", "すべて"));
        foreach (var s in _data.Sources)
        {
            _sourceBox.Items.Add(new Choice(s.Id, s.Id));
        }

        _sourceBox.SelectedIndex = 0;
        _suspendFilter = false;
    }

    private void ApplyFilter()
    {
        if (_suspendFilter)
        {
            return;
        }

        var filter = new ParameterFilter
        {
            Group = (_groupBox.SelectedItem as Choice)?.Value,
            SourceId = (_sourceBox.SelectedItem as Choice)?.Value,
            Keyword = _keywordBox.Text,
            OnlyRestrictions = _restrictionBox.Checked,
        };

        var result = ParameterQuery.Apply(_data.Parameters, filter);
        _rows.RaiseListChangedEvents = false;
        _rows.Clear();
        foreach (var p in result)
        {
            _rows.Add(p);
        }

        _rows.RaiseListChangedEvents = true;
        _rows.ResetBindings();

        _count.Text = $"{result.Count} 件表示 ／ 全 {_data.Parameters.Count} 件";
        ShowDetail(CurrentParameter());
    }

    private void ResetFilter()
    {
        _suspendFilter = true;
        _groupBox.SelectedIndex = 0;
        _sourceBox.SelectedIndex = 0;
        _keywordBox.Text = "";
        _restrictionBox.Checked = false;
        _suspendFilter = false;
        ApplyFilter();
    }

    private SpecParameter? CurrentParameter() =>
        _grid.CurrentRow?.DataBoundItem as SpecParameter;

    private void ShowDetail(SpecParameter? p)
    {
        _detail.SuspendLayout();
        _detail.Controls.Clear();
        _detail.RowStyles.Clear();

        if (p is null)
        {
            _detail.Controls.Add(UiFactory.Text("行を選択すると詳細を表示します。", Theme.UiFont, Theme.InkSub), 0, 0);
            _detail.ResumeLayout();
            return;
        }

        AddDetailRow("パラメータID", p.Id, Theme.MonoFont);
        AddDetailRow("区分", $"{p.Group}　{p.GroupName}");
        AddDetailRow("パラメータ", p.Name);
        AddDetailRow("既定値", string.IsNullOrWhiteSpace(p.Default) ? "—" : p.Default);
        AddDetailRow("設定可能範囲・上限", p.Range);
        AddDetailRow("単位", string.IsNullOrWhiteSpace(p.Unit) ? "—" : p.Unit);
        AddDetailRow("適用スコープ", p.Scope);
        AddSourceRow(p);
        _detail.ResumeLayout();
    }

    private void AddDetailRow(string caption, string value, Font? valueFont = null)
    {
        var row = _detail.Controls.Count / 2;
        _detail.RowCount = row + 1;
        var label = UiFactory.Text(caption, Theme.UiFont, Theme.InkSub);
        label.Margin = new Padding(0, 4, 8, 4);
        var body = new TextBox
        {
            Text = value,
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Surface,
            Font = valueFont ?? Theme.UiFont,
            Multiline = true,
            Dock = DockStyle.Fill,
            ScrollBars = ScrollBars.None,
            Margin = new Padding(0, 3, 0, 3),
            Height = value.Length > 90 ? 38 : 20,
        };
        _detail.Controls.Add(label, 0, row);
        _detail.Controls.Add(body, 1, row);
    }

    private void AddSourceRow(SpecParameter p)
    {
        var row = _detail.Controls.Count / 2;
        var label = UiFactory.Text("出典", Theme.UiFont, Theme.InkSub);
        label.Margin = new Padding(0, 4, 8, 4);

        var flow = new FlowLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = true,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 2, 0, 2),
        };

        foreach (var id in p.Sources)
        {
            var source = _data.FindSource(id);
            var link = new LinkLabel
            {
                Text = source is null ? id : $"{id}　{source.Title}",
                AutoSize = true,
                Font = Theme.UiFont,
                LinkColor = Theme.Link,
                Margin = new Padding(0, 2, 16, 2),
            };
            var captured = id;
            link.LinkClicked += (_, _) => SourceSelected?.Invoke(captured);
            flow.Controls.Add(link);
        }

        if (p.Sources.Count == 0)
        {
            flow.Controls.Add(UiFactory.Text("—", Theme.UiFont, Theme.InkSub));
        }

        _detail.Controls.Add(label, 0, row);
        _detail.Controls.Add(flow, 1, row);
    }

    private void ExportCsv()
    {
        using var dialog = new SaveFileDialog
        {
            Title = "表示中のパラメータを CSV 出力",
            Filter = "CSV ファイル (*.csv)|*.csv",
            FileName = $"PowerPlatformパラメータ_{DateTime.Now:yyyyMMdd}.csv",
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

    /// <summary>区分で絞り込む（ダッシュボードからの遷移）。</summary>
    internal void FilterByGroup(string groupCode)
    {
        _suspendFilter = true;
        _keywordBox.Text = "";
        _sourceBox.SelectedIndex = 0;
        _restrictionBox.Checked = false;
        for (var i = 0; i < _groupBox.Items.Count; i++)
        {
            if (_groupBox.Items[i] is Choice c &&
                string.Equals(c.Value, groupCode, StringComparison.OrdinalIgnoreCase))
            {
                _groupBox.SelectedIndex = i;
                break;
            }
        }

        _suspendFilter = false;
        ApplyFilter();
    }

    /// <summary>出典で絞り込む（出典タブからの遷移）。</summary>
    internal void FilterBySource(string sourceId)
    {
        _suspendFilter = true;
        _groupBox.SelectedIndex = 0;
        _keywordBox.Text = "";
        _restrictionBox.Checked = false;
        for (var i = 0; i < _sourceBox.Items.Count; i++)
        {
            if (_sourceBox.Items[i] is Choice c &&
                string.Equals(c.Value, sourceId, StringComparison.OrdinalIgnoreCase))
            {
                _sourceBox.SelectedIndex = i;
                break;
            }
        }

        _suspendFilter = false;
        ApplyFilter();
    }

    /// <summary>指定 ID の行を選択して表示する（見つからない場合は絞り込みを解除して再試行）。</summary>
    internal void FocusParameter(string parameterId)
    {
        if (!SelectRow(parameterId))
        {
            ResetFilter();
            SelectRow(parameterId);
        }
    }

    private bool SelectRow(string parameterId)
    {
        for (var i = 0; i < _rows.Count; i++)
        {
            if (!string.Equals(_rows[i].Id, parameterId, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            _grid.ClearSelection();
            _grid.Rows[i].Selected = true;
            _grid.CurrentCell = _grid.Rows[i].Cells[0];
            _grid.FirstDisplayedScrollingRowIndex = Math.Max(0, i - 3);
            ShowDetail(_rows[i]);
            return true;
        }

        return false;
    }

    private sealed record Choice(string Value, string Label)
    {
        public override string ToString() => Label;
    }
}
