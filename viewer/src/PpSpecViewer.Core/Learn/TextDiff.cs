namespace PpSpecViewer.Core.Learn;

/// <summary>前回取得分と最新分の行差分。どこが変わったかを目視できる程度の粒度で出す。</summary>
public static class TextDiff
{
    public sealed record DiffLine(char Mark, string Text);

    public sealed record DiffResult(int Added, int Removed, IReadOnlyList<DiffLine> Samples)
    {
        public int Changed => Added + Removed;
    }

    /// <summary>行単位で比較する。大きすぎる場合は件数だけを数える。</summary>
    public static DiffResult Compare(string? oldText, string? newText, int sampleLimit = 40)
    {
        var oldLines = Split(oldText);
        var newLines = Split(newText);

        if (oldLines.Length == 0 && newLines.Length == 0)
        {
            return new DiffResult(0, 0, []);
        }

        // 行数が多いときは集合比較で件数のみ求める（LCS は計算量が大きいため）。
        if ((long)oldLines.Length * newLines.Length > 4_000_000L)
        {
            return CompareBySet(oldLines, newLines, sampleLimit);
        }

        var lcs = LongestCommonSubsequence(oldLines, newLines);
        var samples = new List<DiffLine>();
        int added = 0, removed = 0;
        int i = 0, j = 0;
        foreach (var (oi, nj) in lcs)
        {
            while (i < oi)
            {
                removed++;
                Add(samples, '-', oldLines[i], sampleLimit);
                i++;
            }

            while (j < nj)
            {
                added++;
                Add(samples, '+', newLines[j], sampleLimit);
                j++;
            }

            i++;
            j++;
        }

        while (i < oldLines.Length)
        {
            removed++;
            Add(samples, '-', oldLines[i], sampleLimit);
            i++;
        }

        while (j < newLines.Length)
        {
            added++;
            Add(samples, '+', newLines[j], sampleLimit);
            j++;
        }

        return new DiffResult(added, removed, samples);
    }

    private static DiffResult CompareBySet(string[] oldLines, string[] newLines, int sampleLimit)
    {
        var oldSet = new HashSet<string>(oldLines, StringComparer.Ordinal);
        var newSet = new HashSet<string>(newLines, StringComparer.Ordinal);
        var samples = new List<DiffLine>();
        var removed = 0;
        var added = 0;

        foreach (var line in oldLines)
        {
            if (!newSet.Contains(line))
            {
                removed++;
                Add(samples, '-', line, sampleLimit);
            }
        }

        foreach (var line in newLines)
        {
            if (!oldSet.Contains(line))
            {
                added++;
                Add(samples, '+', line, sampleLimit);
            }
        }

        return new DiffResult(added, removed, samples);
    }

    private static void Add(List<DiffLine> samples, char mark, string text, int limit)
    {
        if (samples.Count >= limit || string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        samples.Add(new DiffLine(mark, text.Length > 200 ? text[..200] + "…" : text));
    }

    private static string[] Split(string? text) =>
        string.IsNullOrEmpty(text)
            ? []
            : text.Replace("\r\n", "\n", StringComparison.Ordinal)
                  .Split('\n', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>共通部分（行の対応）を返す。</summary>
    private static List<(int OldIndex, int NewIndex)> LongestCommonSubsequence(string[] a, string[] b)
    {
        var table = new int[a.Length + 1, b.Length + 1];
        for (var i = a.Length - 1; i >= 0; i--)
        {
            for (var j = b.Length - 1; j >= 0; j--)
            {
                table[i, j] = string.Equals(a[i], b[j], StringComparison.Ordinal)
                    ? table[i + 1, j + 1] + 1
                    : Math.Max(table[i + 1, j], table[i, j + 1]);
            }
        }

        var result = new List<(int, int)>();
        int x = 0, y = 0;
        while (x < a.Length && y < b.Length)
        {
            if (string.Equals(a[x], b[y], StringComparison.Ordinal))
            {
                result.Add((x, y));
                x++;
                y++;
            }
            else if (table[x + 1, y] >= table[x, y + 1])
            {
                x++;
            }
            else
            {
                y++;
            }
        }

        return result;
    }
}
