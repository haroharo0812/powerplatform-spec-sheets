using System.Net;

namespace PpSpecViewer.Core.Learn;

/// <summary>Learn のページを取得する口。テストでは差し替える。</summary>
public interface ILearnClient
{
    Task<LearnFetchResult> GetAsync(string url, CancellationToken cancellationToken);
}

/// <summary>HTTPS で Microsoft Learn のページを取得する。</summary>
public sealed class LearnFetcher : ILearnClient, IDisposable
{
    private readonly HttpClient _client;
    private readonly bool _ownsClient;

    public LearnFetcher(HttpClient? client = null, TimeSpan? timeout = null)
    {
        _ownsClient = client is null;
        _client = client ?? new HttpClient(new HttpClientHandler
        {
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate | DecompressionMethods.Brotli,
            AllowAutoRedirect = true,
        });
        _client.Timeout = timeout ?? TimeSpan.FromSeconds(60);
        if (!_client.DefaultRequestHeaders.Contains("User-Agent"))
        {
            // 既定の UA だと弾く配信元があるため、明示する。
            _client.DefaultRequestHeaders.Add(
                "User-Agent",
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) PpSpecViewer/1.1 (+spec update check)");
            _client.DefaultRequestHeaders.Add("Accept", "text/html,application/xhtml+xml");
            _client.DefaultRequestHeaders.Add("Accept-Language", "en-US,en;q=0.9,ja;q=0.8");
        }
    }

    public async Task<LearnFetchResult> GetAsync(string url, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return LearnFetchResult.Fail(0, "URL が空です。");
        }

        try
        {
            using var response = await _client.GetAsync(url, cancellationToken).ConfigureAwait(false);
            var status = (int)response.StatusCode;
            if (!response.IsSuccessStatusCode)
            {
                return LearnFetchResult.Fail(status, $"HTTP {status} {response.ReasonPhrase}");
            }

            var html = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            return LearnFetchResult.Ok(status, html);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (TaskCanceledException)
        {
            return LearnFetchResult.Fail(0, "応答がありません（タイムアウト）。");
        }
        catch (HttpRequestException ex)
        {
            return LearnFetchResult.Fail((int?)ex.StatusCode ?? 0, "通信エラー: " + ex.Message);
        }
    }

    public void Dispose()
    {
        if (_ownsClient)
        {
            _client.Dispose();
        }
    }
}
