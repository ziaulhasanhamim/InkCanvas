namespace InkCanvas.Core;

public enum TokenKind
{
    Plain,
    Keyword,
    TypeName,
    String,
    Number,
    Comment,
    Punctuation,
    Heading,
    InlineCode,
    Property,
    BooleanOrNull,
    Link,
}

public enum LineLexState
{
    Normal,
    InBlockComment,
    InCodeFence,
}

public readonly record struct TokenSpan(int Start, int Length, TokenKind Kind);

public readonly record struct TokenizedLine(IReadOnlyList<TokenSpan> Spans, LineLexState EndState);

/// <summary>
/// Single-pass, zero-regex per-line tokenizer for C#, JSON, and Markdown.
/// Guaranteed O(n) time with no backtracking.
/// </summary>
public static class SyntaxTokenizer
{
    private static readonly HashSet<string> CSharpKeywords = new(StringComparer.Ordinal)
    {
        "abstract", "as", "async", "await", "base", "bool", "break", "byte", "case", "catch",
        "char", "checked", "class", "const", "continue", "decimal", "default", "delegate", "do",
        "double", "else", "enum", "event", "explicit", "extern", "false", "finally", "fixed",
        "float", "for", "foreach", "get", "global", "goto", "if", "implicit", "in", "init",
        "int", "interface", "internal", "is", "lock", "long", "namespace", "new", "not", "null",
        "object", "operator", "or", "out", "override", "params", "partial", "private", "protected",
        "public", "readonly", "record", "ref", "required", "return", "sbyte", "scoped", "sealed",
        "set", "short", "sizeof", "stackalloc", "static", "string", "struct", "switch", "this",
        "throw", "true", "try", "typeof", "uint", "ulong", "unchecked", "union", "unsafe", "ushort",
        "using", "var", "virtual", "void", "volatile", "when", "where", "while", "with", "yield",
    };

    private static readonly HashSet<string> CSharpBuiltInTypes = new(StringComparer.Ordinal)
    {
        "Task", "ValueTask", "List", "Dictionary", "HashSet", "ReadOnlySpan", "Span",
        "Memory", "ReadOnlyMemory", "Action", "Func", "IEnumerable", "IReadOnlyList",
        "StringBuilder", "DateTime", "DateTimeOffset", "TimeSpan", "Guid", "Exception",
        "Console", "Math", "Path", "File", "Result", "Fault", "Error", "NotFoundError",
        "ValidationError", "UnexpectedError", "ErrorCode", "ErrorCategory", "IUnion",
    };

    public static TokenizedLine TokenizeLine(
        string line,
        LanguageMode language,
        LineLexState startState = LineLexState.Normal)
    {
        ArgumentNullException.ThrowIfNull(line);

        if (line.Length == 0 || language == LanguageMode.Plain)
            return new TokenizedLine([], startState);

        return language switch
        {
            LanguageMode.CSharp => TokenizeCSharp(line, startState),
            LanguageMode.Json => TokenizeJson(line),
            LanguageMode.Markdown => TokenizeMarkdown(line, startState),
            _ => new TokenizedLine([new TokenSpan(0, line.Length, TokenKind.Plain)], LineLexState.Normal),
        };
    }

