using System.Globalization;

namespace PpSpecViewer.Core.Learn;

/// <summary>
/// Microsoft Learn から出典ページの最新版を取得し、調査時点の記録と突き合わせる。
/// 数値そのものの書き換えは行わず、「更新の有無」「記録値がまだ書かれているか」を示す。
/// </summary>
public sealed class UpdateService
{
    private readonly SpecData _data;
    private readonly ILearnClient _client;
    private readonly UpdateStore _store;

    public UpdateService(SpecData data, ILearnClient client, UpdateStore store)
    {
        _data = data ?? throw new ArgumentNullException(nameof(data));
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _store = store ?? throw new ArgumentNullException(nameof(store));
    }

    /// <summary>同時に取得する本数。</summary>
    public int MaxConcurrency { get; init; } = 3;

    public UpdateStore Store => _store;

    /// <summary>保存済みの結果を読み込む（未取得の出典は NotChecked で埋める）。</summary>
    public IReadOnlyList<SourceUpdateResult> LoadStoredResults()
    {
        var index = _store.LoadIndex();
        var stored = index?.Results.ToDictionary(r => r.SourceId, StringComparer.OrdinalIgnoreCase)
                     ?? new Dictionary<string, SourceUpdateResult>(StringComparer.OrdinalIgnoreCase);

        var results = new List<SourceUpdateResult>();
        foreach (var source in _data.Sources)
        {
            if (stored.TryGetValue(source.Id, out var hit))
            {
                results.Add(hit);
            }
            else
            {
                results.Add(NewResult(source));
            }
        }

        return results;
    }

    public DateTimeOffset? LastRunAt => _store.LoadIndex()?.LastRunAt;

    /// <summary>指定した出典（省略時は全件）の最新版を取得して突き合わせる。</summary>
    public async Task<IReadOnlyList<SourceUpdateResult>> RunAsync(
        IEnumerable<SpecSource>? targets = null,
        IProgress<UpdateProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var list = (targets ?? _data.Sources).ToList();
        var total = list.Count;
        var done = 0;
        var results = new SourceUpdateResult[total];

        using var gate = new SemaphoreSlim(Math.Max(1, MaxConcurrency));
        var tasks = list.Select(async (source, index) =>
        {
            await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                var result = await CheckAsync(source, cancellationToken).ConfigureAwait(false);
                results[index] = result;
                var finished = Interlocked.Increment(ref done);
                progress?.Report(new UpdateProgress(finished, total, source.Id, result.StatusLabel));
            }
            finally
            {
                gate.Release();
            }
        }).ToList();

        await Task.WhenAll(tasks).ConfigureAwait(false);

