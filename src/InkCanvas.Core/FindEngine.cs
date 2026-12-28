namespace InkCanvas.Core;

public readonly record struct TextMatch(int Offset, int Length);

public static class FindEngine
{
    public static IReadOnlyList<TextMatch> FindAll(
        TextBuffer buffer,
        string query,
        bool matchCase = false,
        bool wholeWord = false)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        if (string.IsNullOrEmpty(query))
            return [];

        var text = buffer.GetText();
        var comparison = matchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        var matches = new List<TextMatch>();

        var searchIndex = 0;
        while (searchIndex <= text.Length - query.Length)
        {
            var found = text.IndexOf(query, searchIndex, comparison);
            if (found < 0)
                break;

            if (!wholeWord || IsWholeWord(text, found, query.Length))
                matches.Add(new TextMatch(found, query.Length));

            searchIndex = found + Math.Max(1, query.Length);
        }

        return matches;
    }

    public static (int ReplacedCount, string NewText) ReplaceAll(
        TextBuffer buffer,
        string query,
        string replacement,
        bool matchCase = false,
        bool wholeWord = false)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        ArgumentNullException.ThrowIfNull(replacement);

        var matches = FindAll(buffer, query, matchCase, wholeWord);
        if (matches.Count == 0)
            return (0, buffer.GetText());

        var text = buffer.GetText();
        var sb = new System.Text.StringBuilder(text.Length);
        var cursor = 0;

        foreach (var match in matches)
        {
            sb.Append(text, cursor, match.Offset - cursor);
            sb.Append(replacement);
            cursor = match.Offset + match.Length;
        }

        sb.Append(text, cursor, text.Length - cursor);
        return (matches.Count, sb.ToString());
    }

    private static bool IsWholeWord(string text, int start, int length)
    {
        var leftOk = start == 0 || !IsWordChar(text[start - 1]);
        var end = start + length;
        var rightOk = end >= text.Length || !IsWordChar(text[end]);
        return leftOk && rightOk;
    }

    private static bool IsWordChar(char c) => char.IsLetterOrDigit(c) || c == '_';
}
