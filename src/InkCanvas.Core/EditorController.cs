using BetterErrors;

namespace InkCanvas.Core;

public enum EditorKey
{
    Unknown,
    Left,
    Right,
    Up,
    Down,
    Home,
    End,
    PageUp,
    PageDown,
    Backspace,
    Delete,
    Enter,
    Tab,
    Escape,
    A,
    C,
    F,
    S,
    V,
    X,
    Y,
    Z,
}

public sealed class EditorController
{
    private readonly List<TokenizedLine> _lineTokenCache = [];
    private int _tokenCacheVersion = -1;
    private LanguageMode _tokenCacheLanguage = LanguageMode.Plain;
    private bool _isDragging;

    public EditorController(string? initialText = null, LanguageMode language = LanguageMode.CSharp, string title = "Untitled.cs")
    {
        Buffer = new TextBuffer(initialText ?? string.Empty);
        Metadata = new DocumentMetadata
        {
            FallbackTitle = title,
            Language = language,
            Eol = Buffer.DetectedEol,
        };
        Selection = SelectionRange.Empty(0);
        RecalculateMetrics();
    }

    public TextBuffer Buffer { get; private set; }

    public UndoStack UndoStack { get; } = new();

    public DocumentMetadata Metadata { get; }

    public EditorTheme Theme { get; set; } = EditorTheme.SlateDark;

    public SelectionRange Selection { get; private set; }

    public int CaretOffset => Selection.Active;

    public LineColumn CaretPosition => Buffer.OffsetToLineColumn(CaretOffset);

    public int PreferredColumn { get; private set; }

    public double FontSize { get; private set; } = 14.0;

    public double LineHeight { get; private set; } = 22.0;

    public double CharWidth { get; private set; } = 8.4;

    public double GutterWidth { get; private set; } = 52.0;

    public double PaddingLeft { get; set; } = 12.0;

    public double PaddingTop { get; set; } = 10.0;

    public double ScrollX { get; set; }

    public double ScrollY { get; set; }

    public double ViewportWidth { get; set; } = 800.0;

    public double ViewportHeight { get; set; } = 600.0;

    public int TabSize { get; set; } = 4;

    public bool WordWrap { get; set; }

    public bool IsFocused { get; set; }

    public bool IsFindVisible { get; set; }

    public string FindQuery { get; private set; } = string.Empty;

    public string ReplaceText { get; set; } = string.Empty;

    public bool MatchCase { get; private set; }

    public bool WholeWord { get; private set; }

    public IReadOnlyList<TextMatch> FindMatches { get; private set; } = [];

    public int ActiveMatchIndex { get; private set; } = -1;

    public string? LastStatusMessage { get; set; }

    public event Action? Changed;

    public event Action? SaveRequested;

    public event Action<string>? CopyRequested;

    public event Func<string?>? PasteRequested;

    public void SetFontMetrics(double fontSize, double? charWidth = null, double? lineHeight = null)
    {
        SetFontMetricsInternal(fontSize, charWidth, lineHeight);
        NotifyChanged();
    }

    public void SetMeasuredFontMetrics(double fontSize, double charWidth, double lineHeight) =>
        SetFontMetricsInternal(fontSize, charWidth, lineHeight);

    private void SetFontMetricsInternal(double fontSize, double? charWidth, double? lineHeight)
    {
        FontSize = Math.Clamp(fontSize, 9.0, 32.0);
        LineHeight = lineHeight ?? Math.Round(FontSize * 1.57, 1);
        CharWidth = charWidth ?? (FontSize * 0.60);
        UpdateGutterWidth();
        ClampScroll();
    }

    public void SetViewport(double width, double height)
    {
        ViewportWidth = Math.Max(0, width);
        ViewportHeight = Math.Max(0, height);
        ClampScroll();
    }

    public void SetLanguage(LanguageMode language)
    {
        if (Metadata.Language == language)
            return;

        Metadata.Language = language;
        InvalidateTokenCache();
        NotifyChanged();
    }

