using PpSpecViewer.Core;

namespace PpSpecViewer.Tests;

public class TextMatcherTests
{
    [Fact]
    public void 空白区切りで語に分割する()
    {
        var terms = TextMatcher.SplitTerms("  Dataverse  行サイズ ");

        Assert.Equal(["dataverse", "行サイズ"], terms);
    }

    [Fact]
    public void 空文字は語なしになる()
    {
        Assert.Empty(TextMatcher.SplitTerms(""));
        Assert.Empty(TextMatcher.SplitTerms(null));
    }

    [Fact]
    public void 全角英数と大文字は正規化される()
    {
        Assert.Equal("abc123", TextMatcher.Normalize("ＡＢＣ１２３"));
    }

    [Fact]
    public void すべての語を含むときだけ一致する()
    {
        var terms = TextMatcher.SplitTerms("行 サイズ");

        Assert.True(TextMatcher.Matches("Dataverse の行サイズ上限", terms));
        Assert.False(TextMatcher.Matches("Dataverse の行数", terms));
    }

    [Fact]
    public void 語が無ければすべて一致扱いになる()
    {
        Assert.True(TextMatcher.Matches("なんでも", []));
    }

    [Fact]
    public void 抜粋は検索語の周辺を切り出す()
    {
        var text = new string('あ', 200) + "サービス保護制限" + new string('い', 200);

        var snippet = TextMatcher.Snippet(text, TextMatcher.SplitTerms("サービス保護"));

        Assert.Contains("サービス保護", snippet, StringComparison.Ordinal);
        Assert.StartsWith("…", snippet, StringComparison.Ordinal);
        Assert.True(snippet.Length < 120);
    }
}

public class CrossSearchTests
{
    [Fact]
    public void 空の検索語では結果を返さない()
    {
        Assert.Empty(CrossSearch.Search(TestData.Data, ""));
    }

    [Fact]
    public void 章とパラメータと出典を横断して拾う()
    {
        var hits = CrossSearch.Search(TestData.Data, "Dataverse");

        Assert.Contains(hits, h => h.Kind == HitKind.Chapter);
        Assert.Contains(hits, h => h.Kind == HitKind.Parameter);
        Assert.Contains(hits, h => h.Kind == HitKind.Source);
    }

    [Fact]
    public void 対象種別を外すとその種別は含まれない()
    {
        var hits = CrossSearch.Search(
            TestData.Data, "Dataverse", includeChapters: false, includeParameters: true, includeSources: false);

        Assert.NotEmpty(hits);
        Assert.All(hits, h => Assert.Equal(HitKind.Parameter, h.Kind));
    }

    [Fact]
    public void 一致数の多い順に並ぶ()
    {
        var hits = CrossSearch.Search(TestData.Data, "Copilot");

        Assert.NotEmpty(hits);
        var scores = hits.Select(h => h.Score).ToList();
        Assert.Equal(scores.OrderByDescending(s => s), scores);
    }

    [Fact]
    public void 章の検索結果には章番号が入る()
    {
        var hits = CrossSearch.Search(TestData.Data, "行サイズ", includeParameters: false, includeSources: false);

        Assert.NotEmpty(hits);
        Assert.All(hits, h => Assert.InRange(h.ChapterNo, 1, 16));
    }

    [Fact]
    public void パラメータIDで直接引ける()
    {
        var hits = CrossSearch.Search(TestData.Data, "CPS-042");

        Assert.Contains(hits, h => h.Kind == HitKind.Parameter && h.Key == "CPS-042");
    }

    [Fact]
    public void 種別ごとの表示名が付く()
    {
        var hits = CrossSearch.Search(TestData.Data, "Power Pages");

        Assert.All(hits, h => Assert.False(string.IsNullOrEmpty(h.KindLabel)));
    }
}

public class HtmlComposerTests
{
    [Fact]
    public void 章HTMLにはCSSと見出しが含まれる()
    {
        var chapter = TestData.Data.Chapters[3];

        var html = HtmlComposer.BuildChapter(TestData.Data, chapter);

        Assert.StartsWith("<!DOCTYPE html>", html, StringComparison.Ordinal);
        Assert.Contains("table.tbl", html, StringComparison.Ordinal);
        Assert.Contains(chapter.Title, html, StringComparison.Ordinal);
    }

    [Fact]
    public void 強調表示は本文だけを囲む()
    {
        const string html = "<p class=\"note\">Dataverse の上限</p>";

        var result = HtmlComposer.Highlight(html, TextMatcher.SplitTerms("dataverse"));

        Assert.Contains("<mark>Dataverse</mark>", result, StringComparison.Ordinal);
        Assert.Contains("class=\"note\"", result, StringComparison.Ordinal);
    }

    [Fact]
    public void タグの中の文字列は強調しない()
    {
        const string html = "<a href=\"https://example.com/note\">本文</a>";

        var result = HtmlComposer.Highlight(html, TextMatcher.SplitTerms("note"));

        Assert.DoesNotContain("<mark>", result, StringComparison.Ordinal);
    }

    [Fact]
    public void 語を指定しなければ元のHTMLのままになる()
    {
        const string html = "<p>そのまま</p>";

        Assert.Equal(html, HtmlComposer.Highlight(html, []));
    }

    [Fact]
    public void 案内文のHTMLを作れる()
    {
        var html = HtmlComposer.BuildPlaceholder(TestData.Data, "章を選んでください。");

        Assert.Contains("章を選んでください。", html, StringComparison.Ordinal);
    }
}

public class CsvExporterTests
{
    [Fact]
    public void パラメータCSVは見出し行と件数が一致する()
    {
        var rows = TestData.Data.Parameters.Take(5).ToList();

        var csv = CsvExporter.ToCsv(rows);
        var lines = csv.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal(6, lines.Length);
        Assert.StartsWith("No,区分,区分名,パラメータID", lines[0], StringComparison.Ordinal);
    }

    [Fact]
    public void カンマと引用符はエスケープされる()
    {
        var parameter = new SpecParameter
        {
            No = 1,
            Id = "X-001",
            Name = "a,b",
            Range = "\"引用\"",
        };

        var csv = CsvExporter.ToCsv([parameter]);

        Assert.Contains("\"a,b\"", csv, StringComparison.Ordinal);
        Assert.Contains("\"\"\"引用\"\"\"", csv, StringComparison.Ordinal);
    }

    [Fact]
    public void 出典CSVも出力できる()
    {
        var csv = CsvExporter.ToCsv(TestData.Data.Sources);
        var lines = csv.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal(TestData.Data.Sources.Count + 1, lines.Length);
        Assert.StartsWith("出典ID,文書タイトル", lines[0], StringComparison.Ordinal);
    }

    [Fact]
    public void BOM付きUTF8で保存される()
    {
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + ".csv");
        try
        {
            CsvExporter.Save(path, CsvExporter.ToCsv(TestData.Data.Parameters.Take(2)));
            var bytes = File.ReadAllBytes(path);

            Assert.True(bytes.Length > 3);
            Assert.Equal(0xEF, bytes[0]);
            Assert.Equal(0xBB, bytes[1]);
            Assert.Equal(0xBF, bytes[2]);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
