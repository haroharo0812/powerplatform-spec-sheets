using System.ComponentModel;
using PpSpecViewer.App.Controls;
using PpSpecViewer.App.Infrastructure;
using PpSpecViewer.Core;
using PpSpecViewer.Core.Learn;

namespace PpSpecViewer.App.Views;

/// <summary>Microsoft Learn から出典ページの最新版を取得し、調査時点との差を確認する。</summary>
internal sealed class UpdateView : UserControl
{
    private readonly SpecData _data;
    private readonly UpdateService _service;
    private readonly DataGridView _grid = UiFactory.Grid();
    private readonly BindingList<SourceUpdateResult> _rows = [];
    private readonly ProgressBar _progress = new() { Dock = DockStyle.Fill, Style = ProgressBarStyle.Continuous };
    private readonly Label _status = UiFactory.Text("", Theme.UiFont, Theme.InkSub);
    private readonly Label _lastRun = UiFactory.Text("", Theme.SmallFont, Theme.InkSub);
    private readonly CheckBox _onlyUpdated = new()
    {
        Text = "更新あり・要確認のみ表示",
        AutoSize = true,
        Margin = new Padding(0, 6, 12, 0),
    };

    private readonly Button _run = UiFactory.Action("最新情報を取得", 150);
    private readonly Button _runSelected = UiFactory.Action("選択行のみ取得", 130);
    private readonly Button _cancel = UiFactory.Action("中止", 70);
    private readonly TextBox _detail = new()
    {
        Dock = DockStyle.Fill,
        ReadOnly = true,
        Multiline = true,
        ScrollBars = ScrollBars.Vertical,
        BorderStyle = BorderStyle.None,
        BackColor = Theme.Surface,
        Font = Theme.UiFont,
        WordWrap = true,
    };

    private readonly ListBox _affected = new()
    {
        Dock = DockStyle.Fill,
        Font = Theme.MonoFont,
        BorderStyle = BorderStyle.FixedSingle,
        IntegralHeight = false,
    };

    private readonly SplitContainer _split = new()
    {
        Dock = DockStyle.Fill,
        Orientation = Orientation.Horizontal,
        BorderStyle = BorderStyle.None,
    };

    private readonly SplitContainer _detailSplit = new()
    {
        Dock = DockStyle.Fill,
        Orientation = Orientation.Vertical,
        BorderStyle = BorderStyle.None,
    };

    private CancellationTokenSource? _cts;
    private bool _splitInitialized;
    private bool _detailSplitInitialized;
    private List<SourceUpdateResult> _all = [];

    internal UpdateView(SpecData data, UpdateService service)
    {
        _data = data ?? throw new ArgumentNullException(nameof(data));
        _service = service ?? throw new ArgumentNullException(nameof(service));
        Dock = DockStyle.Fill;
        BackColor = Theme.Canvas;
        BuildLayout();
        LoadStored();
    }

    /// <summary>パラメータ ID が選ばれたとき。</summary>
    internal event Action<string>? ParameterSelected;

    /// <summary>取得が終わったとき（他タブの表示を更新するため）。</summary>
    internal event Action<IReadOnlyList<SourceUpdateResult>>? ResultsChanged;

    private void BuildLayout()
    {
        Controls.Add(_split);
        Controls.Add(BuildToolbar());

        _grid.DataSource = _rows;
        _grid.Columns.AddRange(
            UiFactory.Column("出典ID", nameof(SourceUpdateResult.SourceId), 68, font: Theme.MonoFont),
            UiFactory.Column("文書タイトル（原題）", nameof(SourceUpdateResult.Title), 300),
            UiFactory.Column("記録済み更新日", nameof(SourceUpdateResult.RecordedUpdated), 150),
            UiFactory.Column("最新（ms.date／公開反映）", nameof(SourceUpdateResult.LatestLabel), 180),
            UiFactory.Column("状態", nameof(SourceUpdateResult.StatusLabel), 80),
            UiFactory.Column("本文差分", nameof(SourceUpdateResult.ChangedLines), 74),
            UiFactory.Column("値の要確認", nameof(SourceUpdateResult.ValueMismatchCount), 84),
            UiFactory.Column("取得日時", nameof(SourceUpdateResult.FetchedAt), 140, fill: true));
        var fetchedColumn = _grid.Columns[nameof(SourceUpdateResult.FetchedAt)];
        if (fetchedColumn is not null)
        {
            fetchedColumn.DefaultCellStyle.Format = "yyyy/MM/dd HH:mm";
        }
        _grid.SelectionChanged += (_, _) => ShowDetail(Current());
        _grid.CellFormatting += FormatCell;

        _split.Panel1.Controls.Add(_grid);
        _split.Panel1.BackColor = Theme.Surface;
        _split.Panel2.Controls.Add(BuildDetail());
        _split.Panel2.BackColor = Theme.Surface;
        _split.SizeChanged += (_, _) =>
        {
            if (!_splitInitialized)
            {
                _splitInitialized = UiFactory.TrySetSplitterDistance(_split, 0.58, 200, 900);
            }
        };
    }

