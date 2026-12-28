using InkCanvas.Core;
using Xunit;

namespace InkCanvas.Tests;

public sealed class EditorControllerTests
{
    [Fact]
    public void TypingAndUndoRedo_WorkEndToEnd()
    {
        var controller = new EditorController("", LanguageMode.CSharp);
        var t0 = DateTimeOffset.UtcNow;

        controller.InsertText("h", t0);
        controller.InsertText("i", t0.AddMilliseconds(40));
        Assert.Equal("hi", controller.Buffer.GetText());
        Assert.True(controller.Metadata.IsDirty);

        Assert.True(controller.Undo());
        Assert.Equal("", controller.Buffer.GetText());

        Assert.True(controller.Redo());
        Assert.Equal("hi", controller.Buffer.GetText());
    }

    [Fact]
    public void EnterAfterOpeningBrace_AutoIndentsNextLine()
    {
        var controller = new EditorController("if (ok) {", LanguageMode.CSharp);
        controller.HandleKey(EditorKey.End);
        controller.HandleKey(EditorKey.Enter);

        Assert.Equal("if (ok) {\n    ", controller.Buffer.GetText());
        Assert.Equal(new LineColumn(1, 4), controller.CaretPosition);
    }

    [Fact]
    public void TabAndShiftTab_IndentAndOutdentSelectedLines()
    {
        var controller = new EditorController("alpha\nbeta\ngamma", LanguageMode.Plain);
        controller.SelectAll();

        controller.HandleKey(EditorKey.Tab);
        Assert.Equal("    alpha\n    beta\n    gamma", controller.Buffer.GetText());

        controller.HandleKey(EditorKey.Tab, shift: true);
        Assert.Equal("alpha\nbeta\ngamma", controller.Buffer.GetText());
    }

    [Fact]
    public void KeyboardShortcuts_SelectAllFindSaveAndUndo()
    {
        var controller = new EditorController("hello world", LanguageMode.Plain);
        var saved = false;
        controller.SaveRequested += () => saved = true;

        controller.HandleKey(EditorKey.A, command: true);
        Assert.Equal("hello world", controller.GetSelectedText());

        controller.HandleKey(EditorKey.F, command: true);
        Assert.True(controller.IsFindVisible);
        Assert.Equal("hello world", controller.FindQuery);

        controller.HandleKey(EditorKey.S, command: true);
        Assert.True(saved);
    }

    [Fact]
    public void PointerHitTest_DoubleClickSelectsWord_AndDragExtendsSelection()
    {
        var controller = new EditorController("alpha beta gamma", LanguageMode.Plain);
        controller.SetFontMetrics(14, charWidth: 10, lineHeight: 20);
        controller.PaddingLeft = 0;
        controller.PaddingTop = 0;
        var baseX = controller.GutterWidth;

        // Single click inside "alpha", drag into "beta"
        controller.HandlePointerPressed(baseX + 10, 5);
        controller.HandlePointerMoved(baseX + 80, 5);
        controller.HandlePointerReleased();
        Assert.Equal("lpha be", controller.GetSelectedText());

        // Double click on "gamma"
        controller.HandlePointerPressed(baseX + 130, 5, clickCount: 2);
        Assert.Equal("gamma", controller.GetSelectedText());
    }

    [Fact]
    public void FindAndReplace_CycleAndReplaceAll()
    {
        var controller = new EditorController("foo bar foo baz foo", LanguageMode.Plain);
        controller.SetFindQuery("foo");

        Assert.Equal(3, controller.FindMatches.Count);
        Assert.Equal(0, controller.ActiveMatchIndex);

        controller.FindNext();
        Assert.Equal(1, controller.ActiveMatchIndex);

        controller.FindPrevious();
        Assert.Equal(0, controller.ActiveMatchIndex);

        controller.ReplaceText = "qux";
        var count = controller.ReplaceAll();
        Assert.Equal(3, count);
        Assert.Equal("qux bar qux baz qux", controller.Buffer.GetText());
    }

    [Fact]
    public void WheelScroll_ClampsToDocumentBounds()
    {
        var controller = new EditorController("line\nline\nline", LanguageMode.Plain);
        controller.SetViewport(400, 300);

        controller.HandlePointerWheel(500, 500);
        Assert.Equal(0, controller.ScrollX);
        Assert.Equal(0, controller.ScrollY);
    }
}