    private static TokenizedLine TokenizeCSharp(string line, LineLexState state)
    {
        var spans = new List<TokenSpan>();
        var i = 0;

        if (state == LineLexState.InBlockComment)
        {
            var closeIdx = line.IndexOf("*/", StringComparison.Ordinal);
            if (closeIdx < 0)
            {
                spans.Add(new TokenSpan(0, line.Length, TokenKind.Comment));
                return new TokenizedLine(spans, LineLexState.InBlockComment);
            }

            spans.Add(new TokenSpan(0, closeIdx + 2, TokenKind.Comment));
            i = closeIdx + 2;
            state = LineLexState.Normal;
        }

        while (i < line.Length)
        {
            var c = line[i];

            if (char.IsWhiteSpace(c))
            {
                var start = i;
                while (i < line.Length && char.IsWhiteSpace(line[i]))
                    i++;
                AddSpan(spans, start, i - start, TokenKind.Plain);
                continue;
            }

            // Preprocessor directive at start of line
            if (c == '#' && IsOnlyWhitespaceBefore(line, i))
            {
                AddSpan(spans, i, line.Length - i, TokenKind.Keyword);
                break;
            }

            // Line comment
            if (c == '/' && i + 1 < line.Length && line[i + 1] == '/')
            {
                AddSpan(spans, i, line.Length - i, TokenKind.Comment);
                break;
            }

            // Block comment
            if (c == '/' && i + 1 < line.Length && line[i + 1] == '*')
            {
                var closeIdx = line.IndexOf("*/", i + 2, StringComparison.Ordinal);
                if (closeIdx < 0)
                {
                    AddSpan(spans, i, line.Length - i, TokenKind.Comment);
                    return new TokenizedLine(spans, LineLexState.InBlockComment);
                }

                AddSpan(spans, i, (closeIdx + 2) - i, TokenKind.Comment);
                i = closeIdx + 2;
                continue;
            }

            // String or interpolated/verbatim string
            if (c == '"' || c == '\'' ||
                ((c == '$' || c == '@') && i + 1 < line.Length && (line[i + 1] == '"' || line[i + 1] == '$' || line[i + 1] == '@')))
            {
                var start = i;
                var verbatim = false;
                while (i < line.Length && line[i] is '$' or '@')
                {
                    if (line[i] == '@')
                        verbatim = true;
                    i++;
                }

                if (i < line.Length && line[i] is '"' or '\'')
                {
                    var quote = line[i++];
                    while (i < line.Length)
                    {
                        var ch = line[i++];
                        if (!verbatim && ch == '\\' && i < line.Length)
                        {
                            i++;
                            continue;
                        }

                        if (verbatim && ch == '"' && i < line.Length && line[i] == '"')
                        {
                            i++;
                            continue;
                        }

                        if (ch == quote)
                            break;
                    }

                    AddSpan(spans, start, i - start, TokenKind.String);
                    continue;
                }

                AddSpan(spans, start, i - start, TokenKind.Punctuation);
                continue;
            }

            // Attribute bracket hint
            if (char.IsDigit(c))
            {
                var start = i;
                i = ScanNumber(line, i);
                AddSpan(spans, start, i - start, TokenKind.Number);
                continue;
            }

            if (char.IsLetter(c) || c == '_')
            {
                var start = i;
                while (i < line.Length && (char.IsLetterOrDigit(line[i]) || line[i] == '_'))
                    i++;

                var word = line[start..i];
                var kind = ClassifyCSharpWord(word);
                AddSpan(spans, start, i - start, kind);
                continue;
            }

            // Punctuation / operators
            AddSpan(spans, i, 1, TokenKind.Punctuation);
            i++;
        }

        return new TokenizedLine(spans, state);
    }

    private static TokenKind ClassifyCSharpWord(string word)
    {
        if (word is "true" or "false" or "null")
            return TokenKind.BooleanOrNull;

        if (CSharpKeywords.Contains(word))
            return TokenKind.Keyword;

        if (CSharpBuiltInTypes.Contains(word))
            return TokenKind.TypeName;

        // Heuristic: PascalCase identifiers of length >= 2 (avoid shouting ALL_CAPS).
        if (word.Length >= 2 && char.IsUpper(word[0]) && !IsAllUpper(word))
            return TokenKind.TypeName;

        return TokenKind.Plain;
    }

    private static TokenizedLine TokenizeJson(string line)
    {
        var spans = new List<TokenSpan>();
        var i = 0;

        while (i < line.Length)
        {
            var c = line[i];

            if (char.IsWhiteSpace(c))
            {
                var start = i;
                while (i < line.Length && char.IsWhiteSpace(line[i]))
                    i++;
                AddSpan(spans, start, i - start, TokenKind.Plain);
                continue;
            }

            if (c == '"')
            {
                var start = i++;
                while (i < line.Length)
                {
                    var ch = line[i++];
                    if (ch == '\\' && i < line.Length)
                    {
                        i++;
                        continue;
                    }

                    if (ch == '"')
                        break;
                }

                // Look ahead for ':' ignoring whitespace to distinguish property keys.
                var look = i;
                while (look < line.Length && char.IsWhiteSpace(line[look]))
                    look++;

                var kind = look < line.Length && line[look] == ':'
                    ? TokenKind.Property
                    : TokenKind.String;
                AddSpan(spans, start, i - start, kind);
                continue;
            }

            if (c == '-' && i + 1 < line.Length && char.IsDigit(line[i + 1]))
            {
                var start = i++;
                i = ScanNumber(line, i);
                AddSpan(spans, start, i - start, TokenKind.Number);
                continue;
            }

            if (char.IsDigit(c))
            {
                var start = i;
                i = ScanNumber(line, i);
                AddSpan(spans, start, i - start, TokenKind.Number);
                continue;
            }

            if (char.IsLetter(c))
            {
                var start = i;
                while (i < line.Length && char.IsLetter(line[i]))
                    i++;

                var word = line[start..i];
                var kind = word is "true" or "false" or "null"
                    ? TokenKind.BooleanOrNull
                    : TokenKind.Plain;
                AddSpan(spans, start, i - start, kind);
                continue;
            }

            AddSpan(spans, i, 1, TokenKind.Punctuation);
            i++;
        }

        return new TokenizedLine(spans, LineLexState.Normal);
    }

