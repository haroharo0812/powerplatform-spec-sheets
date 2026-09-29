using PpSpecViewer.Core;

namespace PpSpecViewer.Tests;

public class ParameterQueryTests
{
    [Theory]
    [InlineData("ENV", 30)]
    [InlineData("DV", 50)]
    [InlineData("APP", 22)]
    [InlineData("FLW", 53)]
    [InlineData("RPA", 14)]
    [InlineData("PGS", 18)]
    [InlineData("CPS", 45)]
    [InlineData("AIB", 13)]
    [InlineData("CON", 17)]
    [InlineData("GOV", 18)]
    [InlineData("ALM", 7)]
    [InlineData("LIC", 32)]
    [InlineData("OPS", 18)]
    public void 区分で絞ると区分別件数と一致する(string group, int expected)
    {
        var result = ParameterQuery.Apply(TestData.Data.Parameters, new ParameterFilter { Group = group });

        Assert.Equal(expected, result.Count);
        Assert.All(result, p => Assert.Equal(group, p.Group));
    }

    [Fact]
    public void 区分別件数の合計が総数と一致する()
    {
        var counts = ParameterQuery.CountByGroup(TestData.Data.Parameters);

        Assert.Equal(TestData.Data.Parameters.Count, counts.Values.Sum());
        Assert.Equal(TestData.Data.Groups.Count, counts.Count);
        foreach (var group in TestData.Data.Groups)
        {
            Assert.Equal(group.Count, counts[group.Code]);
        }
    }

    [Fact]
    public void 条件を指定しなければ全件を返す()
    {
        var result = ParameterQuery.Apply(TestData.Data.Parameters, new ParameterFilter());

        Assert.Equal(TestData.Data.Parameters.Count, result.Count);
    }

    [Fact]
    public void キーワードは複数語のAND条件になる()
    {
        var single = ParameterQuery.Apply(TestData.Data.Parameters, new ParameterFilter { Keyword = "タイムアウト" });
        var both = ParameterQuery.Apply(
            TestData.Data.Parameters, new ParameterFilter { Keyword = "タイムアウト 秒" });

        Assert.NotEmpty(single);
        Assert.True(both.Count <= single.Count);
        Assert.All(both, p =>
        {
            Assert.Contains("タイムアウト", p.SearchText, StringComparison.Ordinal);
            Assert.Contains("秒", p.SearchText, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void キーワードは大文字小文字と全角半角を区別しない()
    {
        var upper = ParameterQuery.Apply(TestData.Data.Parameters, new ParameterFilter { Keyword = "DATAVERSE" });
        var lower = ParameterQuery.Apply(TestData.Data.Parameters, new ParameterFilter { Keyword = "dataverse" });
        var wide = ParameterQuery.Apply(TestData.Data.Parameters, new ParameterFilter { Keyword = "ｄａｔａｖｅｒｓｅ" });

        Assert.NotEmpty(upper);
        Assert.Equal(upper.Count, lower.Count);
        Assert.Equal(upper.Count, wide.Count);
    }

    [Fact]
    public void 出典で絞るとその出典を根拠にする行だけになる()
    {
        var result = ParameterQuery.Apply(TestData.Data.Parameters, new ParameterFilter { SourceId = "S-03" });

        Assert.NotEmpty(result);
        Assert.All(result, p => Assert.Contains("S-03", p.Sources));
    }

    [Fact]
    public void 制限のみに絞ると非サポートか変更不可を含む()
    {
        var result = ParameterQuery.Apply(
            TestData.Data.Parameters, new ParameterFilter { OnlyRestrictions = true });

        Assert.NotEmpty(result);
        Assert.All(result, p => Assert.True(ParameterQuery.HasRestriction(p)));
    }

    [Fact]
    public void 区分とキーワードは同時に効く()
    {
        var result = ParameterQuery.Apply(
            TestData.Data.Parameters,
            new ParameterFilter { Group = "FLW", Keyword = "リトライ" });

        Assert.NotEmpty(result);
        Assert.All(result, p =>
        {
            Assert.Equal("FLW", p.Group);
            Assert.Contains("リトライ", p.SearchText, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void 該当しないキーワードは0件になる()
    {
        var result = ParameterQuery.Apply(
            TestData.Data.Parameters, new ParameterFilter { Keyword = "存在しない語句ZZZ" });

        Assert.Empty(result);
    }

    [Fact]
    public void 主要なパラメータを特定できる()
    {
        var data = TestData.Data;

        var rowSize = data.FindParameter("DV-001");
        Assert.NotNull(rowSize);
        Assert.Contains("8,060", rowSize!.Range, StringComparison.Ordinal);

        var concurrency = data.FindParameter("FLW-020");
        Assert.NotNull(concurrency);
        Assert.Contains("25", concurrency!.Default, StringComparison.Ordinal);

        var credits = data.FindParameter("AIB-006");
        Assert.NotNull(credits);
        Assert.Contains("2026-11-01", credits!.Range, StringComparison.Ordinal);
    }
}