    public void ToggleTheme()
    {
        Theme = Theme.IsDark ? EditorTheme.PaperLight : EditorTheme.SlateDark;
        NotifyChanged();
    }

    public void SetTheme(EditorTheme theme)
    {
        ArgumentNullException.ThrowIfNull(theme);
        Theme = theme;
        NotifyChanged();
    }

    public void ToggleWordWrap()
    {
        WordWrap = !WordWrap;
        if (WordWrap)
            ScrollX = 0;
        NotifyChanged();
    }

    public void ToggleFind(bool? visible = null)
    {
        IsFindVisible = visible ?? !IsFindVisible;
        if (IsFindVisible && Selection.HasSelection)
        {
            var selected = GetSelectedText();
            if (!selected.Contains('\n', StringComparison.Ordinal))
                SetFindQuery(selected, MatchCase, WholeWord);
        }
        else
        {
            NotifyChanged();
        }
    }

    public void LoadDocument(string content, LanguageMode language, string title, string? filePath = null, EolMode? eol = null)
    {
        Buffer = new TextBuffer(content);
        UndoStack.Clear();
        Metadata.FilePath = filePath;
        Metadata.FallbackTitle = title;
        Metadata.Language = language;
        Metadata.Eol = eol ?? Buffer.DetectedEol;
        Metadata.IsDirty = false;
        Selection = SelectionRange.Empty(0);
        PreferredColumn = 0;
        ScrollX = 0;
        ScrollY = 0;
        InvalidateTokenCache();
        UpdateGutterWidth();
        RefreshMatches();
        LastStatusMessage = $"Opened {Metadata.DisplayName}";
        NotifyChanged();
    }

    public Result OpenFile(string path)
    {
        var result = EditorFileService.LoadFile(path);
        return result switch
        {
            LoadedDocument doc => ApplyLoadedDocument(doc),
            Fault fault => FailWithStatus(fault),
        };
    }

    public Result SaveFile(string? path = null)
    {
        var target = path ?? Metadata.FilePath;
        if (string.IsNullOrWhiteSpace(target))
            return ValidationError.ForField("path", "No file path assigned for saving.");

        var result = EditorFileService.SaveFile(target, Buffer.GetText(), Metadata.Eol);
        if (result.IsSuccess)
        {
            Metadata.FilePath = target;
            Metadata.IsDirty = false;
            LastStatusMessage = $"Saved {Metadata.DisplayName}";
            NotifyChanged();
            return Result.Success;
        }

        if (result.TryGetError(out var fault))
            return FailWithStatus(fault);

        return result;
    }

    public string GetSelectedText() =>
        Selection.HasSelection
            ? Buffer.GetRange(Selection.Start, Selection.Length)
            : string.Empty;

    public string CopySelection()
    {
        var text = GetSelectedText();
        if (text.Length > 0)
            CopyRequested?.Invoke(text);
        return text;
    }

    public string CutSelection()
    {
        if (!Selection.HasSelection)
            return string.Empty;

        var text = CopySelection();
        DeleteSelectionInternal(EditKind.Delete);
        return text;
    }

