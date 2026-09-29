using PpSpecViewer.Core;
using PpSpecViewer.Core.Learn;

namespace PpSpecViewer.Tests;

public class LearnPageParserTests
{
    private const string Sample = """
        <html><head>
        <title>Requests limits and allocations - Power Platform | Microsoft Learn</title>
        <meta name="ms.date" content="2026-09-08T00:00:00Z">
        <meta content="2026-09-22T19:04:00Z" name="updated_at">
        <meta name="ms.service" content="power-platform">
        <meta name="original_content_git_url" content="https://github.com/MicrosoftDocs/x/blob/live/a.md">
        </head><body>
        <nav>ナビは本文ではない</nav>
        <main>
        <h1>Requests limits</h1>
        <p>1 ユーザーあたり <b>40,000</b> 要求&nbsp;/ 24 時間。</p>
        <script>var x = "これは本文ではない";</script>
        <table><tr><th>ライセンス</th><th>上限</th></tr><tr><td>Premium</td><td>40,000</td></tr></table>
        <ul><li>行サイズは 8,060 バイト</li></ul>
        </main>
        <footer>フッター</footer>
        </body></html>
        """;

    [Fact]
    public void メタ情報を属性の順序によらず読み取れる()
    {
        var meta = LearnPageParser.ReadMeta(Sample);

        Assert.Equal("2026-09-08T00:00:00Z", meta["ms.date"]);
        Assert.Equal("2026-09-22T19:04:00Z", meta["updated_at"]);
        Assert.Equal("power-platform", meta["ms.service"]);
    }

    [Fact]
    public void 記事として解析できる()
    {
        var article = LearnPageParser.Parse("S-01", "https://example.test/a", Sample, DateTimeOffset.Now);

        Assert.Equal("S-01", article.SourceId);
        Assert.Equal("2026-09-08", article.MsDate);
        Assert.Equal("2026-09-22", article.UpdatedAt);
        Assert.StartsWith("Requests limits and allocations", article.Title, StringComparison.Ordinal);
        Assert.Contains("github.com", article.OriginalGitUrl, StringComparison.Ordinal);
        Assert.NotEmpty(article.TextHash);
    }

    [Fact]
    public void 本文はmain要素だけを対象にする()
    {
        var text = LearnPageParser.ExtractText(Sample);

        Assert.Contains("40,000", text, StringComparison.Ordinal);
        Assert.Contains("8,060", text, StringComparison.Ordinal);
        Assert.DoesNotContain("ナビは本文ではない", text, StringComparison.Ordinal);
        Assert.DoesNotContain("フッター", text, StringComparison.Ordinal);
        Assert.DoesNotContain("これは本文ではない", text, StringComparison.Ordinal);
        Assert.DoesNotContain("<", text, StringComparison.Ordinal);
    }

