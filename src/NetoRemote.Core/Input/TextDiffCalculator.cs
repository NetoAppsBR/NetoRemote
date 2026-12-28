using System.Globalization;

namespace NetoRemote.Core.Input;

public sealed record TextDiffResult(int Backspaces, string InsertText);

/// <summary>
/// Calcula a diferença mínima entre o texto anterior e o atual (para digitação ao vivo no iOS),
/// respeitando clusters de grafemas (acentos combinados e emojis como 👍).
/// </summary>
public static class TextDiffCalculator
{
    public static TextDiffResult Compute(string previous, string current)
    {
        previous ??= string.Empty;
        current ??= string.Empty;

        var prevElements = ToTextElements(previous);
        var currElements = ToTextElements(current);

        var prefix = 0;
        var minLen = Math.Min(prevElements.Count, currElements.Count);
        while (prefix < minLen && string.Equals(prevElements[prefix], currElements[prefix], StringComparison.Ordinal))
        {
            prefix++;
        }

        var backspaces = prevElements.Count - prefix;
        var insert = prefix < currElements.Count
            ? string.Concat(currElements.Skip(prefix))
            : string.Empty;

        return new TextDiffResult(backspaces, insert);
    }

    private static List<string> ToTextElements(string value)
    {
        var list = new List<string>();
        var enumerator = StringInfo.GetTextElementEnumerator(value);
        while (enumerator.MoveNext())
        {
            list.Add(enumerator.GetTextElement());
        }
        return list;
    }
}
