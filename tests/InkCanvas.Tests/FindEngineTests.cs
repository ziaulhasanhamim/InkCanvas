using InkCanvas.Core;
using Xunit;

namespace InkCanvas.Tests;

public sealed class FindEngineTests
{
    [Fact]
    public void FindAll_RespectsMatchCaseAndWholeWord()
    {
        var buffer = new TextBuffer("cat Cat scatter catalog CAT");

        Assert.Equal(5, FindEngine.FindAll(buffer, "cat", matchCase: false, wholeWord: false).Count);
        Assert.Equal(3, FindEngine.FindAll(buffer, "cat", matchCase: true, wholeWord: false).Count);
        Assert.Equal(3, FindEngine.FindAll(buffer, "cat", matchCase: false, wholeWord: true).Count);
        Assert.Single(FindEngine.FindAll(buffer, "cat", matchCase: true, wholeWord: true));
    }

    [Fact]
    public void ReplaceAll_ReplacesOnlyMatchingTokens()
    {
        var buffer = new TextBuffer("var count = count + account;");
        var (replaced, updated) = FindEngine.ReplaceAll(buffer, "count", "total", matchCase: true, wholeWord: true);

        Assert.Equal(2, replaced);
        Assert.Equal("var total = total + account;", updated);
    }
}
