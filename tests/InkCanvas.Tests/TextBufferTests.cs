using InkCanvas.Core;
using Xunit;

namespace InkCanvas.Tests;

public sealed class TextBufferTests
{
    [Fact]
    public void InsertAndDelete_MaintainsConsistentContentAndPieceTable()
    {
        var buffer = new TextBuffer("hello world");
        buffer.Insert(5, ", drawn");
        Assert.Equal("hello, drawn world", buffer.GetText());
        Assert.True(buffer.PieceCount >= 2);

        var removed = buffer.Delete(5, 7);
        Assert.Equal(", drawn", removed);
        Assert.Equal("hello world", buffer.GetText());
    }

    [Fact]
    public void SequentialAppend_CoalescesAdjacentAddPieces()
    {
        var buffer = new TextBuffer("");
        buffer.Insert(0, "a");
        buffer.Insert(1, "b");
        buffer.Insert(2, "c");

        Assert.Equal("abc", buffer.GetText());
        Assert.Equal(1, buffer.PieceCount);
    }

    [Fact]
    public void LineIndexAndOffsetConversions_RoundTripCorrectly()
    {
        var buffer = new TextBuffer("first\nsecond line\n\nfourth");
        Assert.Equal(4, buffer.LineCount);
        Assert.Equal("first", buffer.GetLine(0));
        Assert.Equal("second line", buffer.GetLine(1));
        Assert.Equal("", buffer.GetLine(2));
        Assert.Equal("fourth", buffer.GetLine(3));

        var lc = buffer.OffsetToLineColumn(9); // 'o' in "second"
        Assert.Equal(new LineColumn(1, 3), lc);
        Assert.Equal(9, buffer.LineColumnToOffset(1, 3));

        // Clamping beyond end of line
        Assert.Equal(buffer.GetLineEndOffset(0), buffer.LineColumnToOffset(0, 99));
    }

    [Fact]
    public void DetectsAndExportsCrLfNewlines()
    {
        var buffer = new TextBuffer("alpha\r\nbeta\r\ngamma");
        Assert.Equal(EolMode.CrLf, buffer.DetectedEol);
        Assert.Equal("alpha\nbeta\ngamma", buffer.GetText());
        Assert.Equal("alpha\r\nbeta\r\ngamma", buffer.GetText(EolMode.CrLf));
    }

    [Fact]
    public void WordNavigation_AndWordRange_HandlePunctuationAndWhitespace()
    {
        var buffer = new TextBuffer("var count = items.Length;");
        Assert.Equal(0, buffer.MoveWordLeft(3));
        Assert.Equal(4, buffer.MoveWordRight(0));
        Assert.Equal(12, buffer.MoveWordRight(10)); // past "= "

        var range = buffer.GetWordRangeAt(14); // inside "items"
        Assert.Equal("items", buffer.GetRange(range.Start, range.Length));
    }

    [Fact]
    public void Replace_AcrossMultiplePieces_PreservesSurroundingText()
    {
        var buffer = new TextBuffer("one two three four");
        buffer.Insert(4, "big ");
        var replaced = buffer.Replace(4, 7, "small");
        Assert.Equal("big two", replaced);
        Assert.Equal("one small three four", buffer.GetText());
    }
}
