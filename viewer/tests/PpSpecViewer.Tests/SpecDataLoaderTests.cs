using PpSpecViewer.Core;

namespace PpSpecViewer.Tests;

public class SpecDataLoaderTests
{
    [Fact]
    public void 収録件数が納品物と一致する()
    {
        var data = TestData.Data;

        Assert.Equal(16, data.Chapters.Count);
        Assert.Equal(337, data.Parameters.Count);
        Assert.Equal(39, data.Sources.Count);
        Assert.Equal(13, data.Groups.Count);
        Assert.Equal(6, data.KeyPoints.Count);
    }

    [Fact]
    public void メタ情報の件数が実データと一致する()
    {
        var data = TestData.Data;

        Assert.Equal(data.Chapters.Count, data.Meta.ChapterCount);
        Assert.Equal(data.Parameters.Count, data.Meta.ParameterCount);
        Assert.Equal(data.Sources.Count, data.Meta.SourceCount);
        Assert.Equal(data.Groups.Count, data.Meta.GroupCount);
        Assert.Equal("1.0", data.Meta.Version);
    }

    [Fact]
    public void 章は1から16まで欠番なく並ぶ()
    {
        var numbers = TestData.Data.Chapters.Select(c => c.No).ToList();

        Assert.Equal(Enumerable.Range(1, 16), numbers);
    }

    [Fact]
    public void 章には本文HTMLと検索用テキストがある()
    {
        foreach (var chapter in TestData.Data.Chapters)
        {
            Assert.False(string.IsNullOrWhiteSpace(chapter.Html), $"{chapter.No} 章の HTML が空です。");
            Assert.False(string.IsNullOrWhiteSpace(chapter.Text), $"{chapter.No} 章のテキストが空です。");
        }
    }

    [Fact]
    public void 節のアンカーは文書内で一意()
    {
        var anchors = TestData.Data.Chapters
            .SelectMany(c => c.Sections)
            .Select(s => s.Anchor)
            .ToList();

        Assert.Equal(anchors.Count, anchors.Distinct().Count());
        Assert.All(anchors, a => Assert.False(string.IsNullOrWhiteSpace(a)));
    }

    [Fact]
    public void 表示用CSSが含まれる()
    {
        Assert.Contains("table.tbl", TestData.Data.Css, StringComparison.Ordinal);
    }

    [Fact]
    public void 空のJSONは例外になる()
    {
        Assert.Throws<InvalidDataException>(() => SpecDataLoader.FromJson(""));
    }

    [Fact]
    public void 章が無いJSONは例外になる()
    {
        const string json = """{"meta":{},"chapters":[],"parameters":[],"sources":[]}""";

        var ex = Assert.Throws<InvalidDataException>(() => SpecDataLoader.FromJson(json));
        Assert.Contains("章データ", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void 埋め込みリソースから読み込める()
    {
        var assembly = typeof(PpSpecViewer.App.Infrastructure.SpecStore).Assembly;

        using var stream = assembly.GetManifestResourceStream(SpecDataLoader.ResourceName);
        Assert.NotNull(stream);
    }

    [Fact]
    public void 埋め込みリソースから読み込んだ内容がファイルと一致する()
    {
        var fromAssembly = SpecDataLoader.FromAssembly(
            typeof(PpSpecViewer.App.Infrastructure.SpecStore).Assembly);

        Assert.Equal(TestData.Data.Parameters.Count, fromAssembly.Parameters.Count);
        Assert.Equal(TestData.Data.Chapters.Count, fromAssembly.Chapters.Count);
        Assert.Equal(TestData.Data.Sources.Count, fromAssembly.Sources.Count);
    }
}