    private Control BuildToolbar()
    {
        var bar = new Panel { Dock = DockStyle.Top, Height = 92, BackColor = Theme.Canvas, Padding = new Padding(8, 6, 8, 4) };

        var line1 = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 34, WrapContents = false };
        _run.Margin = new Padding(0, 1, 8, 0);
        _run.Click += async (_, _) => await RunAsync(selectedOnly: false);
        _runSelected.Margin = new Padding(0, 1, 8, 0);
        _runSelected.Click += async (_, _) => await RunAsync(selectedOnly: true);
        _cancel.Margin = new Padding(0, 1, 16, 0);
        _cancel.Enabled = false;
        _cancel.Click += (_, _) => _cts?.Cancel();

        var openFolder = UiFactory.Action("保存先を開く", 110);
        openFolder.Margin = new Padding(0, 1, 8, 0);
        openFolder.Click += (_, _) =>
        {
            _service.Store.EnsureFolders();
            SpecStore.OpenExternal(_service.Store.RootFolder);
        };

        var openLearn = UiFactory.Action("Learn を開く", 110);
        openLearn.Margin = new Padding(0, 1, 8, 0);
        openLearn.Click += (_, _) =>
        {
            if (Current() is { Url.Length: > 0 } row)
            {
                SpecStore.OpenExternal(row.Url);
            }
        };

        var openText = UiFactory.Action("取得本文を開く", 120);
        openText.Margin = new Padding(0, 1, 16, 0);
        openText.Click += (_, _) =>
        {
            if (Current() is { } row)
            {
                var path = _service.Store.TextPath(row.SourceId);
                if (File.Exists(path))
                {
                    SpecStore.OpenExternal(path);
                }
                else
                {
                    MessageBox.Show(this, "まだ取得していません。", "取得本文",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
        };

        _onlyUpdated.CheckedChanged += (_, _) => ApplyFilter();

        line1.Controls.Add(_run);
        line1.Controls.Add(_runSelected);
        line1.Controls.Add(_cancel);
        line1.Controls.Add(openFolder);
        line1.Controls.Add(openLearn);
        line1.Controls.Add(openText);
        line1.Controls.Add(_onlyUpdated);

        var line2 = new Panel { Dock = DockStyle.Top, Height = 22, Padding = new Padding(0, 2, 0, 0) };
        _progress.Dock = DockStyle.Fill;
        line2.Controls.Add(_progress);

        var line3 = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 24, WrapContents = false };
        _status.Margin = new Padding(2, 4, 16, 0);
        _lastRun.Margin = new Padding(0, 5, 16, 0);
        var caveat = UiFactory.Text(
            "※ 値は自動で書き換えません。「値の要確認」は記録した数値が最新本文に見当たらない印で、" +
            "表記ゆれ（4 million と 400 万 など）でも付きます。",
            Theme.SmallFont, Theme.InkSub);
        caveat.Margin = new Padding(0, 5, 0, 0);
        line3.Controls.Add(_status);
        line3.Controls.Add(_lastRun);
        line3.Controls.Add(caveat);

        bar.Controls.Add(line3);
        bar.Controls.Add(line2);
        bar.Controls.Add(line1);
        return bar;
    }

    private Control BuildDetail()
    {
        _detailSplit.Panel1.Controls.Add(_detail);
        _detailSplit.Panel1.BackColor = Theme.Surface;
        _detailSplit.Panel1.Padding = new Padding(8, 6, 8, 6);

        var right = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface, Padding = new Padding(8, 6, 8, 6) };
        var caption = UiFactory.Text(
            "この出典を根拠とするパラメータと値の照合（ダブルクリックで移動）", Theme.SmallFont, Theme.InkSub);
        caption.Dock = DockStyle.Top;
        caption.Height = 18;
        _affected.DoubleClick += (_, _) =>
        {
            if (_affected.SelectedItem is AffectedItem item)
            {
                ParameterSelected?.Invoke(item.ParameterId);
            }
        };
        right.Controls.Add(_affected);
        right.Controls.Add(caption);

        _detailSplit.Panel2.Controls.Add(right);
        _detailSplit.SizeChanged += (_, _) =>
        {
            if (!_detailSplitInitialized)
            {
                _detailSplitInitialized = UiFactory.TrySetSplitterDistance(_detailSplit, 0.55, 300, 900);
            }
        };
        return _detailSplit;
    }