    public void PasteText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length == 0)
            return;

        ApplyEdit(Selection.Start, Selection.Length, text, EditKind.Paste);
    }

    public void InsertText(string text, DateTimeOffset? timestampUtc = null)
    {
        if (string.IsNullOrEmpty(text))
            return;

        var normalized = text.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace("\r", "\n", StringComparison.Ordinal);

        if (normalized == "\n")
        {
            InsertNewlineWithAutoIndent();
            return;
        }

        var kind = Selection.HasSelection
            ? EditKind.Replace
            : (normalized.Length == 1 ? EditKind.Typing : EditKind.Paste);

        ApplyEdit(Selection.Start, Selection.Length, normalized, kind, timestampUtc);
    }

    public bool Undo()
    {
        var restored = UndoStack.Undo(Buffer);
        if (restored is null)
            return false;

        Selection = restored.Value;
        PreferredColumn = CaretPosition.Column;
        Metadata.IsDirty = true;
        UpdateGutterWidth();
        RefreshMatches();
        EnsureCaretVisible();
        NotifyChanged();
        return true;
    }

    public bool Redo()
    {
        var restored = UndoStack.Redo(Buffer);
        if (restored is null)
            return false;

        Selection = restored.Value;
        PreferredColumn = CaretPosition.Column;
        Metadata.IsDirty = true;
        UpdateGutterWidth();
        RefreshMatches();
        EnsureCaretVisible();
        NotifyChanged();
        return true;
    }

    public void SetFindQuery(string query, bool? matchCase = null, bool? wholeWord = null)
    {
        FindQuery = query ?? string.Empty;
        if (matchCase.HasValue)
            MatchCase = matchCase.Value;
        if (wholeWord.HasValue)
            WholeWord = wholeWord.Value;

        RefreshMatches();
        if (FindMatches.Count > 0)
        {
            ActiveMatchIndex = FindNearestMatchFromCaret();
            SelectMatch(ActiveMatchIndex);
        }
        else
        {
            ActiveMatchIndex = -1;
        }

        NotifyChanged();
    }

    public bool FindNext()
    {
        if (FindMatches.Count == 0)
            return false;

        ActiveMatchIndex = (ActiveMatchIndex + 1) % FindMatches.Count;
        SelectMatch(ActiveMatchIndex);
        NotifyChanged();
        return true;
    }

    public bool FindPrevious()
    {
        if (FindMatches.Count == 0)
            return false;

        ActiveMatchIndex = ActiveMatchIndex <= 0 ? FindMatches.Count - 1 : ActiveMatchIndex - 1;
        SelectMatch(ActiveMatchIndex);
        NotifyChanged();
        return true;
    }

    public bool ReplaceActive()
    {
        if (FindMatches.Count == 0 || ActiveMatchIndex < 0 || ActiveMatchIndex >= FindMatches.Count)
            return false;

        var match = FindMatches[ActiveMatchIndex];
        ApplyEdit(match.Offset, match.Length, ReplaceText, EditKind.Replace);
        if (FindMatches.Count > 0)
        {
            ActiveMatchIndex = Math.Clamp(ActiveMatchIndex, 0, FindMatches.Count - 1);
            SelectMatch(ActiveMatchIndex);
        }
        else
        {
            ActiveMatchIndex = -1;
        }

        NotifyChanged();
        return true;
    }

    public int ReplaceAll()
    {
        var (count, newText) = FindEngine.ReplaceAll(Buffer, FindQuery, ReplaceText, MatchCase, WholeWord);
        if (count == 0)
            return 0;

        ApplyEdit(0, Buffer.Length, newText, EditKind.Replace);
        ActiveMatchIndex = -1;
        LastStatusMessage = $"Replaced {count} match{(count == 1 ? "" : "es")}";
        NotifyChanged();
        return count;
    }

    public bool HandleKey(EditorKey key, bool shift = false, bool command = false, bool alt = false)
    {
        if (command)
        {
            switch (key)
            {
                case EditorKey.Z:
                    return shift ? Redo() : Undo();
                case EditorKey.Y:
                    return Redo();
                case EditorKey.A:
                    SelectAll();
                    return true;
                case EditorKey.F:
                    ToggleFind();
                    return true;
                case EditorKey.S:
                    SaveRequested?.Invoke();
                    return true;
                case EditorKey.C:
                    CopySelection();
                    return true;
                case EditorKey.X:
                    CutSelection();
                    return true;
                case EditorKey.V:
                    var clip = PasteRequested?.Invoke();
                    if (!string.IsNullOrEmpty(clip))
                        PasteText(clip);
                    return true;
                case EditorKey.Left:
                    MoveCaret(Buffer.GetLineStartForOffset(CaretOffset), shift, updatePreferred: true);
                    return true;
                case EditorKey.Right:
                    MoveCaret(Buffer.GetLineEndForOffset(CaretOffset), shift, updatePreferred: true);
                    return true;
                case EditorKey.Up or EditorKey.Home:
                    MoveCaret(0, shift, updatePreferred: true);
                    return true;
                case EditorKey.Down or EditorKey.End:
                    MoveCaret(Buffer.Length, shift, updatePreferred: true);
                    return true;
            }
        }

        switch (key)
        {
            case EditorKey.Left:
                if (!shift && Selection.HasSelection && !alt)
                    MoveCaret(Selection.Start, extend: false, updatePreferred: true);
                else if (alt)
                    MoveCaret(Buffer.MoveWordLeft(CaretOffset), shift, updatePreferred: true);
                else
                    MoveCaret(Math.Max(0, CaretOffset - 1), shift, updatePreferred: true);
                return true;

            case EditorKey.Right:
                if (!shift && Selection.HasSelection && !alt)
                    MoveCaret(Selection.End, extend: false, updatePreferred: true);
                else if (alt)
                    MoveCaret(Buffer.MoveWordRight(CaretOffset), shift, updatePreferred: true);
                else
                    MoveCaret(Math.Min(Buffer.Length, CaretOffset + 1), shift, updatePreferred: true);
                return true;

            case EditorKey.Up:
                MoveVertical(-1, shift);
                return true;

            case EditorKey.Down:
                MoveVertical(1, shift);
                return true;

            case EditorKey.Home:
                MoveHome(shift);
                return true;

            case EditorKey.End:
                MoveCaret(Buffer.GetLineEndForOffset(CaretOffset), shift, updatePreferred: true);
                return true;

            case EditorKey.PageUp:
                MoveVertical(-Math.Max(1, (int)(ViewportHeight / LineHeight) - 1), shift);
                return true;

            case EditorKey.PageDown:
                MoveVertical(Math.Max(1, (int)(ViewportHeight / LineHeight) - 1), shift);
                return true;

            case EditorKey.Backspace:
                HandleBackspace(alt);
                return true;

            case EditorKey.Delete:
                HandleDelete(alt);
                return true;

            case EditorKey.Enter:
                InsertNewlineWithAutoIndent();
                return true;

            case EditorKey.Tab:
                HandleTab(shift);
                return true;

            case EditorKey.Escape:
                if (IsFindVisible)
                {
                    IsFindVisible = false;
                    NotifyChanged();
                    return true;
                }
                if (Selection.HasSelection)
                {
                    Selection = SelectionRange.Empty(CaretOffset);
                    NotifyChanged();
                    return true;
                }
                return false;

            default:
                return false;
        }
    }

    public void SelectAll()
    {
        UndoStack.BreakCoalescing();
        Selection = new SelectionRange(0, Buffer.Length);
        PreferredColumn = CaretPosition.Column;
        NotifyChanged();
    }

    public void HandlePointerPressed(double x, double y, bool shift = false, int clickCount = 1)
    {
        IsFocused = true;
        UndoStack.BreakCoalescing();

        var offset = HitTestOffset(x, y);
        if (clickCount >= 3)
        {
            var lc = Buffer.OffsetToLineColumn(offset);
            var start = Buffer.GetLineStartOffset(lc.Line);
            var end = lc.Line + 1 < Buffer.LineCount
                ? Buffer.GetLineStartOffset(lc.Line + 1)
                : Buffer.GetLineEndOffset(lc.Line);
            Selection = new SelectionRange(start, end);
            _isDragging = false;
        }
        else if (clickCount == 2)
        {
            Selection = Buffer.GetWordRangeAt(offset);
            _isDragging = false;
        }
        else
        {
            MoveCaret(offset, shift, updatePreferred: true);
            _isDragging = true;
        }

        PreferredColumn = CaretPosition.Column;
        NotifyChanged();
    }

    public void HandlePointerMoved(double x, double y)
    {
        if (!_isDragging)
            return;

        var offset = HitTestOffset(x, y);
        if (offset != Selection.Active)
        {
            Selection = new SelectionRange(Selection.Anchor, offset);
            PreferredColumn = CaretPosition.Column;
            EnsureCaretVisible();
            NotifyChanged();
        }
    }

    public void HandlePointerReleased()
    {
        _isDragging = false;
    }

    public void HandlePointerWheel(double deltaX, double deltaY)
    {
        ScrollX -= deltaX;
        ScrollY -= deltaY;
        ClampScroll();
        NotifyChanged();
    }

    public int HitTestOffset(double x, double y)
    {
        var contentY = y + ScrollY - PaddingTop;
        var line = Math.Clamp((int)Math.Floor(contentY / LineHeight), 0, Buffer.LineCount - 1);

        var contentX = x + ScrollX - GutterWidth - PaddingLeft;
        var col = contentX <= 0 ? 0 : (int)Math.Round(contentX / CharWidth);
        return Buffer.LineColumnToOffset(line, col);
    }

    public (int FirstLine, int LastLine) GetVisibleLineRange()
    {
        var first = Math.Max(0, (int)Math.Floor((ScrollY - PaddingTop) / LineHeight) - 1);
        var visibleCount = (int)Math.Ceiling(ViewportHeight / LineHeight) + 2;
        var last = Math.Min(Buffer.LineCount - 1, first + Math.Max(1, visibleCount));
        return (first, last);
    }

    public double GetMaxScrollY()
    {
        var contentHeight = (Buffer.LineCount * LineHeight) + (PaddingTop * 2);
        return Math.Max(0, contentHeight - ViewportHeight + (LineHeight * 2));
    }

    public double GetMaxScrollX()
    {
        if (WordWrap)
            return 0;

        var maxChars = 0;
        var (first, last) = GetVisibleLineRange();
        for (var i = first; i <= last; i++)
        {
            var len = Buffer.GetLineLength(i);
            if (len > maxChars)
                maxChars = len;
        }

        var contentWidth = (maxChars * CharWidth) + (PaddingLeft * 2) + 40;
        var available = Math.Max(0, ViewportWidth - GutterWidth);
        return Math.Max(0, contentWidth - available);
    }

    public void ClampScroll()
    {
        ScrollX = Math.Clamp(ScrollX, 0, GetMaxScrollX());
        ScrollY = Math.Clamp(ScrollY, 0, GetMaxScrollY());
    }

    public void EnsureCaretVisible()
    {
        var lc = CaretPosition;
        var caretY = PaddingTop + (lc.Line * LineHeight);
        if (caretY < ScrollY + PaddingTop)
            ScrollY = Math.Max(0, caretY - PaddingTop);
        else if (caretY + LineHeight > ScrollY + ViewportHeight - 4)
            ScrollY = (caretY + LineHeight) - ViewportHeight + 4;

        if (!WordWrap)
        {
            var caretX = PaddingLeft + (lc.Column * CharWidth);
            var textViewportWidth = Math.Max(40, ViewportWidth - GutterWidth);
            if (caretX < ScrollX + PaddingLeft)
                ScrollX = Math.Max(0, caretX - PaddingLeft);
            else if (caretX + 16 > ScrollX + textViewportWidth)
                ScrollX = (caretX + 16) - textViewportWidth;
        }

        ClampScroll();
    }

    public IReadOnlyList<TokenSpan> GetLineTokens(int lineIndex)
    {
        if (lineIndex < 0 || lineIndex >= Buffer.LineCount)
            return [];

        if (_tokenCacheVersion != Buffer.Version || _tokenCacheLanguage != Metadata.Language)
        {
            _lineTokenCache.Clear();
            _tokenCacheVersion = Buffer.Version;
            _tokenCacheLanguage = Metadata.Language;
        }

        while (_lineTokenCache.Count <= lineIndex)
        {
            var idx = _lineTokenCache.Count;
            var prevState = idx == 0 ? LineLexState.Normal : _lineTokenCache[idx - 1].EndState;
            var lineText = Buffer.GetLine(idx);
            _lineTokenCache.Add(SyntaxTokenizer.TokenizeLine(lineText, Metadata.Language, prevState));
        }

        return _lineTokenCache[lineIndex].Spans;
    }

    private void InsertNewlineWithAutoIndent()
    {
        var lc = Buffer.OffsetToLineColumn(Selection.Start);
        var indent = Buffer.GetLeadingWhitespace(lc.Line);

        if (Metadata.Language is LanguageMode.CSharp or LanguageMode.Json)
        {
            var lineText = Buffer.GetLine(lc.Line);
            var beforeCaret = lineText[..Math.Min(lc.Column, lineText.Length)].TrimEnd();
            if (beforeCaret.EndsWith('{') || beforeCaret.EndsWith('['))
                indent += new string(' ', TabSize);
        }

        ApplyEdit(Selection.Start, Selection.Length, "\n" + indent, EditKind.Newline);
    }

    private void HandleBackspace(bool word)
    {
        if (Selection.HasSelection)
        {
            DeleteSelectionInternal(EditKind.Delete);
            return;
        }

        if (CaretOffset == 0)
            return;

        var start = word ? Buffer.MoveWordLeft(CaretOffset) : CaretOffset - 1;
        ApplyEdit(start, CaretOffset - start, string.Empty, EditKind.Delete);
    }

    private void HandleDelete(bool word)
    {
        if (Selection.HasSelection)
        {
            DeleteSelectionInternal(EditKind.Delete);
            return;
        }

        if (CaretOffset >= Buffer.Length)
            return;

        var end = word ? Buffer.MoveWordRight(CaretOffset) : CaretOffset + 1;
        ApplyEdit(CaretOffset, end - CaretOffset, string.Empty, EditKind.Delete);
    }

    private void HandleTab(bool outdent)
    {
        var spaces = new string(' ', TabSize);

        if (Selection.HasSelection && Buffer.OffsetToLineColumn(Selection.Start).Line != Buffer.OffsetToLineColumn(Selection.End).Line)
        {
            var startLine = Buffer.OffsetToLineColumn(Selection.Start).Line;
            var endLine = Buffer.OffsetToLineColumn(Selection.End).Line;
            var rangeStart = Buffer.GetLineStartOffset(startLine);
            var rangeEnd = Buffer.GetLineEndOffset(endLine);
            var block = Buffer.GetRange(rangeStart, rangeEnd - rangeStart);
            var lines = block.Split('\n');

            for (var i = 0; i < lines.Length; i++)
            {
                if (outdent)
                {
                    var remove = 0;
                    while (remove < TabSize && remove < lines[i].Length && lines[i][remove] == ' ')
                        remove++;
                    lines[i] = lines[i][remove..];
                }
                else
                {
                    lines[i] = spaces + lines[i];
                }
            }

            var updated = string.Join('\n', lines);
            ApplyEdit(rangeStart, rangeEnd - rangeStart, updated, EditKind.Indent);
            Selection = new SelectionRange(rangeStart, rangeStart + updated.Length);
            NotifyChanged();
            return;
        }

        if (outdent)
        {
            var lc = CaretPosition;
            var lineStart = Buffer.GetLineStartOffset(lc.Line);
            var lineText = Buffer.GetLine(lc.Line);
            var remove = 0;
            while (remove < TabSize && remove < lineText.Length && lineText[remove] == ' ')
                remove++;

            if (remove > 0)
                ApplyEdit(lineStart, remove, string.Empty, EditKind.Indent);
            return;
        }

        var col = CaretPosition.Column;
        var count = TabSize - (col % TabSize);
        ApplyEdit(Selection.Start, Selection.Length, new string(' ', count), EditKind.Indent);
    }

    private void MoveHome(bool shift)
    {
        var lc = CaretPosition;
        var lineStart = Buffer.GetLineStartOffset(lc.Line);
        var indent = Buffer.GetLeadingWhitespace(lc.Line).Length;
        var firstNonWs = lineStart + indent;
        var target = CaretOffset == firstNonWs ? lineStart : firstNonWs;
        MoveCaret(target, shift, updatePreferred: true);
    }

    private void MoveVertical(int lineDelta, bool shift)
    {
        var lc = CaretPosition;
        var targetLine = Math.Clamp(lc.Line + lineDelta, 0, Buffer.LineCount - 1);
        var targetOffset = Buffer.LineColumnToOffset(targetLine, PreferredColumn);
        MoveCaret(targetOffset, shift, updatePreferred: false);
    }

    private void MoveCaret(int targetOffset, bool extend, bool updatePreferred)
    {
        UndoStack.BreakCoalescing();
        targetOffset = Math.Clamp(targetOffset, 0, Buffer.Length);
        Selection = extend
            ? new SelectionRange(Selection.Anchor, targetOffset)
            : SelectionRange.Empty(targetOffset);

        if (updatePreferred)
            PreferredColumn = CaretPosition.Column;

        EnsureCaretVisible();
        NotifyChanged();
    }

    private void DeleteSelectionInternal(EditKind kind)
    {
        if (!Selection.HasSelection)
            return;

        ApplyEdit(Selection.Start, Selection.Length, string.Empty, kind);
    }

    private void ApplyEdit(int offset, int deleteLength, string insertText, EditKind kind, DateTimeOffset? timestampUtc = null)
    {
        var selBefore = Selection;
        var removed = deleteLength > 0 ? Buffer.Delete(offset, deleteLength) : string.Empty;
        if (insertText.Length > 0)
            Buffer.Insert(offset, insertText);

        var caretAfter = offset + insertText.Length;
        var selAfter = SelectionRange.Empty(caretAfter);
        Selection = selAfter;
        PreferredColumn = CaretPosition.Column;
        Metadata.IsDirty = true;

        UndoStack.Record(new EditOperation(
            offset,
            removed,
            insertText,
            selBefore,
            selAfter,
            kind,
            timestampUtc ?? DateTimeOffset.UtcNow));

        UpdateGutterWidth();
        RefreshMatches();
        EnsureCaretVisible();
        NotifyChanged();
    }

    private void RefreshMatches()
    {
        FindMatches = string.IsNullOrEmpty(FindQuery)
            ? []
            : FindEngine.FindAll(Buffer, FindQuery, MatchCase, WholeWord);

        if (FindMatches.Count == 0)
            ActiveMatchIndex = -1;
        else if (ActiveMatchIndex >= FindMatches.Count)
            ActiveMatchIndex = 0;
    }

    private int FindNearestMatchFromCaret()
    {
        for (var i = 0; i < FindMatches.Count; i++)
        {
            if (FindMatches[i].Offset >= CaretOffset)
                return i;
        }

        return 0;
    }

    private void SelectMatch(int index)
    {
        if (index < 0 || index >= FindMatches.Count)
            return;

        var match = FindMatches[index];
        Selection = new SelectionRange(match.Offset, match.Offset + match.Length);
        PreferredColumn = CaretPosition.Column;
        EnsureCaretVisible();
    }

    private void RecalculateMetrics()
    {
        LineHeight = Math.Round(FontSize * 1.57, 1);
        CharWidth = FontSize * 0.60;
        UpdateGutterWidth();
    }

    private void UpdateGutterWidth()
    {
        var digits = Math.Max(2, Buffer.LineCount.ToString(System.Globalization.CultureInfo.InvariantCulture).Length);
        GutterWidth = (digits * CharWidth) + 28.0;
    }

    private void InvalidateTokenCache()
    {
        _lineTokenCache.Clear();
        _tokenCacheVersion = -1;
    }

    private Result ApplyLoadedDocument(LoadedDocument doc)
    {
        LoadDocument(doc.Content, doc.Language, Path.GetFileName(doc.FilePath), doc.FilePath, doc.Eol);
        return Result.Success;
    }

    private Result FailWithStatus(Fault fault)
    {
        LastStatusMessage = fault.Message;
        NotifyChanged();
        return fault;
    }

    private void NotifyChanged() => Changed?.Invoke();
}
