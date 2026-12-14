using System.Text.RegularExpressions;

namespace Maroon1.Persistence;

public static class SqlScriptBatchSplitter
{
    private static readonly Regex GoBatchSeparator = new(
        @"^\s*GO\s*(?:--.*)?$",
        RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.CultureInvariant);

    public static IReadOnlyList<string> Split(string script)
    {
        ArgumentNullException.ThrowIfNull(script);

        var batches = new List<string>();
        var lastIndex = 0;

        foreach (Match match in GoBatchSeparator.Matches(script))
        {
            var batch = script[lastIndex..match.Index].Trim();
            if (batch.Length > 0)
            {
                batches.Add(batch);
            }

            lastIndex = match.Index + match.Length;
        }

        var tail = script[lastIndex..].Trim();
        if (tail.Length > 0)
        {
            batches.Add(tail);
        }

        return batches;
    }
}
