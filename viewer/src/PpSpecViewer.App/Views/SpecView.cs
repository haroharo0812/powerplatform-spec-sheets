using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using PpSpecViewer.App.Controls;
using PpSpecViewer.App.Infrastructure;
using PpSpecViewer.Core;

namespace PpSpecViewer.App.Views;

/// <summary>技術仕様書の章立てと本文を表示する。</summary>
internal sealed class SpecView : UserControl
{
    private readonly SpecData _data;
    private readonly TreeView _tree = new()
    {
        Dock = DockStyle.Fill,
        HideSelection = false,
        ShowLines = true,
        Font = Theme.UiFont,
        BorderStyle = BorderStyle.None,
        FullRowSelect = true,
    };

    private readonly WebView2 _web = new() { Dock = DockStyle.Fill };
    private readonly RichTextBox _fallback = new()
    {
        Dock = DockStyle.Fill,
        ReadOnly = true,
        BorderStyle = BorderStyle.None,
        Font = Theme.UiFont,
        Visible = false,
        BackColor = Theme.Surface,
    };

    private readonly TextBox _highlightBox = UiFactory.Search("この章の中を強調表示（Enter）", 240);
    private readonly Label _status = UiFactory.Text("", Theme.SmallFont, Theme.InkSub);
    private readonly SplitContainer _split = new()
    {
        Dock = DockStyle.Fill,
        Orientation = Orientation.Vertical,
        FixedPanel = FixedPanel.Panel1,
        BorderStyle = BorderStyle.None,
    };

    private bool _webReady;
    private bool _splitInitialized;
    private string? _pendingAnchor;
    private Chapter? _current;

    internal SpecView(SpecData data)
    {
        _data = data ?? throw new ArgumentNullException(nameof(data));
        Dock = DockStyle.Fill;
        BackColor = Theme.Canvas;
        BuildLayout();
        BuildTree();
        _ = InitializeWebViewAsync();
    }

    private void BuildLayout()
    {
        // Dock.Fill を先に追加しないと下のツールバーに隠れるため、順序を守る。
        Controls.Add(_split);
        Controls.Add(BuildToolbar());

        _split.Panel1.Controls.Add(_tree);
        _split.Panel1.BackColor = Theme.Surface;
        _split.Panel2.Controls.Add(_web);
        _split.Panel2.Controls.Add(_fallback);
        _split.Panel2.BackColor = Theme.Surface;

        // SplitterDistance は生成直後には効かないため、最初のサイズ確定時に設定する。
        _split.SizeChanged += (_, _) =>
        {
            if (_splitInitialized)
            {
                return;
            }

            _splitInitialized = UiFactory.TrySetSplitterDistance(_split, 0.25, 240, 360);
        };

        _tree.AfterSelect += (_, e) => OnNodeSelected(e.Node);
    }

    private Control BuildToolbar()
    {
        var bar = new Panel { Dock = DockStyle.Top, Height = 38, BackColor = Theme.Canvas, Padding = new Padding(8, 6, 8, 6) };
        var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = false, WrapContents = false };

