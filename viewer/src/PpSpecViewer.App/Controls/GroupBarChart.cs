using PpSpecViewer.App.Infrastructure;
using PpSpecViewer.Core;

namespace PpSpecViewer.App.Controls;

/// <summary>区分別のパラメータ件数を横棒で表示する。行をクリックすると区分を通知する。</summary>
internal sealed class GroupBarChart : Control
{
    private const int RowHeight = 26;
    private const int LabelWidth = 210;
    private const int CountWidth = 52;

    private IReadOnlyList<GroupInfo> _groups = [];
    private int _hoverIndex = -1;

    internal GroupBarChart()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Surface;
        Font = Theme.UiFont;
        Cursor = Cursors.Hand;
    }

    /// <summary>棒をクリックしたときに区分コードを通知する。</summary>
    internal event Action<string>? GroupSelected;

    internal void SetGroups(IReadOnlyList<GroupInfo> groups)
    {
        _groups = groups ?? [];
        Height = Math.Max(RowHeight, _groups.Count * RowHeight + 8);
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var index = IndexAt(e.Y);
        if (index != _hoverIndex)
        {
            _hoverIndex = index;
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hoverIndex != -1)
        {
            _hoverIndex = -1;
            Invalidate();
        }
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        var index = IndexAt(e.Y);
        if (index >= 0 && index < _groups.Count)
        {
            GroupSelected?.Invoke(_groups[index].Code);
        }
    }

    private int IndexAt(int y)
    {
        var index = (y - 4) / RowHeight;
        return index >= 0 && index < _groups.Count ? index : -1;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.Clear(BackColor);
        if (_groups.Count == 0)
        {
            return;
        }

        var max = Math.Max(1, _groups.Max(x => x.Count));
        var barArea = Math.Max(60, Width - LabelWidth - CountWidth - 16);

        using var codeFont = new Font(Theme.MonoFont, FontStyle.Bold);
        using var accentBrush = new SolidBrush(Theme.Accent);
        using var lightBrush = new SolidBrush(Theme.AccentLight);
        using var subBrush = new SolidBrush(Theme.InkSub);
        using var hoverBrush = new SolidBrush(Color.FromArgb(0xF0, 0xF5, 0xFA));

        for (var i = 0; i < _groups.Count; i++)
        {
            var item = _groups[i];
            var top = 4 + (i * RowHeight);
            var rowRect = new Rectangle(0, top, Width, RowHeight);
            if (i == _hoverIndex)
            {
                g.FillRectangle(hoverBrush, rowRect);
            }

            var textTop = top + ((RowHeight - Font.Height) / 2);
            g.DrawString(item.Code, codeFont, accentBrush, 8, textTop);

            // 区分名が棒に重ならないよう、余白の手前で省略する。
            var nameRect = new Rectangle(62, textTop, LabelWidth - 70, Font.Height + 2);
            TextRenderer.DrawText(g, item.Name, Font, nameRect, Theme.Ink,
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.Left);

            var barWidth = (int)Math.Round(barArea * (item.Count / (double)max));
            var barRect = new Rectangle(LabelWidth, top + 6, Math.Max(2, barWidth), RowHeight - 13);
            g.FillRectangle(lightBrush, new Rectangle(LabelWidth, barRect.Y, barArea, barRect.Height));
            g.FillRectangle(accentBrush, barRect);

            var countText = item.Count.ToString();
            var size = g.MeasureString(countText, Font);
            g.DrawString(countText, Font, subBrush, Width - size.Width - 8, textTop);
        }
    }
}
