using InkCanvas.Core;
using Microsoft.Maui.Graphics;
using Microsoft.Maui.Platform.Drawn;
using MauiFont = Microsoft.Maui.Graphics.Font;

namespace InkCanvas.App;

/// <summary>
/// Hardware/canvas-drawn code editor surface built on Shiny Platform.Maui.Drawn.
/// Renders background, gutter, active line, find matches, selection, syntax-highlighted
/// token runs, blinking caret, and minimal scrollbars.
/// </summary>
public sealed class EditorDrawnView : DrawnView
{
    private static readonly MauiFont MonoFont = new("Menlo", 400);
    private static readonly TimeSpan CaretBlinkInterval = TimeSpan.FromMilliseconds(530);

    private EditorController? _controller;
    private Action? _onStateChanged;
    private bool _caretVisible = true;
    private bool _blinkLoopRunning;
    private TimeSpan _lastBlinkToggle;
    private double _measuredFontSize = -1;

    public EditorDrawnView()
    {
        HandlesInput = true;
        IsFocusable = true;
        Cursor = DrawnCursor.IBeam;
        SemanticRole = DrawnSemanticRole.TextField;
    }

    protected override bool AcceptsTextInput => true;

    protected override string? SemanticValue => _controller?.Metadata.DisplayName;

    public void Bind(EditorController controller, Action? onStateChanged)
    {
        if (!ReferenceEquals(_controller, controller))
        {
            if (_controller is not null)
                _controller.Changed -= HandleControllerChanged;

            _controller = controller;
            _controller.Changed += HandleControllerChanged;
        }

        _onStateChanged = onStateChanged;
        Invalidate();
    }

    protected override void OnHostAttached()
    {
        base.OnHostAttached();
        StartBlinkLoopIfNeeded();
    }

    protected override void OnHostDetached()
    {
        base.OnHostDetached();
        _blinkLoopRunning = false;
    }

    protected override Size GetNaturalSize(double widthConstraint, double heightConstraint)
    {
        var w = double.IsFinite(widthConstraint) ? widthConstraint : 800;
        var h = double.IsFinite(heightConstraint) ? heightConstraint : 520;
        return new Size(w, h);
    }

    protected override void OnFocusChanged(bool focused)
    {
        base.OnFocusChanged(focused);
        if (_controller is null)
            return;

        _controller.IsFocused = focused;
        _caretVisible = focused;
        if (focused)
            StartBlinkLoopIfNeeded();

        Invalidate();
        _onStateChanged?.Invoke();
    }

    protected override void OnPointerPressed(DrawnPointerEventArgs e)
    {
        base.OnPointerPressed(e);
        if (_controller is null)
            return;

        var shift = (e.Modifiers & DrawnKeyModifiers.Shift) != 0;
        _controller.HandlePointerPressed(e.Position.X, e.Position.Y, shift, e.ClickCount);
        _caretVisible = true;
        _lastBlinkToggle = TimeSpan.Zero;
        StartBlinkLoopIfNeeded();
        e.Handled = true;
        Invalidate();
    }

    protected override void OnPointerMoved(DrawnPointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_controller is null)
            return;