        ApplyCrossSourceVerdicts(results);
        Merge(results);
        return results;
    }

    /// <summary>
    /// 値の照合を出典単位ではなくパラメータ単位で確定させる。
    /// 1 つのパラメータが複数の出典を根拠にしている場合、どれか 1 つに書かれていれば「一致」とする。
    /// </summary>
    private void ApplyCrossSourceVerdicts(IReadOnlyList<SourceUpdateResult?> results)
    {
        var texts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        string TextOf(string sourceId)
        {
            if (texts.TryGetValue(sourceId, out var cached))
            {
                return cached;
            }

            var text = _store.LoadArticle(sourceId)?.Text ?? "";
            texts[sourceId] = text;
            return text;
        }

        foreach (var result in results)
        {
            if (result is null)
            {
                continue;
            }

            foreach (var check in result.ValueChecks)
            {
                if (check.MissingValues.Count == 0)
                {
                    continue;
                }

                var parameter = _data.FindParameter(check.ParameterId);
                if (parameter is null)
                {
                    continue;
                }

                var others = parameter.Sources
                    .Where(id => !string.Equals(id, result.SourceId, StringComparison.OrdinalIgnoreCase))
                    .Select(TextOf)
                    .Where(t => t.Length > 0)
                    .ToList();
                if (others.Count == 0)
                {
                    continue;
                }

                check.MissingValues.RemoveAll(value =>
                {
                    var bare = value.Replace(",", "", StringComparison.Ordinal);
                    return others.Any(text =>
                        text.Contains(value, StringComparison.OrdinalIgnoreCase) ||
                        text.Replace(",", "", StringComparison.Ordinal)
                            .Contains(bare, StringComparison.OrdinalIgnoreCase));
                });
            }
        }
    }

    /// <summary>1 件を取得して突き合わせる。</summary>
    public async Task<SourceUpdateResult> CheckAsync(SpecSource source, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);

        var result = NewResult(source);
        var fetched = await _client.GetAsync(source.Url, cancellationToken).ConfigureAwait(false);
        result.FetchedAt = DateTimeOffset.Now;

        if (!fetched.Success || fetched.Html is null)
        {
            result.Status = SourceCheckStatus.Failed;
            result.Error = fetched.Error ?? "取得できませんでした。";
            return result;
        }

        var article = LearnPageParser.Parse(source.Id, source.Url, fetched.Html, result.FetchedAt.Value);
        var previous = _store.LoadArticle(source.Id);

        result.LatestMsDate = article.MsDate;
        result.LatestUpdatedAt = article.UpdatedAt;
        result.Status = IsNewer(source.Updated, article) ? SourceCheckStatus.Updated : SourceCheckStatus.Unchanged;

        if (previous is not null)
        {
            result.HasPreviousSnapshot = true;
            result.ChangedLines = string.Equals(previous.TextHash, article.TextHash, StringComparison.Ordinal)
                ? 0
                : TextDiff.Compare(previous.Text, article.Text, sampleLimit: 0).Changed;
        }

        foreach (var parameter in _data.Parameters.Where(p => p.Sources.Contains(source.Id, StringComparer.OrdinalIgnoreCase)))
        {
            result.ValueChecks.Add(ValueVerifier.Check(parameter, article.Text));
        }

        _store.SaveArticle(article);
        return result;
    }

    /// <summary>記録済みの日付より新しい版かどうか。</summary>
    public static bool IsNewer(string? recordedUpdated, LearnArticle article)
    {
        ArgumentNullException.ThrowIfNull(article);

        var (recordedMsDate, recordedUpdatedAt) = LearnPageParser.ParseRecordedDates(recordedUpdated);
        return IsAfter(article.MsDate, recordedMsDate) || IsAfter(article.UpdatedAt, recordedUpdatedAt);
    }

    private static bool IsAfter(string? latest, string? recorded)
    {
        if (string.IsNullOrEmpty(latest) || string.IsNullOrEmpty(recorded))
        {
            return false;
        }

        return DateOnly.TryParse(latest, CultureInfo.InvariantCulture, out var a)
               && DateOnly.TryParse(recorded, CultureInfo.InvariantCulture, out var b)
               && a > b;
    }

    /// <summary>今回の結果を保存済みの一覧へ反映する。</summary>
    private void Merge(IEnumerable<SourceUpdateResult> fresh)
    {
        var index = _store.LoadIndex() ?? new UpdateIndex();
        var map = index.Results.ToDictionary(r => r.SourceId, StringComparer.OrdinalIgnoreCase);
        foreach (var result in fresh.Where(r => r is not null))
        {
            map[result.SourceId] = result;
        }

        index.Results = _data.Sources
            .Select(s => map.TryGetValue(s.Id, out var hit) ? hit : NewResult(s))
            .ToList();
        index.LastRunAt = DateTimeOffset.Now;
        index.BaselineReferencedOn = _data.Meta.ReferencedOn;
        _store.SaveIndex(index);
    }

    private SourceUpdateResult NewResult(SpecSource source) => new()
    {
        SourceId = source.Id,
        Title = source.Title,
        Url = source.Url,
        RecordedUpdated = source.Updated,
        AffectedParameterIds = [.. source.UsedBy],
    };
}