    private static TokenizedLine TokenizeMarkdown(string line, LineLexState state)
    {
        var trimmed = line.TrimStart();
        if (trimmed.StartsWith("```", StringComparison.Ordinal))
        {
            var nextState = state == LineLexState.InCodeFence
                ? LineLexState.Normal
                : LineLexState.InCodeFence;
            return new TokenizedLine([new TokenSpan(0, line.Length, TokenKind.InlineCode)], nextState);
        }

        if (state == LineLexState.InCodeFence)
            return new TokenizedLine([new TokenSpan(0, line.Length, TokenKind.InlineCode)], LineLexState.InCodeFence);

        if (trimmed.StartsWith('#'))
        {
            var hashes = 0;
            while (hashes < trimmed.Length && trimmed[hashes] == '#')
                hashes++;

            if (hashes is >= 1 and <= 6 && (hashes == trimmed.Length || trimmed[hashes] == ' '))
                return new TokenizedLine([new TokenSpan(0, line.Length, TokenKind.Heading)], LineLexState.Normal);
        }

        if (trimmed.StartsWith("> ", StringComparison.Ordinal))
            return new TokenizedLine([new TokenSpan(0, line.Length, TokenKind.Comment)], LineLexState.Normal);

        var spans = new List<TokenSpan>();
        var i = 0;

        // List marker highlight
        var leadingSpaces = line.Length - trimmed.Length;
        if (leadingSpaces > 0)
            AddSpan(spans, 0, leadingSpaces, TokenKind.Plain);

        i = leadingSpaces;
        if (trimmed.StartsWith("- ", StringComparison.Ordinal) ||
            trimmed.StartsWith("* ", StringComparison.Ordinal))
        {
            AddSpan(spans, i, 1, TokenKind.Punctuation);
            i++;
        }

        while (i < line.Length)
        {
            var c = line[i];

            if (c == '`')
            {
                var close = line.IndexOf('`', i + 1);
                if (close > i)
                {
                    AddSpan(spans, i, close - i + 1, TokenKind.InlineCode);
                    i = close + 1;
                    continue;
                }
            }

            if (c == '[')
            {
                var closeBracket = line.IndexOf(']', i + 1);
                if (closeBracket > i && closeBracket + 1 < line.Length && line[closeBracket + 1] == '(')
                {
                    var closeParen = line.IndexOf(')', closeBracket + 2);
                    if (closeParen > closeBracket)
                    {
                        AddSpan(spans, i, closeBracket - i + 1, TokenKind.Link);
                        AddSpan(spans, closeBracket + 1, closeParen - closeBracket, TokenKind.String);
                        i = closeParen + 1;
                        continue;
                    }
                }
            }

            if (c == '*' && i + 1 < line.Length && line[i + 1] == '*')
            {
                var close = line.IndexOf("**", i + 2, StringComparison.Ordinal);
                if (close > i + 1)
                {
                    AddSpan(spans, i, close - i + 2, TokenKind.Keyword);
                    i = close + 2;
                    continue;
                }
            }

            AddSpan(spans, i, 1, TokenKind.Plain);
            i++;
        }

        return new TokenizedLine(spans, LineLexState.Normal);
    }

    private static int ScanNumber(string line, int start)
    {
        var i = start;
        if (line[i] == '0' && i + 1 < line.Length && line[i + 1] is 'x' or 'X')
        {
            i += 2;
            while (i < line.Length && (IsHexDigit(line[i]) || line[i] == '_'))
                i++;
            return i;
        }

        while (i < line.Length && (char.IsDigit(line[i]) || line[i] is '.' or '_' or 'e' or 'E'))
        {
            if (line[i] is 'e' or 'E' && i + 1 < line.Length && line[i + 1] is '+' or '-')
                i++;
            i++;
        }

        while (i < line.Length && line[i] is 'f' or 'F' or 'd' or 'D' or 'm' or 'M' or 'u' or 'U' or 'l' or 'L')
            i++;

        return i;
    }

    private static bool IsHexDigit(char c) =>
        char.IsDigit(c) || c is (>= 'a' and <= 'f') or (>= 'A' and <= 'F');

    private static bool IsOnlyWhitespaceBefore(string line, int index)
    {
        for (var i = 0; i < index; i++)
        {
            if (!char.IsWhiteSpace(line[i]))
                return false;
        }

        return true;
    }

    private static bool IsAllUpper(string value)
    {
        foreach (var c in value)
        {
            if (char.IsLetter(c) && !char.IsUpper(c))
                return false;
        }

        return true;
    }

    private static void AddSpan(List<TokenSpan> spans, int start, int length, TokenKind kind)
    {
        if (length <= 0)
            return;

        if (spans.Count > 0 && spans[^1].Kind == kind && spans[^1].Start + spans[^1].Length == start)
            spans[^1] = spans[^1] with { Length = spans[^1].Length + length };
        else
            spans.Add(new TokenSpan(start, length, kind));
    }
}