        _controller.HandlePointerMoved(e.Position.X, e.Position.Y);
        e.Handled = true;
    }

    protected override void OnPointerReleased(DrawnPointerEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_controller is null)
            return;

        _controller.HandlePointerReleased();
        e.Handled = true;
    }

    protected override void OnPointerWheel(DrawnPointerEventArgs e)
    {
        base.OnPointerWheel(e);
        if (_controller is null)
            return;

        var scale = e.WheelPrecise ? 1.0 : 28.0;
        _controller.HandlePointerWheel(e.WheelDelta.X * scale, e.WheelDelta.Y * scale);
        e.Handled = true;
    }

    protected override void OnKeyDown(DrawnKeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (_controller is null)
            return;

        var mapped = MapKey(e.Key);
        if (mapped == EditorKey.Unknown)
            return;

        var handled = _controller.HandleKey(
            mapped,
            shift: e.Shift,
            command: e.Command,
            alt: (e.Modifiers & DrawnKeyModifiers.Alt) != 0);

        if (handled)
        {
            _caretVisible = true;
            _lastBlinkToggle = TimeSpan.Zero;
            e.Handled = true;
            Invalidate();
        }
    }

    protected override void OnTextInput(string text)
    {
        base.OnTextInput(text);
        if (_controller is null || string.IsNullOrEmpty(text))
            return;

        _controller.InsertText(text);
        _caretVisible = true;
        _lastBlinkToggle = TimeSpan.Zero;
        Invalidate();
    }

    protected override void OnDraw(ICanvas canvas, RectF bounds)
    {
        var controller = _controller;
        if (controller is null || bounds.Width <= 0 || bounds.Height <= 0)
            return;

        var theme = controller.Theme;
        var fontSize = (float)controller.FontSize;

        canvas.Font = MonoFont;
        canvas.FontSize = fontSize;

        if (Math.Abs(_measuredFontSize - controller.FontSize) > 0.01)
        {
            _measuredFontSize = controller.FontSize;
            var sample = canvas.GetStringSize("MMMMMMMMMM", MonoFont, fontSize);
            var charW = sample.Width > 0 ? sample.Width / 10.0 : controller.FontSize * 0.60;
            controller.SetMeasuredFontMetrics(controller.FontSize, charW, Math.Round(controller.FontSize * 1.58, 1));
        }

        controller.SetViewport(bounds.Width, bounds.Height);

        var gutterW = (float)controller.GutterWidth;
        var lineH = (float)controller.LineHeight;
        var charWFloat = (float)controller.CharWidth;
        var padLeft = (float)controller.PaddingLeft;
        var padTop = (float)controller.PaddingTop;
        var scrollX = (float)controller.ScrollX;
        var scrollY = (float)controller.ScrollY;

        // 1. Background + gutter
        canvas.FillColor = theme.Background.ToMauiColor();
        canvas.FillRectangle(bounds);

        canvas.FillColor = theme.GutterBackground.ToMauiColor();
        canvas.FillRectangle(bounds.X, bounds.Y, gutterW, bounds.Height);

        canvas.StrokeColor = theme.GutterDivider.ToMauiColor();
        canvas.StrokeSize = 1f;
        canvas.DrawLine(bounds.X + gutterW, bounds.Y, bounds.X + gutterW, bounds.Y + bounds.Height);

        var (firstLine, lastLine) = controller.GetVisibleLineRange();
        var caretPos = controller.CaretPosition;
        var selection = controller.Selection;
        var buffer = controller.Buffer;

        // 2. Active line band
        var activeLineY = bounds.Y + padTop + (caretPos.Line * lineH) - scrollY;
        if (activeLineY + lineH >= bounds.Y && activeLineY <= bounds.Y + bounds.Height)
        {
            canvas.FillColor = theme.ActiveLine.ToMauiColor();
            canvas.FillRectangle(bounds.X + gutterW + 1, activeLineY, bounds.Width - gutterW - 1, lineH);
        }

        // Clip text area for horizontally scrolled content
        canvas.SaveState();
        canvas.ClipRectangle(bounds.X + gutterW + 1, bounds.Y, Math.Max(0, bounds.Width - gutterW - 1), bounds.Height);

        // 3. Find matches
        if (controller.FindMatches.Count > 0)
        {
            for (var m = 0; m < controller.FindMatches.Count; m++)
            {
                var match = controller.FindMatches[m];
                var isActive = m == controller.ActiveMatchIndex;
                var startLc = buffer.OffsetToLineColumn(match.Offset);
                var endLc = buffer.OffsetToLineColumn(match.Offset + match.Length);
                if (endLc.Line < firstLine || startLc.Line > lastLine)
                    continue;

                canvas.FillColor = (isActive ? theme.FindMatchActive : theme.FindMatch).ToMauiColor();
                DrawRangeBands(canvas, bounds, buffer, startLc, endLc, gutterW, padLeft, padTop, scrollX, scrollY, lineH, charWFloat, cornerRadius: 3f);
            }
        }

        // 4. Selection highlight
        if (selection.HasSelection)
        {
            var selStart = buffer.OffsetToLineColumn(selection.Start);
            var selEnd = buffer.OffsetToLineColumn(selection.End);
            canvas.FillColor = theme.Selection.ToMauiColor();
            DrawRangeBands(canvas, bounds, buffer, selStart, selEnd, gutterW, padLeft, padTop, scrollX, scrollY, lineH, charWFloat, cornerRadius: 2f);
        }

        // 5. Syntax-highlighted text runs
        canvas.Font = MonoFont;
        canvas.FontSize = fontSize;
        for (var lineIdx = firstLine; lineIdx <= lastLine; lineIdx++)
        {
            var y = bounds.Y + padTop + (lineIdx * lineH) - scrollY;
            if (y + lineH < bounds.Y || y > bounds.Y + bounds.Height)
                continue;

            var lineText = buffer.GetLine(lineIdx);
            if (lineText.Length == 0)
                continue;

            var spans = controller.GetLineTokens(lineIdx);
            if (spans.Count == 0)
            {
                canvas.FontColor = theme.Foreground.ToMauiColor();
                canvas.DrawString(
                    lineText,
                    bounds.X + gutterW + padLeft - scrollX,
                    y,
                    Math.Max(200f, lineText.Length * charWFloat + 40f),
                    lineH,
                    HorizontalAlignment.Left,
                    VerticalAlignment.Center,
                    TextFlow.OverflowBounds);
                continue;
            }

            foreach (var span in spans)
            {
                if (span.Start >= lineText.Length || span.Length <= 0)
                    continue;

                var len = Math.Min(span.Length, lineText.Length - span.Start);
                var tokenText = lineText.Substring(span.Start, len);
                var tokenX = bounds.X + gutterW + padLeft + (span.Start * charWFloat) - scrollX;

                // Quick horizontal cull
                if (tokenX + (len * charWFloat) < bounds.X + gutterW || tokenX > bounds.X + bounds.Width)
                    continue;

                canvas.FontColor = theme.ColorForToken(span.Kind).ToMauiColor();
                canvas.DrawString(
                    tokenText,
                    tokenX,
                    y,
                    Math.Max(charWFloat * len + 12f, 20f),
                    lineH,
                    HorizontalAlignment.Left,
                    VerticalAlignment.Center,
                    TextFlow.OverflowBounds);
            }
        }

        // 6. Blinking caret
        if (controller.IsFocused && _caretVisible)
        {
            var caretX = bounds.X + gutterW + padLeft + (caretPos.Column * charWFloat) - scrollX;
            var caretY = bounds.Y + padTop + (caretPos.Line * lineH) - scrollY + 2f;
            if (caretY + lineH >= bounds.Y && caretY <= bounds.Y + bounds.Height)
            {
                canvas.FillColor = theme.Caret.ToMauiColor();
                canvas.FillRectangle(caretX, caretY, 1.8f, Math.Max(8f, lineH - 4f));
            }
        }

        canvas.RestoreState();

        // 7. Line numbers in gutter
        canvas.Font = MonoFont;
        canvas.FontSize = Math.Max(10f, fontSize - 1.5f);
        for (var lineIdx = firstLine; lineIdx <= lastLine; lineIdx++)
        {
            var y = bounds.Y + padTop + (lineIdx * lineH) - scrollY;
            if (y + lineH < bounds.Y || y > bounds.Y + bounds.Height)
                continue;

            canvas.FontColor = (lineIdx == caretPos.Line ? theme.LineNumberActive : theme.LineNumber).ToMauiColor();
            canvas.DrawString(
                (lineIdx + 1).ToString(System.Globalization.CultureInfo.InvariantCulture),
                bounds.X + 4f,
                y,
                Math.Max(16f, gutterW - 14f),
                lineH,
                HorizontalAlignment.Right,
                VerticalAlignment.Center,
                TextFlow.ClipBounds);
        }

        // 8. Minimal scrollbars
        DrawScrollbars(canvas, bounds, controller);
    }

    private static void DrawRangeBands(
        ICanvas canvas,
        RectF bounds,
        TextBuffer buffer,
        LineColumn startLc,
        LineColumn endLc,
        float gutterW,
        float padLeft,
        float padTop,
        float scrollX,
        float scrollY,
        float lineH,
        float charW,
        float cornerRadius)
    {
        for (var line = startLc.Line; line <= endLc.Line; line++)
        {
            var y = bounds.Y + padTop + (line * lineH) - scrollY;
            if (y + lineH < bounds.Y || y > bounds.Y + bounds.Height)
                continue;

            var lineLen = buffer.GetLineLength(line);
            var colStart = line == startLc.Line ? startLc.Column : 0;
            var colEnd = line == endLc.Line ? endLc.Column : lineLen + 1;
            var width = Math.Max(6f, (colEnd - colStart) * charW);
            var x = bounds.X + gutterW + padLeft + (colStart * charW) - scrollX;
            canvas.FillRoundedRectangle(x, y + 1f, width, Math.Max(6f, lineH - 2f), cornerRadius);
        }
    }

    private static void DrawScrollbars(ICanvas canvas, RectF bounds, EditorController controller)
    {
        var maxScrollY = controller.GetMaxScrollY();
        if (maxScrollY > 1)
        {
            var trackHeight = Math.Max(20f, bounds.Height - 12f);
            var contentHeight = (float)(controller.Buffer.LineCount * controller.LineHeight + controller.PaddingTop * 2);
            var ratio = Math.Clamp(bounds.Height / Math.Max(1f, contentHeight), 0.08f, 1f);
            var thumbHeight = Math.Max(28f, trackHeight * ratio);
            var travel = Math.Max(0f, trackHeight - thumbHeight);
            var progress = (float)(controller.ScrollY / maxScrollY);
            var thumbY = bounds.Y + 6f + (travel * progress);

            canvas.FillColor = controller.Theme.ScrollbarThumb.ToMauiColor();
            canvas.FillRoundedRectangle(bounds.X + bounds.Width - 9f, thumbY, 5f, thumbHeight, 2.5f);
        }

        var maxScrollX = controller.GetMaxScrollX();
        if (maxScrollX > 1)
        {
            var availableW = Math.Max(40f, bounds.Width - (float)controller.GutterWidth - 20f);
            var ratio = Math.Clamp(availableW / (availableW + (float)maxScrollX), 0.1f, 1f);
            var thumbW = Math.Max(32f, availableW * ratio);
            var travel = Math.Max(0f, availableW - thumbW);
            var progress = (float)(controller.ScrollX / maxScrollX);
            var thumbX = bounds.X + (float)controller.GutterWidth + 8f + (travel * progress);

            canvas.FillColor = controller.Theme.ScrollbarThumb.ToMauiColor();
            canvas.FillRoundedRectangle(thumbX, bounds.Y + bounds.Height - 9f, thumbW, 5f, 2.5f);
        }
    }

    private void StartBlinkLoopIfNeeded()
    {
        if (_blinkLoopRunning || Host is null)
            return;

        _blinkLoopRunning = true;
        RequestAnimationFrame(OnAnimationFrame);
    }

    private void OnAnimationFrame(TimeSpan timestamp)
    {
        if (!_blinkLoopRunning || _controller is null || !_controller.IsFocused)
        {
            _blinkLoopRunning = false;
            return;
        }

        if (_lastBlinkToggle == TimeSpan.Zero)
        {
            _lastBlinkToggle = timestamp;
        }
        else if (timestamp - _lastBlinkToggle >= CaretBlinkInterval)
        {
            _caretVisible = !_caretVisible;
            _lastBlinkToggle = timestamp;
            Invalidate();
        }

        RequestAnimationFrame(OnAnimationFrame);
    }

    private void HandleControllerChanged()
    {
        Invalidate();
        _onStateChanged?.Invoke();
    }

    private static EditorKey MapKey(string key) => key switch
    {
        "ArrowLeft" or "Left" => EditorKey.Left,
        "ArrowRight" or "Right" => EditorKey.Right,
        "ArrowUp" or "Up" => EditorKey.Up,
        "ArrowDown" or "Down" => EditorKey.Down,
        "Home" => EditorKey.Home,
        "End" => EditorKey.End,
        "PageUp" => EditorKey.PageUp,
        "PageDown" => EditorKey.PageDown,
        "Backspace" => EditorKey.Backspace,
        "Delete" => EditorKey.Delete,
        "Enter" or "Return" => EditorKey.Enter,
        "Tab" => EditorKey.Tab,
        "Escape" => EditorKey.Escape,
        "a" or "A" => EditorKey.A,
        "c" or "C" => EditorKey.C,
        "f" or "F" => EditorKey.F,
        "s" or "S" => EditorKey.S,
        "v" or "V" => EditorKey.V,
        "x" or "X" => EditorKey.X,
        "y" or "Y" => EditorKey.Y,
        "z" or "Z" => EditorKey.Z,
        _ => EditorKey.Unknown,
    };
}