    private void FormatCell(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= _rows.Count)
        {
            return;
        }

        var row = _rows[e.RowIndex];
        var column = _grid.Columns[e.ColumnIndex].Name;
        if (column == nameof(SourceUpdateResult.StatusLabel))
        {
            e.CellStyle!.ForeColor = row.Status switch
            {
                SourceCheckStatus.Updated => Color.FromArgb(0x8F, 0x2B, 0x2B),
                SourceCheckStatus.Unchanged => Color.FromArgb(0x1F, 0x6B, 0x3B),
                SourceCheckStatus.Failed => Color.FromArgb(0xA0, 0x60, 0x00),
                _ => Theme.InkSub,
            };
            e.CellStyle.Font = new Font(Theme.UiFont, FontStyle.Bold);
        }
        else if (column == nameof(SourceUpdateResult.ValueMismatchCount) && row.ValueMismatchCount > 0)
        {
            e.CellStyle!.ForeColor = Color.FromArgb(0x8F, 0x2B, 0x2B);
            e.CellStyle.Font = new Font(Theme.UiFont, FontStyle.Bold);
        }
        else if (column == nameof(SourceUpdateResult.ChangedLines) && row.ChangedLines > 0)
        {
            e.CellStyle!.ForeColor = Color.FromArgb(0x8F, 0x2B, 0x2B);
        }
    }

    private void LoadStored()
    {
        _all = [.. _service.LoadStoredResults()];
        ApplyFilter();
        var last = _service.LastRunAt;
        _lastRun.Text = last is null
            ? "未取得（まだ Microsoft Learn へ接続していません）"
            : $"最終取得: {last:yyyy/MM/dd HH:mm}";
        UpdateSummary();
    }

    private void ApplyFilter()
    {
        var rows = _onlyUpdated.Checked
            ? _all.Where(r => r.Status is SourceCheckStatus.Updated or SourceCheckStatus.Failed
                              || r.ValueMismatchCount > 0).ToList()
            : _all;

        _rows.RaiseListChangedEvents = false;
        _rows.Clear();
        foreach (var r in rows)
        {
            _rows.Add(r);
        }

        _rows.RaiseListChangedEvents = true;
        _rows.ResetBindings();
        ShowDetail(Current());
    }

    private void UpdateSummary()
    {
        var updated = _all.Count(r => r.Status == SourceCheckStatus.Updated);
        var failed = _all.Count(r => r.Status == SourceCheckStatus.Failed);
        var notChecked = _all.Count(r => r.Status == SourceCheckStatus.NotChecked);
        var mismatch = _all.Sum(r => r.ValueMismatchCount);
        _status.Text =
            $"出典 {_all.Count} 件　更新あり {updated}　変更なし {_all.Count - updated - failed - notChecked}　" +
            $"取得失敗 {failed}　未取得 {notChecked}　／　記録値が見つからないパラメータ {mismatch} 件";
    }

    private SourceUpdateResult? Current() => _grid.CurrentRow?.DataBoundItem as SourceUpdateResult;

    private void ShowDetail(SourceUpdateResult? row)
    {
        _affected.DataSource = null;
        if (row is null)
        {
            _detail.Text = "行を選択すると内容を表示します。";
            return;
        }

        var lines = new List<string>
        {
            $"{row.SourceId}　{row.Title}",
            row.Url,
            "",
            $"状態　　　　: {row.StatusLabel}",
            $"記録済み更新日: {row.RecordedUpdated}",
            $"最新の更新日　: {(string.IsNullOrEmpty(row.LatestLabel) ? "－" : row.LatestLabel)}",
            $"取得日時　　　: {(row.FetchedAt is null ? "－" : row.FetchedAt.Value.ToString("yyyy/MM/dd HH:mm"))}",
        };

        if (row.Error is not null)
        {
            lines.Add($"エラー　　　　: {row.Error}");
        }

        if (row.HasPreviousSnapshot)
        {
            lines.Add($"前回取得との差分: {row.ChangedLines} 行");
        }

        lines.Add("");

        var article = _service.Store.LoadArticle(row.SourceId);
        var previous = _service.Store.LoadPreviousArticle(row.SourceId);
        if (article is not null && previous is not null &&
            !string.Equals(article.TextHash, previous.TextHash, StringComparison.Ordinal))
        {
            var diff = TextDiff.Compare(previous.Text, article.Text, sampleLimit: 30);
            lines.Add($"― 前回取得（{previous.FetchedAt:yyyy/MM/dd HH:mm}）との差分（先頭 {diff.Samples.Count} 行）―");
            lines.AddRange(diff.Samples.Select(s => $"{s.Mark} {s.Text}"));
        }
        else if (article is not null)
        {
            lines.Add($"― 取得した本文の先頭 ―");
            lines.AddRange(article.Text.Split('\n').Take(25));
        }
        else
        {
            lines.Add("まだ本文を取得していません。［最新情報を取得］を実行してください。");
        }

        _detail.Text = string.Join(Environment.NewLine, lines);
        _detail.SelectionStart = 0;
        _detail.ScrollToCaret();

        var items = new List<AffectedItem>();
        if (row.ValueChecks.Count > 0)
        {
            items.AddRange(row.ValueChecks
                .OrderBy(v => v.AllFound)
                .ThenBy(v => v.ParameterId, StringComparer.Ordinal)
                .Select(v => new AffectedItem(v.ParameterId, $"{v.ParameterId}  {v.Summary}")));
        }
        else
        {
            items.AddRange(row.AffectedParameterIds
                .Select(id => new AffectedItem(id, id + "  （未取得）")));
        }

        _affected.DataSource = items;
        _affected.DisplayMember = nameof(AffectedItem.Display);
    }

    private async Task RunAsync(bool selectedOnly)
    {
        if (_cts is not null)
        {
            return;
        }

        var targets = selectedOnly && Current() is { } current
            ? _data.Sources.Where(s => string.Equals(s.Id, current.SourceId, StringComparison.OrdinalIgnoreCase)).ToList()
            : _data.Sources.ToList();

        if (targets.Count == 0)
        {
            return;
        }

        if (!selectedOnly)
        {
            var answer = MessageBox.Show(
                this,
                $"Microsoft Learn へ接続し、出典 {targets.Count} 件の最新ページを取得します。" +
                Environment.NewLine +
                "取得した本文とメタ情報は次のフォルダーに保存されます。" + Environment.NewLine +
                _service.Store.RootFolder + Environment.NewLine + Environment.NewLine +
                "実行しますか？",
                "最新情報の取得",
                MessageBoxButtons.OKCancel,
                MessageBoxIcon.Question);
            if (answer != DialogResult.OK)
            {
                return;
            }
        }

        _cts = new CancellationTokenSource();
        SetRunning(true, targets.Count);

        var progress = new Progress<UpdateProgress>(p =>
        {
            _progress.Value = Math.Min(_progress.Maximum, p.Done);
            _status.Text = $"取得中… {p.Done}/{p.Total}　{p.SourceId}　{p.Message}";
        });

        try
        {
            var results = await _service.RunAsync(targets, progress, _cts.Token);
            var map = results.Where(r => r is not null).ToDictionary(r => r.SourceId, StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < _all.Count; i++)
            {
                if (map.TryGetValue(_all[i].SourceId, out var hit))
                {
                    _all[i] = hit;
                }
            }

            ApplyFilter();
            UpdateSummary();
            _lastRun.Text = $"最終取得: {DateTimeOffset.Now:yyyy/MM/dd HH:mm}";
            ResultsChanged?.Invoke(_all);
        }
        catch (OperationCanceledException)
        {
            _status.Text = "取得を中止しました。";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "取得中にエラーが発生しました。" + Environment.NewLine + ex.Message,
                "最新情報の取得", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            _cts.Dispose();
            _cts = null;
            SetRunning(false, targets.Count);
        }
    }

    private void SetRunning(bool running, int total)
    {
        _run.Enabled = !running;
        _runSelected.Enabled = !running;
        _cancel.Enabled = running;
        _onlyUpdated.Enabled = !running;
        _progress.Maximum = Math.Max(1, total);
        _progress.Value = 0;
        if (!running)
        {
            _progress.Value = 0;
            UpdateSummary();
        }

        Cursor = running ? Cursors.AppStarting : Cursors.Default;
    }

    /// <summary>外部から特定の出典を選ぶ。</summary>
    internal void FocusSource(string sourceId)
    {
        for (var i = 0; i < _rows.Count; i++)
        {
            if (!string.Equals(_rows[i].SourceId, sourceId, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            _grid.ClearSelection();
            _grid.Rows[i].Selected = true;
            _grid.CurrentCell = _grid.Rows[i].Cells[0];
            ShowDetail(_rows[i]);
            return;
        }
    }

    /// <summary>現在の結果一覧。</summary>
    internal IReadOnlyList<SourceUpdateResult> CurrentResults => _all;

    private sealed record AffectedItem(string ParameterId, string Display);
}
