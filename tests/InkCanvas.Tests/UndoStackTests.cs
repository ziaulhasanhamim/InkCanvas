using InkCanvas.Core;
using Xunit;

namespace InkCanvas.Tests;

public sealed class UndoStackTests
{
    [Fact]
    public void ConsecutiveTyping_CoalescesIntoSingleUndoEntry()
    {
        var buffer = new TextBuffer("");
        var undo = new UndoStack();
        var t0 = DateTimeOffset.UtcNow;

        for (var i = 0; i < 5; i++)
        {
            var ch = "hello"[i].ToString();
            buffer.Insert(i, ch);
            undo.Record(new EditOperation(
                i,
                "",
                ch,
                SelectionRange.Empty(i),
                SelectionRange.Empty(i + 1),
                EditKind.Typing,
                t0.AddMilliseconds(i * 80)));
        }

        Assert.Equal(1, undo.UndoCount);
        var sel = undo.Undo(buffer);
        Assert.Equal("", buffer.GetText());
        Assert.Equal(SelectionRange.Empty(0), sel);

        var redoSel = undo.Redo(buffer);
        Assert.Equal("hello", buffer.GetText());
        Assert.Equal(SelectionRange.Empty(5), redoSel);
    }

    [Fact]
    public void NewlineAndDelete_ForceHardUndoBreaks()
    {
        var buffer = new TextBuffer("");
        var undo = new UndoStack();
        var t0 = DateTimeOffset.UtcNow;

        buffer.Insert(0, "a");
        undo.Record(new EditOperation(0, "", "a", SelectionRange.Empty(0), SelectionRange.Empty(1), EditKind.Typing, t0));

        buffer.Insert(1, "\n");
        undo.Record(new EditOperation(1, "", "\n", SelectionRange.Empty(1), SelectionRange.Empty(2), EditKind.Newline, t0.AddMilliseconds(50)));

        buffer.Insert(2, "b");
        undo.Record(new EditOperation(2, "", "b", SelectionRange.Empty(2), SelectionRange.Empty(3), EditKind.Typing, t0.AddMilliseconds(100)));

        Assert.Equal(3, undo.UndoCount);

        undo.Undo(buffer);
        Assert.Equal("a\n", buffer.GetText());

        undo.Undo(buffer);
        Assert.Equal("a", buffer.GetText());

        undo.Undo(buffer);
        Assert.Equal("", buffer.GetText());
    }

    [Fact]
    public void TypingPause_BreaksCoalescingWindow()
    {
        var buffer = new TextBuffer("");
        var undo = new UndoStack();
        var t0 = DateTimeOffset.UtcNow;

        buffer.Insert(0, "a");
        undo.Record(new EditOperation(0, "", "a", SelectionRange.Empty(0), SelectionRange.Empty(1), EditKind.Typing, t0));

        buffer.Insert(1, "b");
        undo.Record(new EditOperation(1, "", "b", SelectionRange.Empty(1), SelectionRange.Empty(2), EditKind.Typing, t0.AddSeconds(3)));

        Assert.Equal(2, undo.UndoCount);
    }

    [Fact]
    public void NewEdit_ClearsRedoStack()
    {
        var buffer = new TextBuffer("x");
        var undo = new UndoStack();
        var t0 = DateTimeOffset.UtcNow;

        buffer.Insert(1, "y");
        undo.Record(new EditOperation(1, "", "y", SelectionRange.Empty(1), SelectionRange.Empty(2), EditKind.Typing, t0));
        undo.Undo(buffer);
        Assert.True(undo.CanRedo);

        buffer.Insert(1, "z");
        undo.Record(new EditOperation(1, "", "z", SelectionRange.Empty(1), SelectionRange.Empty(2), EditKind.Typing, t0.AddSeconds(1)));
        Assert.False(undo.CanRedo);
    }
}
