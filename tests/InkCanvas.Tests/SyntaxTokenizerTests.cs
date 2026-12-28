using InkCanvas.Core;
using Xunit;

namespace InkCanvas.Tests;

public sealed class SyntaxTokenizerTests
{
    [Fact]
    public void CSharpLine_ClassifiesKeywordsTypesStringsNumbersAndComments()
    {
        var line = "public Result<int> Count = 42; // \"note\"";
        var result = SyntaxTokenizer.TokenizeLine(line, LanguageMode.CSharp);

        Assert.Contains(result.Spans, s => s.Kind == TokenKind.Keyword && Slice(line, s) == "public");
        Assert.Contains(result.Spans, s => s.Kind == TokenKind.TypeName && Slice(line, s) == "Result");
        Assert.Contains(result.Spans, s => s.Kind == TokenKind.Keyword && Slice(line, s) == "int");
        Assert.Contains(result.Spans, s => s.Kind == TokenKind.Number && Slice(line, s) == "42");
        Assert.Contains(result.Spans, s => s.Kind == TokenKind.Comment && Slice(line, s).StartsWith("//", StringComparison.Ordinal));
    }

    [Fact]
    public void CSharpBlockComment_PropagatesStateAcrossLines()
    {
        var first = SyntaxTokenizer.TokenizeLine("/* start", LanguageMode.CSharp, LineLexState.Normal);
        Assert.Equal(LineLexState.InBlockComment, first.EndState);
        Assert.Single(first.Spans);
        Assert.Equal(TokenKind.Comment, first.Spans[0].Kind);

        var second = SyntaxTokenizer.TokenizeLine("still comment */ var x = 1;", LanguageMode.CSharp, first.EndState);
        Assert.Equal(LineLexState.Normal, second.EndState);
        Assert.Equal(TokenKind.Comment, second.Spans[0].Kind);
        Assert.Contains(second.Spans, s => s.Kind == TokenKind.Keyword && Slice("still comment */ var x = 1;", s) == "var");
    }

    [Fact]
    public void JsonLine_DistinguishesPropertyKeysFromStringValues()
    {
        var line = "  \"theme\": \"slate\", \"enabled\": true, \"count\": -3.5";
        var result = SyntaxTokenizer.TokenizeLine(line, LanguageMode.Json);

        Assert.Contains(result.Spans, s => s.Kind == TokenKind.Property && Slice(line, s) == "\"theme\"");
        Assert.Contains(result.Spans, s => s.Kind == TokenKind.String && Slice(line, s) == "\"slate\"");
        Assert.Contains(result.Spans, s => s.Kind == TokenKind.BooleanOrNull && Slice(line, s) == "true");
        Assert.Contains(result.Spans, s => s.Kind == TokenKind.Number && Slice(line, s) == "-3.5");
    }

    [Fact]
    public void Markdown_HandlesHeadingsInlineCodeLinksAndFences()
    {
        var heading = SyntaxTokenizer.TokenizeLine("## Overview", LanguageMode.Markdown);
        Assert.Equal(TokenKind.Heading, heading.Spans[0].Kind);

        var inline = "Use `TextBuffer` with [docs](https://example.com)";
        var inlineRes = SyntaxTokenizer.TokenizeLine(inline, LanguageMode.Markdown);
        Assert.Contains(inlineRes.Spans, s => s.Kind == TokenKind.InlineCode && Slice(inline, s) == "`TextBuffer`");
        Assert.Contains(inlineRes.Spans, s => s.Kind == TokenKind.Link && Slice(inline, s) == "[docs]");

        var fenceOpen = SyntaxTokenizer.TokenizeLine("```csharp", LanguageMode.Markdown, LineLexState.Normal);
        Assert.Equal(LineLexState.InCodeFence, fenceOpen.EndState);

        var fenceBody = SyntaxTokenizer.TokenizeLine("var a = 1;", LanguageMode.Markdown, fenceOpen.EndState);
        Assert.Equal(TokenKind.InlineCode, fenceBody.Spans[0].Kind);
        Assert.Equal(LineLexState.InCodeFence, fenceBody.EndState);

        var fenceClose = SyntaxTokenizer.TokenizeLine("```", LanguageMode.Markdown, fenceBody.EndState);
        Assert.Equal(LineLexState.Normal, fenceClose.EndState);
    }

    private static string Slice(string line, TokenSpan span) => line.Substring(span.Start, span.Length);
}