    [Fact]
    public void 目次や操作ボタンなどの画面部品は落とす()
    {
        const string html = """
            <main>
            <div class="toolbar"><button>Table of contents</button><button>Ask Learn</button></div>
            <h1>本当の見出し</h1>
            <p>本文です。</p>
            <h2>Was this page helpful?</h2><p>Yes</p><p>No</p>
            <p>Additional resources</p>
            </main>
            """;

        var text = LearnPageParser.ExtractText(html);

        Assert.StartsWith("本当の見出し", text, StringComparison.Ordinal);
        Assert.Contains("本文です。", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Table of contents", text, StringComparison.Ordinal);
    }

    [Fact]
    public void 末尾の定型ブロックは落とす()
    {
        var body = string.Join("", Enumerable.Range(1, 15).Select(i => $"<p>本文 {i}</p>"));
        var html = $"<main><h1>見出し</h1>{body}<h2>Additional resources</h2><p>関連</p></main>";

        var text = LearnPageParser.ExtractText(html);

        Assert.Contains("本文 15", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Additional resources", text, StringComparison.Ordinal);
        Assert.DoesNotContain("関連", text, StringComparison.Ordinal);
    }

    [Fact]
    public void 実体参照は文字に戻る()
    {
        var text = LearnPageParser.ExtractText("<main><p>A&nbsp;B &amp; C</p></main>");

        Assert.Contains("A B & C", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("2026-09-08T00:00:00Z", "2026-09-08")]
    [InlineData("09/08/2026", "2026-09-08")]
    [InlineData("2026-09-08", "2026-09-08")]
    [InlineData("", "")]
    public void 日付はyyyyMMddに正規化される(string input, string expected)
    {
        Assert.Equal(expected, LearnPageParser.NormalizeDate(input));
    }

    [Theory]
    [InlineData("2026-09-08 (2026-09-09)", "2026-09-08", "2026-09-09")]
    [InlineData("2026-04-28", "2026-04-28", "")]
    [InlineData("—", "", "")]
    public void 記録済みの日付を取り出せる(string recorded, string msDate, string updatedAt)
    {
        var (a, b) = LearnPageParser.ParseRecordedDates(recorded);

        Assert.Equal(msDate, a);
        Assert.Equal(updatedAt, b);
    }

    [Fact]
    public void 内容が変わるとハッシュも変わる()
    {
        Assert.NotEqual(LearnPageParser.Hash("a"), LearnPageParser.Hash("b"));
        Assert.Equal(LearnPageParser.Hash("a"), LearnPageParser.Hash("a"));
    }
}

public class ValueVerifierTests
{
    [Fact]
    public void 桁の小さい数値は照合対象にしない()
    {
        Assert.False(ValueVerifier.IsSignificant("1"));
        Assert.False(ValueVerifier.IsSignificant("30"));
        Assert.True(ValueVerifier.IsSignificant("500"));
        Assert.True(ValueVerifier.IsSignificant("8,060"));
    }

    [Fact]
    public void 既定値と範囲から数値を取り出す()
    {
        var p = new SpecParameter { Id = "DV-001", Default = "—", Range = "8,060（内部オーバーヘッド込み・拡張不可）" };

        var values = ValueVerifier.ExtractValues(p);

        Assert.Equal(["8,060"], values);
    }

    [Fact]
    public void 本文に記録値があれば一致になる()
    {
        var p = new SpecParameter { Id = "DV-001", Range = "8,060 バイト" };

        var check = ValueVerifier.Check(p, "The maximum allowable table row size of 8,060 bytes.");

        Assert.True(check.AllFound);
        Assert.Equal("一致", check.Summary);
    }

    [Fact]
    public void 区切り記号の有無は問わない()
    {
        var p = new SpecParameter { Id = "X", Range = "40,000" };

        var check = ValueVerifier.Check(p, "up to 40000 requests");

        Assert.True(check.AllFound);
    }

    [Fact]
    public void 本文に無い数値は要確認になる()
    {
        var p = new SpecParameter { Id = "X", Range = "6,000 / 300 秒" };

        var check = ValueVerifier.Check(p, "now 9,000 requests within 300 seconds");

        Assert.False(check.AllFound);
        Assert.Contains("6,000", check.MissingValues);
        Assert.Contains("要確認", check.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public void 数値が無いパラメータは対象外になる()
    {
        var p = new SpecParameter { Id = "X", Default = "—", Range = "【非サポート】" };

        var check = ValueVerifier.Check(p, "any text");

        Assert.False(check.HasNumericValue);
        Assert.Equal("数値なし", check.Summary);
    }
}

public class TextDiffTests
{
    [Fact]
    public void 同一なら差分は0()
    {
        var diff = TextDiff.Compare("a\nb\nc", "a\nb\nc");

        Assert.Equal(0, diff.Changed);
        Assert.Empty(diff.Samples);
    }

    [Fact]
    public void 追加と削除を数える()
    {
        var diff = TextDiff.Compare("a\nb\nc", "a\nx\nc\nd");

        Assert.Equal(1, diff.Removed);
        Assert.Equal(2, diff.Added);
        Assert.Contains(diff.Samples, s => s.Mark == '-' && s.Text == "b");
        Assert.Contains(diff.Samples, s => s.Mark == '+' && s.Text == "x");
    }

    [Fact]
    public void 前回が無い場合は全行が追加になる()
    {
        var diff = TextDiff.Compare(null, "a\nb");

        Assert.Equal(2, diff.Added);
        Assert.Equal(0, diff.Removed);
    }
}

public class UpdateStoreTests
{
    [Fact]
    public void 保存した記事を読み戻せる()
    {
        using var temp = new TempFolder();
        var store = new UpdateStore(temp.Path);
        var article = NewArticle("S-01", "本文1");

        store.SaveArticle(article);
        var loaded = store.LoadArticle("S-01");

        Assert.NotNull(loaded);
        Assert.Equal("本文1", loaded!.Text);
        Assert.True(File.Exists(store.TextPath("S-01")));
    }

    [Fact]
    public void 内容が変わると前回分が退避される()
    {
        using var temp = new TempFolder();
        var store = new UpdateStore(temp.Path);

        store.SaveArticle(NewArticle("S-01", "本文1"));
        store.SaveArticle(NewArticle("S-01", "本文2"));

        Assert.Equal("本文2", store.LoadArticle("S-01")!.Text);
        Assert.Equal("本文1", store.LoadPreviousArticle("S-01")!.Text);
    }

    [Fact]
    public void 確認結果の一覧を保存して読み戻せる()
    {
        using var temp = new TempFolder();
        var store = new UpdateStore(temp.Path);
        var index = new UpdateIndex
        {
            LastRunAt = DateTimeOffset.Now,
            BaselineReferencedOn = "2026-09-19",
            Results = [new SourceUpdateResult { SourceId = "S-01", Status = SourceCheckStatus.Updated }],
        };

        store.SaveIndex(index);
        var loaded = store.LoadIndex();

        Assert.NotNull(loaded);
        Assert.Single(loaded!.Results);
        Assert.Equal(SourceCheckStatus.Updated, loaded.Results[0].Status);
        Assert.Equal("2026-09-19", loaded.BaselineReferencedOn);
    }

    private static LearnArticle NewArticle(string id, string text) => new()
    {
        SourceId = id,
        Url = "https://example.test/" + id,
        Text = text,
        TextHash = LearnPageParser.Hash(text),
        FetchedAt = DateTimeOffset.Now,
    };
}

public class UpdateServiceTests
{
    [Fact]
    public async Task 記録より新しい版なら更新ありになる()
    {
        using var temp = new TempFolder();
        var data = SmallData();
        var client = new FakeLearnClient(Page("2026-09-30", "2026-09-30", "row size is 9,999 bytes"));
        var service = new UpdateService(data, client, new UpdateStore(temp.Path));

        var results = await service.RunAsync();

        var result = Assert.Single(results);
        Assert.Equal(SourceCheckStatus.Updated, result.Status);
        Assert.Equal("2026-09-30", result.LatestMsDate);
        Assert.Equal("更新あり", result.StatusLabel);
    }

    [Fact]
    public async Task 記録と同じ版なら変更なしになる()
    {
        using var temp = new TempFolder();
        var data = SmallData();
        var client = new FakeLearnClient(Page("2026-09-08", "2026-09-09", "row size of 8,060 bytes"));
        var service = new UpdateService(data, client, new UpdateStore(temp.Path));

        var results = await service.RunAsync();

        Assert.Equal(SourceCheckStatus.Unchanged, results[0].Status);
    }

    [Fact]
    public async Task 取得に失敗したら理由が残る()
    {
        using var temp = new TempFolder();
        var data = SmallData();
        var client = new FakeLearnClient(null);
        var service = new UpdateService(data, client, new UpdateStore(temp.Path));

        var results = await service.RunAsync();

        Assert.Equal(SourceCheckStatus.Failed, results[0].Status);
        Assert.False(string.IsNullOrEmpty(results[0].Error));
    }

    [Fact]
    public async Task 記録値が本文から消えていれば要確認になる()
    {
        using var temp = new TempFolder();
        var data = SmallData();
        var client = new FakeLearnClient(Page("2026-09-30", "2026-09-30", "row size is 9,999 bytes"));
        var service = new UpdateService(data, client, new UpdateStore(temp.Path));

        var results = await service.RunAsync();

        var check = Assert.Single(results[0].ValueChecks);
        Assert.Equal("DV-001", check.ParameterId);
        Assert.False(check.AllFound);
        Assert.Contains("8,060", check.MissingValues);
        Assert.Equal(1, results[0].ValueMismatchCount);
    }

    [Fact]
    public async Task 記録値が残っていれば一致になる()
    {
        using var temp = new TempFolder();
        var data = SmallData();
        var client = new FakeLearnClient(Page("2026-09-30", "2026-09-30", "maximum row size of 8,060 bytes"));
        var service = new UpdateService(data, client, new UpdateStore(temp.Path));

        var results = await service.RunAsync();

        Assert.Equal(0, results[0].ValueMismatchCount);
    }

    [Fact]
    public async Task 二回目の取得で本文の差分行数が出る()
    {
        using var temp = new TempFolder();
        var data = SmallData();
        var store = new UpdateStore(temp.Path);

        var first = new UpdateService(data, new FakeLearnClient(Page("2026-09-30", "2026-09-30", "old line 8,060")), store);
        await first.RunAsync();

        var second = new UpdateService(data, new FakeLearnClient(Page("2026-10-01", "2026-10-01", "new line 8,060")), store);
        var results = await second.RunAsync();

        Assert.True(results[0].HasPreviousSnapshot);
        Assert.True(results[0].ChangedLines > 0);
    }

    [Fact]
    public async Task 結果は保存され次回起動時に読み戻せる()
    {
        using var temp = new TempFolder();
        var data = SmallData();
        var store = new UpdateStore(temp.Path);
        var service = new UpdateService(data, new FakeLearnClient(Page("2026-09-30", "2026-09-30", "x")), store);

        await service.RunAsync();
        var reloaded = new UpdateService(data, new FakeLearnClient(null), store).LoadStoredResults();

        Assert.Single(reloaded);
        Assert.Equal(SourceCheckStatus.Updated, reloaded[0].Status);
        Assert.NotNull(store.LoadIndex()!.LastRunAt);
    }

    [Fact]
    public async Task 他の出典に書かれていれば要確認にしない()
    {
        using var temp = new TempFolder();
        var store = new UpdateStore(temp.Path);

        // 同じパラメータが 2 つの出典を根拠にしており、値は片方にだけ書かれている。
        var data = SmallData();
        data.Sources.Add(new SpecSource
        {
            Id = "S-99",
            Title = "もう一方の出典",
            Url = "https://example.test/other",
            Updated = "2026-09-08 (2026-09-09)",
            UsedBy = ["DV-001"],
        });
        data.Parameters[0].Sources = ["S-31", "S-99"];

        var client = new RoutingLearnClient(new Dictionary<string, string>
        {
            ["https://example.test/row-size"] = Page("2026-09-30", "2026-09-30", "値の記載はこちらには無い"),
            ["https://example.test/other"] = Page("2026-09-08", "2026-09-09", "maximum row size of 8,060 bytes"),
        });
        var service = new UpdateService(data, client, store);

        var results = await service.RunAsync();

        Assert.All(results, r => Assert.Equal(0, r.ValueMismatchCount));
    }

    [Fact]
    public void 未取得の出典はNotCheckedで返る()
    {
        using var temp = new TempFolder();
        var service = new UpdateService(SmallData(), new FakeLearnClient(null), new UpdateStore(temp.Path));

        var results = service.LoadStoredResults();

        Assert.Single(results);
        Assert.Equal(SourceCheckStatus.NotChecked, results[0].Status);
        Assert.Equal("未取得", results[0].StatusLabel);
        Assert.Contains("DV-001", results[0].AffectedParameterIds);
    }

    [Fact]
    public async Task 進捗が通知される()
    {
        using var temp = new TempFolder();
        var reports = new List<UpdateProgress>();
        var service = new UpdateService(SmallData(), new FakeLearnClient(Page("2026-09-08", "2026-09-09", "x")),
            new UpdateStore(temp.Path));

        await service.RunAsync(null, new Progress<UpdateProgress>(reports.Add));

        // Progress<T> は同期コンテキスト経由のため、届くまで少し待つ。
        for (var i = 0; i < 50 && reports.Count == 0; i++)
        {
            await Task.Delay(20);
        }

        Assert.NotEmpty(reports);
        Assert.Equal(1, reports[^1].Total);
    }

    private static string Page(string msDate, string updatedAt, string body) => $"""
        <html><head><title>t</title>
        <meta name="ms.date" content="{msDate}T00:00:00Z">
        <meta name="updated_at" content="{updatedAt}T10:00:00Z">
        </head><body><main><p>{body}</p></main></body></html>
        """;

    private static SpecData SmallData() => new()
    {
        Meta = new SpecMeta { ReferencedOn = "2026-09-19" },
        Sources =
        [
            new SpecSource
            {
                Id = "S-31",
                Title = "Maximum row size",
                Url = "https://example.test/row-size",
                Updated = "2026-09-08 (2026-09-09)",
                UsedBy = ["DV-001"],
            },
        ],
        Parameters =
        [
            new SpecParameter
            {
                Id = "DV-001",
                Name = "テーブル行サイズの上限",
                Range = "8,060（内部オーバーヘッド込み・拡張不可）",
                Sources = ["S-31"],
            },
        ],
        Chapters = [new Chapter { No = 1, Title = "1. dummy", Text = "dummy" }],
    };

    private sealed class FakeLearnClient(string? html) : ILearnClient
    {
        public Task<LearnFetchResult> GetAsync(string url, CancellationToken cancellationToken) =>
            Task.FromResult(html is null
                ? LearnFetchResult.Fail(404, "HTTP 404 Not Found")
                : LearnFetchResult.Ok(200, html));
    }

    /// <summary>URL ごとに別のページを返す。</summary>
    private sealed class RoutingLearnClient(IReadOnlyDictionary<string, string> pages) : ILearnClient
    {
        public Task<LearnFetchResult> GetAsync(string url, CancellationToken cancellationToken) =>
            Task.FromResult(pages.TryGetValue(url, out var html)
                ? LearnFetchResult.Ok(200, html)
                : LearnFetchResult.Fail(404, "HTTP 404 Not Found"));
    }
}

/// <summary>テスト用の一時フォルダー。</summary>
internal sealed class TempFolder : IDisposable
{
    internal TempFolder()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "PpSpecViewerTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    internal string Path { get; }

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (IOException)
        {
            // 後始末に失敗してもテスト結果には影響させない。
        }
    }
}
