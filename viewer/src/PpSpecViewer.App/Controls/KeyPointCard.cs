using PpSpecViewer.App.Infrastructure;
using PpSpecViewer.Core;

namespace PpSpecViewer.App.Controls;

/// <summary>「設計時にとくに注意すべき事項」1 件分のカード。</summary>
internal sealed class KeyPointCard : Panel
{
    private const int SidePadding = 14;
    private const int LinkRowHeight = 22;

    private readonly KeyPoint _point;
    private readonly FlowLayoutPanel _links = new()
    {
        Dock = DockStyle.Bottom,
        Height = LinkRowHeight,
        WrapContents = false,
        AutoScroll = false,
        Padding = new Padding(SidePadding - 4, 0, 0, 0),
        BackColor = Theme.WarnBack,
    };

    private readonly Label _body = new()
    {
        Dock = DockStyle.Fill,
        AutoSize = false,
        Font = Theme.UiFont,
        ForeColor = Theme.Ink,
        Padding = new Padding(SidePadding, 8, 8, 2),
        BackColor = Theme.WarnBack,
    };

    internal KeyPointCard(KeyPoint point)
    {
        _point = point ?? throw new ArgumentNullException(nameof(point));
        BackColor = Theme.WarnBack;
        Margin = new Padding(0, 0, 0, 8);
        _body.Text = point.Text;

        foreach (var id in point.Ids)
        {
            var link = new LinkLabel
            {
                Text = id,
                AutoSize = true,
                Font = Theme.MonoFont,
                LinkColor = Theme.Link,
                Margin = new Padding(0, 2, 12, 0),
                BackColor = Theme.WarnBack,
            };
            var captured = id;
            link.LinkClicked += (_, _) => ParameterSelected?.Invoke(captured);
            _links.Controls.Add(link);
        }

        // Dock.Fill を先に追加し、その後で Bottom を重ねる。
        Controls.Add(_body);
        Controls.Add(_links);
    }

    /// <summary>パラメータ ID が選ばれたとき。</summary>
    internal event Action<string>? ParameterSelected;

    /// <summary>幅に合わせて高さを計算し直す。</summary>
    internal void Relayout(int width)
    {
        Width = Math.Max(240, width);
        var textWidth = Math.Max(120, Width - (SidePadding * 2) - 6);
        var textHeight = TextRenderer.MeasureText(
            _point.Text, Theme.UiFont, new Size(textWidth, int.MaxValue), TextFormatFlags.WordBreak).Height;
        Height = textHeight + LinkRowHeight + 16;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(Theme.WarnLine);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        using var bar = new SolidBrush(Theme.WarnLine);
        e.Graphics.FillRectangle(bar, 0, 0, 4, Height);
    }
}
