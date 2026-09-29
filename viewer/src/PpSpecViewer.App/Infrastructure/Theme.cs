namespace PpSpecViewer.App.Infrastructure;

/// <summary>画面全体で使う色と書体。</summary>
internal static class Theme
{
    internal static readonly Font UiFont = new("Yu Gothic UI", 9F);
    internal static readonly Font TitleFont = new("Yu Gothic UI", 15F, FontStyle.Bold);
    internal static readonly Font HeadFont = new("Yu Gothic UI", 11F, FontStyle.Bold);
    internal static readonly Font SmallFont = new("Yu Gothic UI", 8.5F);
    internal static readonly Font MonoFont = new("Consolas", 9F);
    internal static readonly Font BigNumberFont = new("Yu Gothic UI", 22F, FontStyle.Bold);

    internal static readonly Color Accent = Color.FromArgb(0x1F, 0x4E, 0x79);
    internal static readonly Color AccentLight = Color.FromArgb(0xE8, 0xEE, 0xF5);
    internal static readonly Color Link = Color.FromArgb(0x2B, 0x6C, 0xB0);
    internal static readonly Color Ink = Color.FromArgb(0x16, 0x20, 0x2C);
    internal static readonly Color InkSub = Color.FromArgb(0x44, 0x55, 0x6A);
    internal static readonly Color Line = Color.FromArgb(0xD7, 0xDE, 0xE7);
    internal static readonly Color Surface = Color.White;
    internal static readonly Color Canvas = Color.FromArgb(0xF5, 0xF7, 0xFA);
    internal static readonly Color WarnBack = Color.FromArgb(0xFF, 0xF8, 0xE6);
    internal static readonly Color WarnLine = Color.FromArgb(0xE0, 0xB9, 0x5C);
}