        _highlightBox.Margin = new Padding(0, 2, 8, 0);
        _highlightBox.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                Render(_current, _highlightBox.Text, null);
            }
        };

        var apply = UiFactory.Action("強調表示", 90);
        apply.Margin = new Padding(0, 1, 8, 0);
        apply.Click += (_, _) => Render(_current, _highlightBox.Text, null);

        var clear = UiFactory.Action("解除", 70);
        clear.Margin = new Padding(0, 1, 16, 0);
        clear.Click += (_, _) =>
        {
            _highlightBox.Text = "";
            Render(_current, null, null);
        };

        _status.Margin = new Padding(0, 6, 0, 0);

        flow.Controls.Add(_highlightBox);
        flow.Controls.Add(apply);
        flow.Controls.Add(clear);
        flow.Controls.Add(_status);
        bar.Controls.Add(flow);
        return bar;
    }

    private void BuildTree()
    {
        _tree.BeginUpdate();
        _tree.Nodes.Clear();
        foreach (var chapter in _data.Chapters)
        {
            var chapterNode = new TreeNode(chapter.Title) { Tag = new NodeRef(chapter.No, null) };
            TreeNode? sectionNode = null;
            foreach (var section in chapter.Sections)
            {
                var node = new TreeNode(section.Title) { Tag = new NodeRef(chapter.No, section.Anchor) };
                if (section.Level >= 3 && sectionNode is not null)
                {
                    sectionNode.Nodes.Add(node);
                }
                else
                {
                    chapterNode.Nodes.Add(node);
                    sectionNode = node;
                }
            }

            _tree.Nodes.Add(chapterNode);
        }

        _tree.EndUpdate();
        if (_tree.Nodes.Count > 0)
        {
            _tree.SelectedNode = _tree.Nodes[0];
        }
    }

    private async Task InitializeWebViewAsync()
    {
        try
        {
            var userData = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "PpSpecViewer", "WebView2");
            Directory.CreateDirectory(userData);
            var env = await CoreWebView2Environment.CreateAsync(null, userData);
            await _web.EnsureCoreWebView2Async(env);

            var settings = _web.CoreWebView2.Settings;
            settings.AreDefaultContextMenusEnabled = false;
            settings.AreDevToolsEnabled = false;
            settings.IsStatusBarEnabled = false;
            settings.IsZoomControlEnabled = true;

            // 外部リンクは既定のブラウザで開く。
            _web.CoreWebView2.NewWindowRequested += (_, e) =>
            {
                e.Handled = true;
                SpecStore.OpenExternal(e.Uri);
            };
            _web.CoreWebView2.NavigationCompleted += async (_, _) =>
            {
                if (_pendingAnchor is null)
                {
                    return;
                }

                var anchor = _pendingAnchor.Replace("'", "\\'");
                _pendingAnchor = null;
                await _web.CoreWebView2.ExecuteScriptAsync(
                    $"document.getElementById('{anchor}')?.scrollIntoView({{block:'start'}});");
            };

            _webReady = true;
            Render(_current, _highlightBox.Text, _pendingAnchor);
        }
        catch (Exception ex)
        {
            // WebView2 ランタイムが無い環境ではテキスト表示に切り替える。
            _webReady = false;
            _web.Visible = false;
            _fallback.Visible = true;
            _status.Text = "WebView2 を初期化できないため、書式なしで表示しています（" + ex.Message + "）";
            Render(_current, null, null);
        }
    }

    private void OnNodeSelected(TreeNode? node)
    {
        if (node?.Tag is not NodeRef reference)
        {
            return;
        }

        var chapter = _data.FindChapter(reference.ChapterNo);
        if (chapter is null)
        {
            return;
        }

        var sameChapter = _current?.No == chapter.No;
        _current = chapter;
        if (sameChapter && reference.Anchor is not null && _webReady)
        {
            _ = ScrollToAsync(reference.Anchor);
            UpdateStatus();
            return;
        }

        Render(chapter, _highlightBox.Text, reference.Anchor);
    }

    private async Task ScrollToAsync(string anchor)
    {
        var safe = anchor.Replace("'", "\\'");
        await _web.CoreWebView2.ExecuteScriptAsync(
            $"document.getElementById('{safe}')?.scrollIntoView({{block:'start'}});");
    }

    private void Render(Chapter? chapter, string? highlight, string? anchor)
    {
        _current = chapter ?? _data.Chapters.FirstOrDefault();
        UpdateStatus();
        if (_current is null)
        {
            return;
        }

        if (!_webReady)
        {
            _fallback.Text = _current.Title + Environment.NewLine + Environment.NewLine + _current.Text;
            return;
        }

        _pendingAnchor = anchor;
        _web.NavigateToString(HtmlComposer.BuildChapter(_data, _current, highlight));
    }

    private void UpdateStatus()
    {
        if (_current is null)
        {
            _status.Text = "";
            return;
        }

        _status.Text = $"{_current.Title}　（節 {_current.Sections.Count} ／ 全 {_data.Chapters.Count} 章）";
    }

    /// <summary>外部（横断検索・ダッシュボード）から章を開く。</summary>
    internal void ShowChapter(int chapterNo, string? highlight = null)
    {
        foreach (TreeNode node in _tree.Nodes)
        {
            if (node.Tag is NodeRef reference && reference.ChapterNo == chapterNo)
            {
                _tree.SelectedNode = node;
                node.EnsureVisible();
                break;
            }
        }

        if (!string.IsNullOrWhiteSpace(highlight))
        {
            _highlightBox.Text = highlight;
        }

        Render(_data.FindChapter(chapterNo), _highlightBox.Text, null);
    }

    private sealed record NodeRef(int ChapterNo, string? Anchor);
}
