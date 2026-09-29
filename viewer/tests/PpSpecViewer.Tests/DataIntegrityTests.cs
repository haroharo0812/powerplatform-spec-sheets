using PpSpecViewer.Core;

namespace PpSpecViewer.Tests;

/// <summary>アプリの表示内容が納品物（HTML／Word／Excel）と食い違わないことを確認する。</summary>
public class DataIntegrityTests
{
    [Fact]
    public void パラメータIDは一意()
    {
        var ids = TestData.Data.Parameters.Select(p => p.Id).ToList();

        Assert.Equal(ids.Count, ids.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void パラメータの通し番号は1から連番()
    {
        var numbers = TestData.Data.Parameters.Select(p => p.No).ToList();

        Assert.Equal(Enumerable.Range(1, TestData.Data.Parameters.Count), numbers);
    }

    [Fact]
    public void パラメータのID接頭辞と区分が一致する()
    {
        foreach (var p in TestData.Data.Parameters)
        {
            Assert.StartsWith(p.Group + "-", p.Id, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void すべてのパラメータに名前と区分名がある()
    {
        foreach (var p in TestData.Data.Parameters)
        {
            Assert.False(string.IsNullOrWhiteSpace(p.Name), $"{p.Id} に名前がありません。");
            Assert.False(string.IsNullOrWhiteSpace(p.GroupName), $"{p.Id} に区分名がありません。");
        }
    }

    [Fact]
    public void パラメータが参照する出典はすべて出典一覧に存在する()
    {
        var known = TestData.Data.Sources.Select(s => s.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var p in TestData.Data.Parameters)
        {
            foreach (var id in p.Sources)
            {
                Assert.True(known.Contains(id), $"{p.Id} が未登録の出典 {id} を参照しています。");
            }
        }
    }

    [Fact]
    public void すべてのパラメータに出典がある()
    {
        foreach (var p in TestData.Data.Parameters)
        {
            Assert.NotEmpty(p.Sources);
        }
    }

    [Fact]
    public void 出典IDは一意でURLはHTTPS()
    {
        var sources = TestData.Data.Sources;
        var ids = sources.Select(s => s.Id).ToList();

        Assert.Equal(ids.Count, ids.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        foreach (var s in sources)
        {
            Assert.StartsWith("https://", s.Url, StringComparison.Ordinal);
            Assert.False(string.IsNullOrWhiteSpace(s.Title), $"{s.Id} にタイトルがありません。");
        }
    }

    [Fact]
    public void 出典の逆引きは実在するパラメータを指す()
    {
        var known = TestData.Data.Parameters.Select(p => p.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var s in TestData.Data.Sources)
        {
            foreach (var id in s.UsedBy)
            {
                Assert.True(known.Contains(id), $"{s.Id} の逆引きに未登録の {id} が含まれます。");
            }
        }
    }

    [Fact]
    public void 逆引きの総数はパラメータ側の出典参照数と一致する()
    {
        var forward = TestData.Data.Parameters.Sum(p => p.Sources.Count);
        var backward = TestData.Data.Sources.Sum(s => s.UsedBy.Count);

        Assert.Equal(forward, backward);
    }

    [Fact]
    public void 重点事項は実在するパラメータを指す()
    {
        var known = TestData.Data.Parameters.Select(p => p.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);

        Assert.NotEmpty(TestData.Data.KeyPoints);
        foreach (var point in TestData.Data.KeyPoints)
        {
            Assert.False(string.IsNullOrWhiteSpace(point.Text));
            foreach (var id in point.Ids)
            {
                // 「AIB-006〜007」のような範囲表記は先頭 ID だけを確認する。
                var head = id.Split('〜')[0].Trim();
                Assert.True(known.Contains(head), $"重点事項が未登録の {head} を指しています。");
            }
        }
    }

    [Fact]
    public void 区分一覧の件数は実データと一致する()
    {
        var counts = ParameterQuery.CountByGroup(TestData.Data.Parameters);

        foreach (var group in TestData.Data.Groups)
        {
            Assert.True(counts.TryGetValue(group.Code, out var actual), $"{group.Code} のパラメータがありません。");
            Assert.Equal(group.Count, actual);
        }
    }

    [Fact]
    public void 章タイトルは番号付きで始まる()
    {
        foreach (var chapter in TestData.Data.Chapters)
        {
            Assert.StartsWith($"{chapter.No}.", chapter.Title, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void 主要な確定値が本文に含まれる()
    {
        var all = string.Join(" ", TestData.Data.Chapters.Select(c => c.Text));

        Assert.Contains("8,060", all, StringComparison.Ordinal);
        Assert.Contains("6,000", all, StringComparison.Ordinal);
        Assert.Contains("2026年11月1日", all, StringComparison.Ordinal);
        Assert.Contains("125", all, StringComparison.Ordinal);
    }
}
