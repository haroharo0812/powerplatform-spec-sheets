using PpSpecViewer.App.Controls;
using PpSpecViewer.App.Infrastructure;
using PpSpecViewer.Core;
using PpSpecViewer.Core.Learn;

namespace PpSpecViewer.App.Views;

/// <summary>調査結果の全体像（件数・区分内訳・重点事項・関連文書）。</summary>
internal sealed class DashboardView : UserControl
{
    private readonly SpecData _data;
    private readonly GroupBarChart _chart = new() { Dock = DockStyle.Top };
    private Label? _updateValue;
    private Label? _updateNote;

    internal DashboardView(SpecData data)
    {
        _data = data ?? throw new ArgumentNullException(nameof(data));
        Dock = DockStyle.Fill;
        BackColor = Theme.Canvas;
        AutoScroll = true;
        Padding = new Padding(16);
        BuildLayout();
    }

    /// <summary>区分が選ばれたとき（パラメータ一覧へ絞り込みを引き継ぐ）。</summary>
    internal event Action<string>? GroupSelected;

    /// <summary>パラメータ ID が選ばれたとき。</summary>
    internal event Action<string>? ParameterSelected;

    /// <summary>「出典の更新」カードが押されたとき。</summary>
    internal event Action? UpdateCheckRequested;

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Theme.Canvas,
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Controls.Add(root);

