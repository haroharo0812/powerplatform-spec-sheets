using System.Text.RegularExpressions;

namespace PpSpecViewer.Core.Learn;

/// <summary>
/// パラメータに記録した数値が、取得した最新本文にまだ書かれているかを照合する。
/// 新しい値を推測して書き換えることはしない（値の確定は人が行う前提）。
/// </summary>
public static partial class ValueVerifier
{
    [GeneratedRegex(@"\d[\d,\.]*")]
    private static partial Regex Numbers { get; }

    /// <summary>照合対象にする数値を取り出す（桁が小さすぎるものは誤検出が多いので除く）。</summary>
    public static IReadOnlyList<string> ExtractValues(SpecParameter parameter)
    {
        ArgumentNullException.ThrowIfNull(parameter);

        var found = new List<string>();
        foreach (var text in new[] { parameter.Default, parameter.Range })
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                continue;
            }

            foreach (Match m in Numbers.Matches(text))
            {
                var token = m.Value.Trim('.', ',');
                if (!IsSignificant(token))
                {
                    continue;
                }

                if (!found.Contains(token, StringComparer.Ordinal))
                {
                    found.Add(token);
                }
            }
        }

        return found;
    }

    /// <summary>
    /// 3 桁以上、または区切り記号を含む数値だけを対象にする。
    /// 「1」「7」のような小さい数は本文のどこにでも出るため照合の役に立たない。
    /// </summary>
    public static bool IsSignificant(string token)
    {
        if (string.IsNullOrEmpty(token))
        {
            return false;
        }

        if (token.Contains(',', StringComparison.Ordinal))
        {
            return true;
        }

        var digits = token.Count(char.IsDigit);
        return digits >= 3;
    }

    /// <summary>最新本文に記録値が含まれるかを調べる。</summary>
    public static ParameterValueCheck Check(SpecParameter parameter, string articleText)
    {
        ArgumentNullException.ThrowIfNull(parameter);

        var values = ExtractValues(parameter);
        var result = new ParameterValueCheck
        {
            ParameterId = parameter.Id,
            ParameterName = parameter.Name,
            CheckedValues = [.. values],
        };

        if (values.Count == 0 || string.IsNullOrEmpty(articleText))
        {
            return result;
        }

        // 本文側は「6,000」「6000」のどちらでも一致するように、区切りを除いた形でも探す。
        var plain = articleText.Replace(",", "", StringComparison.Ordinal);
        foreach (var value in values)
        {
            var bare = value.Replace(",", "", StringComparison.Ordinal);
            var hit = articleText.Contains(value, StringComparison.OrdinalIgnoreCase)
                      || plain.Contains(bare, StringComparison.OrdinalIgnoreCase);
            if (!hit)
            {
                result.MissingValues.Add(value);
            }
        }

        return result;
    }
}
