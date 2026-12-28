namespace InkCanvas.Core;

public enum EditKind
{
    Typing,
    Newline,
    Delete,
    Replace,
    Paste,
    Indent,
    Other,
}

public sealed record EditOperation(
    int Offset,
    string RemovedText,
    string InsertedText,
    SelectionRange SelectionBefore,
    SelectionRange SelectionAfter,
    EditKind Kind,
    DateTimeOffset TimestampUtc);

/// <summary>
/// Manages undo/redo history with typed-character coalescing and hard breaks
/// on newlines, deletes, selection replacements, pastes, and explicit breaks.
/// </summary>
public sealed class UndoStack
{
    private static readonly TimeSpan CoalesceWindow = TimeSpan.FromMilliseconds(1500);

    private readonly int _maxDepth;
    private readonly List<EditOperation> _undo = [];
    private readonly List<EditOperation> _redo = [];
    private bool _breakNext;

    public UndoStack(int maxDepth = 500)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxDepth, 1);
        _maxDepth = maxDepth;
    }

    public bool CanUndo => _undo.Count > 0;

    public bool CanRedo => _redo.Count > 0;

    public int UndoCount => _undo.Count;

    public int RedoCount => _redo.Count;

    public void BreakCoalescing() => _breakNext = true;

    public void Clear()
    {
        _undo.Clear();
        _redo.Clear();
        _breakNext = false;
    }

    public void Record(EditOperation op)
    {
        ArgumentNullException.ThrowIfNull(op);
        _redo.Clear();

        if (!_breakNext && _undo.Count > 0 && CanCoalesce(_undo[^1], op))
        {
            var prev = _undo[^1];
            _undo[^1] = prev with
            {
                InsertedText = prev.InsertedText + op.InsertedText,
                SelectionAfter = op.SelectionAfter,
                TimestampUtc = op.TimestampUtc,
            };
        }
        else
        {
            _undo.Add(op);
            if (_undo.Count > _maxDepth)
                _undo.RemoveAt(0);
        }

        _breakNext = op.Kind != EditKind.Typing;
    }

    public SelectionRange? Undo(TextBuffer buffer)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        if (_undo.Count == 0)
            return null;

        var op = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
        _redo.Add(op);
        _breakNext = true;

        if (op.InsertedText.Length > 0)
            buffer.Delete(op.Offset, op.InsertedText.Length);

        if (op.RemovedText.Length > 0)
            buffer.Insert(op.Offset, op.RemovedText);

        return op.SelectionBefore.Clamp(buffer.Length);
    }

    public SelectionRange? Redo(TextBuffer buffer)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        if (_redo.Count == 0)
            return null;

        var op = _redo[^1];
        _redo.RemoveAt(_redo.Count - 1);
        _undo.Add(op);
        _breakNext = true;

        if (op.RemovedText.Length > 0)
            buffer.Delete(op.Offset, op.RemovedText.Length);

        if (op.InsertedText.Length > 0)
            buffer.Insert(op.Offset, op.InsertedText);

        return op.SelectionAfter.Clamp(buffer.Length);
    }

    private static bool CanCoalesce(EditOperation prev, EditOperation next)
    {
        if (prev.Kind != EditKind.Typing || next.Kind != EditKind.Typing)
            return false;

        if (prev.RemovedText.Length > 0 || next.RemovedText.Length > 0)
            return false;

        if (next.InsertedText.Length != 1 || prev.InsertedText.Length == 0)
            return false;

        if (next.Offset != prev.Offset + prev.InsertedText.Length)
            return false;

        if (next.TimestampUtc - prev.TimestampUtc > CoalesceWindow)
            return false;

        var prevChar = prev.InsertedText[^1];
        var nextChar = next.InsertedText[0];
        if (nextChar == '\n' || prevChar == '\n')
            return false;

        // Break coalescing when transitioning from whitespace to word characters.
        if (char.IsWhiteSpace(prevChar) && !char.IsWhiteSpace(nextChar))
            return false;

        return true;
    }
}
