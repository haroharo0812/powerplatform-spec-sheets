using PpSpecViewer.App.Infrastructure;

namespace PpSpecViewer.App.Controls;

/// <summary>画面部品の生成をまとめる。</summary>
internal static class UiFactory
{
    internal static Label Text(string text, Font? font = null, Color? color = null, bool autoSize = true)
    {
        return new Label
        {
            Text = text,
            Font = font ?? Theme.UiFont,
            ForeColor = color ?? Theme.Ink,
            AutoSize = autoSize,
            Margin = new Padding(0, 0, 0, 4),
        };
    }

    /// <summary>値と補足をあとから書き換えられるカード。</summary>
    internal static Panel Card(string caption, string value, string note,
        out Label valueLabel, out Label noteLabel)
    {
        var panel = Card(caption, value, note);
        valueLabel = (Label)panel.Controls[1];
        noteLabel = (Label)panel.Controls[2];
        return panel;
    }

    internal static Panel Card(string caption, string value, string note)
    {
        var panel = new Panel
        {
            Width = 190,
            Height = 92,
            BackColor = Theme.Surface,
            Margin = new Padding(0, 0, 12, 12),
            Padding = new Padding(14, 10, 10, 10),
        };
        panel.Paint += (_, e) =>
        {
            using var pen = new Pen(Theme.Line);
            e.Graphics.DrawRectangle(pen, 0, 0, panel.Width - 1, panel.Height - 1);
            using var accent = new SolidBrush(Theme.Accent);
            e.Graphics.FillRectangle(accent, 0, 0, panel.Width, 3);
        };

        var captionLabel = Text(caption, Theme.SmallFont, Theme.InkSub);
        captionLabel.Location = new Point(14, 12);
        var valueLabel = Text(value, Theme.BigNumberFont, Theme.Accent);
        valueLabel.Location = new Point(12, 30);
        var noteLabel = Text(note, Theme.SmallFont, Theme.InkSub);
        noteLabel.Location = new Point(14, 68);

        panel.Controls.Add(captionLabel);
        panel.Controls.Add(valueLabel);
        panel.Controls.Add(noteLabel);
        return panel;
    }

    internal static GroupBox Group(string title)
    {
        return new GroupBox
        {
            Text = title,
            Font = Theme.UiFont,
            ForeColor = Theme.Accent,
            Dock = DockStyle.Fill,
            Padding = new Padding(10, 6, 10, 10),
        };
    }

    internal static Button Action(string text, int width = 130)
    {
        return new Button
        {
            Text = text,
            Width = width,
            Height = 28,
            FlatStyle = FlatStyle.System,
            Margin = new Padding(0, 0, 8, 0),
        };
    }

    internal static TextBox Search(string placeholder, int width = 260)
    {
        return new TextBox
        {
            Width = width,
            PlaceholderText = placeholder,
            Height = 26,
        };
    }

    /// <summary>一覧表示用の DataGridView。</summary>
    internal static DataGridView Grid()
    {
        var grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            ReadOnly = true,
            MultiSelect = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoGenerateColumns = false,
            RowHeadersVisible = false,
            BackgroundColor = Theme.Surface,
            BorderStyle = BorderStyle.None,
            EnableHeadersVisualStyles = false,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            ColumnHeadersHeight = 30,
            GridColor = Theme.Line,
            Font = Theme.UiFont,
        };
        grid.ColumnHeadersDefaultCellStyle.BackColor = Theme.Accent;
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
        grid.ColumnHeadersDefaultCellStyle.Font = new Font(Theme.UiFont, FontStyle.Bold);
        grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(6, 0, 0, 0);
        grid.DefaultCellStyle.SelectionBackColor = Theme.AccentLight;
        grid.DefaultCellStyle.SelectionForeColor = Theme.Ink;
        grid.DefaultCellStyle.Padding = new Padding(4, 2, 4, 2);
        grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(0xFA, 0xFB, 0xFD);
        grid.RowTemplate.Height = 24;
        return grid;
    }

    internal static DataGridViewTextBoxColumn Column(
        string header, string property, int width,
        bool fill = false, Font? font = null, bool wrap = false)
    {
        var column = new DataGridViewTextBoxColumn
        {
            HeaderText = header,
            DataPropertyName = property,
            Name = property,
            Width = width,
            SortMode = DataGridViewColumnSortMode.Automatic,
            AutoSizeMode = fill ? DataGridViewAutoSizeColumnMode.Fill : DataGridViewAutoSizeColumnMode.None,
        };
        if (fill)
        {
            column.FillWeight = width;
        }

        if (font is not null)
        {
            column.DefaultCellStyle.Font = font;
        }

        if (wrap)
        {
            column.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
        }

        return column;
    }

    /// <summary>
    /// SplitContainer の分割位置を安全に設定する。
    /// 生成直後やサイズが小さい間は Panel1MinSize／Panel2MinSize の範囲外になり例外が出るため、
    /// 収まらない場合は設定せず false を返す（呼び出し側で次のサイズ変更に持ち越す）。
    /// </summary>
    internal static bool TrySetSplitterDistance(
        SplitContainer split, double ratio, int min, int max, int minTotal = 600)
    {
        ArgumentNullException.ThrowIfNull(split);

        var total = split.Orientation == Orientation.Vertical ? split.Width : split.Height;

        // レイアウト途中の小さいサイズで確定させると、以後ずっと狭いままになる。
        if (total < minTotal)
        {
            return false;
        }

        var available = total - split.SplitterWidth;
        if (available <= split.Panel1MinSize + split.Panel2MinSize)
        {
            return false;
        }

        var desired = (int)Math.Round(total * ratio);
        desired = Math.Clamp(desired, min, max);
        desired = Math.Clamp(desired, split.Panel1MinSize, available - split.Panel2MinSize);

        try
        {
            split.SplitterDistance = desired;
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
        catch (ArgumentOutOfRangeException)
        {
            return false;
        }
    }

    /// <summary>見出し＋本文の 2 段組みラベルを作る（詳細表示用）。</summary>
    internal static TableLayoutPanel DetailTable(int rows)
    {
        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = rows,
            AutoScroll = true,
            BackColor = Theme.Surface,
            Padding = new Padding(8, 6, 8, 6),
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        return table;
    }
}