        root.Controls.Add(BuildHeader(), 0, 0);
        root.Controls.Add(BuildCards(), 0, 1);
        root.Controls.Add(BuildMiddle(), 0, 2);
        root.Controls.Add(BuildDeliverables(), 0, 3);
    }

    private Control BuildHeader()
    {
        var panel = new Panel
        {
            Height = 96,
            Dock = DockStyle.Top,
            BackColor = Theme.Surface,
            Padding = new Padding(18, 14, 18, 12),
            Margin = new Padding(0, 0, 0, 12),
        };
        panel.Paint += (_, e) =>
        {
            using var pen = new Pen(Theme.Line);
            e.Graphics.DrawRectangle(pen, 0, 0, panel.Width - 1, panel.Height - 1);
            using var accent = new SolidBrush(Theme.Accent);
            e.Graphics.FillRectangle(accent, 0, 0, panel.Width, 4);
        };

        var meta = _data.Meta;
        var title = UiFactory.Text(meta.Title, Theme.TitleFont, Theme.Ink);
        title.Location = new Point(18, 16);
        var sub = UiFactory.Text(
            $"{meta.SpecDocNo} ／ {meta.ParamDocNo} ／ {meta.SourceDocNo}　　版数 {meta.Version}　　" +
            $"作成日 {meta.CreatedOn}　　参照日 {meta.ReferencedOn}",
            Theme.UiFont, Theme.InkSub);
        sub.Location = new Point(20, 46);
        var note = UiFactory.Text(
            "数値は Microsoft 公式ドキュメントの記載のみを採用。公式値の記載がない項目は技術仕様書 16.2 に列挙している。",
            Theme.SmallFont, Theme.InkSub);
        note.Location = new Point(20, 68);

        panel.Controls.Add(title);
        panel.Controls.Add(sub);
        panel.Controls.Add(note);
        return panel;
    }

    private Control BuildCards()
    {
        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            BackColor = Theme.Canvas,
            Margin = new Padding(0, 0, 0, 4),
        };
        var meta = _data.Meta;
        flow.Controls.Add(UiFactory.Card("技術仕様書", meta.ChapterCount.ToString(), "章（節 " + _data.Chapters.Sum(c => c.Sections.Count) + "）"));
        flow.Controls.Add(UiFactory.Card("パラメータ", meta.ParameterCount.ToString(), meta.GroupCount + " 区分"));
        flow.Controls.Add(UiFactory.Card("出典", meta.SourceCount.ToString(), "すべて一次情報"));
        flow.Controls.Add(UiFactory.Card("重点確認事項", _data.KeyPoints.Count.ToString(), "設計前に要確認"));

        var card = UiFactory.Card("出典の更新", "－", "未取得", out _updateValue, out _updateNote);
        card.Cursor = Cursors.Hand;
        card.Click += (_, _) => UpdateCheckRequested?.Invoke();
        foreach (Control child in card.Controls)
        {
            child.Cursor = Cursors.Hand;
            child.Click += (_, _) => UpdateCheckRequested?.Invoke();
        }

        flow.Controls.Add(card);
        return flow;
    }

    /// <summary>最新情報の取得結果をカードへ反映する。</summary>
    internal void ShowUpdateSummary(IReadOnlyList<SourceUpdateResult> results, DateTimeOffset? lastRunAt)
    {
        if (_updateValue is null || _updateNote is null)
        {
            return;
        }

        var checkedCount = results.Count(r => r.Status != SourceCheckStatus.NotChecked);
        if (checkedCount == 0)
        {
            _updateValue.Text = "－";
            _updateNote.Text = "未取得（クリックで確認）";
            return;
        }

        var updated = results.Count(r => r.Status == SourceCheckStatus.Updated);
        _updateValue.Text = updated.ToString();
        _updateNote.Text = lastRunAt is null
            ? $"更新あり ／ {checkedCount} 件確認"
            : $"更新あり　{lastRunAt:MM/dd HH:mm} 確認";
        _updateValue.ForeColor = updated > 0 ? Color.FromArgb(0x8F, 0x2B, 0x2B) : Theme.Accent;
    }

    private Control BuildMiddle()
    {
        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            ColumnCount = 2,
            RowCount = 1,
            Height = 420,
            BackColor = Theme.Canvas,
            Margin = new Padding(0, 0, 0, 12),
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 54));

        var chartGroup = UiFactory.Group("区分別パラメータ件数（クリックで一覧を絞り込み）");
        chartGroup.Margin = new Padding(0, 0, 8, 0);
        var chartHost = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Surface };
        _chart.SetGroups(_data.Groups);
        _chart.GroupSelected += code => GroupSelected?.Invoke(code);
        chartHost.Controls.Add(_chart);
        chartGroup.Controls.Add(chartHost);

        var keyGroup = UiFactory.Group("設計時にとくに注意すべき事項（クリックで該当パラメータへ）");
        keyGroup.Controls.Add(BuildKeyPoints());

        table.Controls.Add(chartGroup, 0, 0);
        table.Controls.Add(keyGroup, 1, 0);
        return table;
    }

    private Control BuildKeyPoints()
    {
        var host = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            BackColor = Theme.Surface,
            Padding = new Padding(6, 6, 6, 6),
        };

        var cards = new List<KeyPointCard>();
        foreach (var point in _data.KeyPoints)
        {
            var card = new KeyPointCard(point);
            card.ParameterSelected += id => ParameterSelected?.Invoke(id);
            cards.Add(card);
            host.Controls.Add(card);
        }

        void Relayout()
        {
            // 縦スクロールバーの幅を見込んで、はみ出さない幅にそろえる。
            var width = host.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 14;
            foreach (var card in cards)
            {
                card.Relayout(width);
            }
        }

        host.Resize += (_, _) => Relayout();
        host.HandleCreated += (_, _) => Relayout();
        return host;
    }

    private Control BuildDeliverables()
    {
        var group = UiFactory.Group("関連文書（同じ内容の HTML／Word／Excel 版）");
        group.Height = 96;
        group.Dock = DockStyle.Top;

        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            Padding = new Padding(4, 6, 4, 4),
        };

        var folder = SpecStore.FindDeliverableFolder();
        if (folder is null)
        {
            flow.Controls.Add(UiFactory.Text(
                "納品物フォルダーが見つかりませんでした（実行ファイルの近くに HTML 版がありません）。",
                Theme.UiFont, Theme.InkSub));
        }
        else
        {
            foreach (var (label, fileName) in SpecStore.Deliverables)
            {
                var path = Path.Combine(folder, fileName);
                var button = UiFactory.Action(label, 165);
                button.Enabled = File.Exists(path);
                button.Click += (_, _) => SpecStore.OpenExternal(path);
                flow.Controls.Add(button);
            }

            var openFolder = UiFactory.Action("フォルダーを開く", 130);
            openFolder.Click += (_, _) => SpecStore.OpenExternal(folder);
            flow.Controls.Add(openFolder);
        }

        group.Controls.Add(flow);
        return group;
    }
}
