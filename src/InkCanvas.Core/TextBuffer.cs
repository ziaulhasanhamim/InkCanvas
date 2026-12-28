using System.Text;

namespace InkCanvas.Core;

/// <summary>
/// Editable text buffer backed by a piece table with a lazily rebuilt line-start index.
/// Avoids copying the full document string on each insert or delete.
/// </summary>
public sealed class TextBuffer
{
    private readonly record struct Piece(bool IsAdd, int Start, int Length);

    private readonly string _original;
    private readonly StringBuilder _add = new();
    private readonly List<Piece> _pieces = [];
    private int _length;
    private int[]? _lineStarts;

    public TextBuffer(string? initialText = null)
    {
        _original = NormalizeNewlines(initialText ?? string.Empty);
        if (_original.Length > 0)
        {
            _pieces.Add(new Piece(IsAdd: false, Start: 0, Length: _original.Length));
            _length = _original.Length;
        }

        DetectedEol = DetectEol(initialText ?? string.Empty);
    }

    public int Length => _length;

    public int Version { get; private set; }

    public EolMode DetectedEol { get; }

    public int PieceCount => _pieces.Count;

    public int LineCount => EnsureLineStarts().Length;

    public char this[int offset]
    {
        get
        {
            if ((uint)offset >= (uint)_length)
                throw new ArgumentOutOfRangeException(nameof(offset));

            var remaining = offset;
            foreach (var piece in _pieces)
            {
                if (remaining < piece.Length)
                    return GetChar(piece, remaining);

                remaining -= piece.Length;
            }

            throw new ArgumentOutOfRangeException(nameof(offset));
        }
    }

    public void Insert(int offset, string text)
    {
        if (offset < 0 || offset > _length)
            throw new ArgumentOutOfRangeException(nameof(offset));

        ArgumentNullException.ThrowIfNull(text);
        if (text.Length == 0)
            return;

        var normalized = NormalizeNewlines(text);
        if (normalized.Length == 0)
            return;

        var addStart = _add.Length;
        _add.Append(normalized);
        var inserted = new Piece(IsAdd: true, Start: addStart, Length: normalized.Length);

        if (_pieces.Count == 0)
        {
            _pieces.Add(inserted);
        }
        else if (offset == _length)
        {
            var last = _pieces[^1];
            if (last.IsAdd && last.Start + last.Length == inserted.Start)
                _pieces[^1] = last with { Length = last.Length + inserted.Length };
            else
                _pieces.Add(inserted);
        }
        else
        {
            var (index, innerOffset) = Locate(offset);
            var current = _pieces[index];

            if (innerOffset == 0)
            {
                if (index > 0)
                {
                    var prev = _pieces[index - 1];
                    if (prev.IsAdd && prev.Start + prev.Length == inserted.Start)
                    {
                        _pieces[index - 1] = prev with { Length = prev.Length + inserted.Length };
                        FinalizeMutation(normalized.Length);
                        return;
                    }
                }

                _pieces.Insert(index, inserted);
            }
            else
            {
                var left = new Piece(current.IsAdd, current.Start, innerOffset);
                var right = new Piece(current.IsAdd, current.Start + innerOffset, current.Length - innerOffset);
                _pieces[index] = left;
                _pieces.Insert(index + 1, inserted);
                _pieces.Insert(index + 2, right);
            }
        }

        FinalizeMutation(normalized.Length);
    }

    public string Delete(int offset, int length)
    {
        if (offset < 0 || offset > _length)
            throw new ArgumentOutOfRangeException(nameof(offset));

        if (length < 0 || offset + length > _length)
            throw new ArgumentOutOfRangeException(nameof(length));

        if (length == 0)
            return string.Empty;

        var removed = GetRange(offset, length);
        var deleteEnd = offset + length;

        var pos = 0;
        var i = 0;
        while (i < _pieces.Count && pos < deleteEnd)
        {
            var piece = _pieces[i];
            var pieceStart = pos;
            var pieceEnd = pos + piece.Length;
            pos = pieceEnd;

            if (pieceEnd <= offset)
            {
                i++;
                continue;
            }

            if (pieceStart >= deleteEnd)
                break;

            var keepLeft = Math.Max(0, offset - pieceStart);
            var keepRight = Math.Max(0, pieceEnd - deleteEnd);

            if (keepLeft == 0 && keepRight == 0)
            {
                _pieces.RemoveAt(i);
                continue;
            }

            if (keepLeft > 0 && keepRight > 0)
            {
                var left = new Piece(piece.IsAdd, piece.Start, keepLeft);
                var right = new Piece(piece.IsAdd, piece.Start + piece.Length - keepRight, keepRight);
                _pieces[i] = left;
                _pieces.Insert(i + 1, right);
                break;
            }

            if (keepLeft > 0)
            {
                _pieces[i] = new Piece(piece.IsAdd, piece.Start, keepLeft);
                i++;
            }
            else
            {
                _pieces[i] = new Piece(piece.IsAdd, piece.Start + piece.Length - keepRight, keepRight);
                break;
            }
        }

        FinalizeMutation(-length);
        return removed;
    }

    public string Replace(int offset, int length, string text)
    {
        var removed = Delete(offset, length);
        Insert(offset, text);
        return removed;
    }

    public string GetText() => _length == 0 ? string.Empty : GetRange(0, _length);

    public string GetText(EolMode eol)
    {
        var text = GetText();
        return eol == EolMode.CrLf ? text.Replace("\n", "\r\n", StringComparison.Ordinal) : text;
    }

    public string GetRange(int offset, int length)
    {
        if (offset < 0 || offset > _length)
            throw new ArgumentOutOfRangeException(nameof(offset));

        if (length < 0 || offset + length > _length)
            throw new ArgumentOutOfRangeException(nameof(length));

        if (length == 0)
            return string.Empty;

        var sb = new StringBuilder(length);
        var end = offset + length;
        var pos = 0;

        foreach (var piece in _pieces)
        {
            var pieceStart = pos;
            var pieceEnd = pos + piece.Length;
            pos = pieceEnd;

            if (pieceEnd <= offset)
                continue;

            if (pieceStart >= end)
                break;

            var startInPiece = Math.Max(0, offset - pieceStart);
            var endInPiece = Math.Min(piece.Length, end - pieceStart);
            var take = endInPiece - startInPiece;

            if (piece.IsAdd)
                sb.Append(_add, piece.Start + startInPiece, take);
            else
                sb.Append(_original, piece.Start + startInPiece, take);
        }

        return sb.ToString();
    }

    public string GetLine(int line)
    {
        var starts = EnsureLineStarts();
        if ((uint)line >= (uint)starts.Length)
            throw new ArgumentOutOfRangeException(nameof(line));

        var start = starts[line];
        var end = line + 1 < starts.Length ? starts[line + 1] - 1 : _length;
        return end <= start ? string.Empty : GetRange(start, end - start);
    }

    public int GetLineLength(int line)
    {
        var starts = EnsureLineStarts();
        if ((uint)line >= (uint)starts.Length)
            throw new ArgumentOutOfRangeException(nameof(line));

        var start = starts[line];
        var end = line + 1 < starts.Length ? starts[line + 1] - 1 : _length;
        return Math.Max(0, end - start);
    }

    public int GetLineStartOffset(int line)
    {
        var starts = EnsureLineStarts();
        line = Math.Clamp(line, 0, starts.Length - 1);
        return starts[line];
    }

    public int GetLineEndOffset(int line)
    {
        var starts = EnsureLineStarts();
        line = Math.Clamp(line, 0, starts.Length - 1);
        return line + 1 < starts.Length ? starts[line + 1] - 1 : _length;
    }

    public LineColumn OffsetToLineColumn(int offset)
    {
        offset = Math.Clamp(offset, 0, _length);
        var starts = EnsureLineStarts();

        var lo = 0;
        var hi = starts.Length - 1;
        while (lo <= hi)
        {
            var mid = lo + ((hi - lo) / 2);
            if (starts[mid] <= offset)
                lo = mid + 1;
            else
                hi = mid - 1;
        }

        var line = Math.Max(0, hi);
        return new LineColumn(line, offset - starts[line]);
    }

    public int LineColumnToOffset(int line, int column)
    {
        var starts = EnsureLineStarts();
        line = Math.Clamp(line, 0, starts.Length - 1);
        var maxCol = GetLineLength(line);
        column = Math.Clamp(column, 0, maxCol);
        return starts[line] + column;
    }

    public int GetLineStartForOffset(int offset)
    {
        var lc = OffsetToLineColumn(offset);
        return GetLineStartOffset(lc.Line);
    }

    public int GetLineEndForOffset(int offset)
    {
        var lc = OffsetToLineColumn(offset);
        return GetLineEndOffset(lc.Line);
    }

    public int MoveWordLeft(int offset)
    {
        offset = Math.Clamp(offset, 0, _length);
        if (offset == 0)
            return 0;

        var pos = offset - 1;
        while (pos > 0 && IsHorizontalWhitespace(this[pos]))
            pos--;

        if (this[pos] == '\n')
            return pos;

        var kind = ClassifyChar(this[pos]);
        while (pos > 0 && ClassifyChar(this[pos - 1]) == kind)
            pos--;

        return pos;
    }

    public int MoveWordRight(int offset)
    {
        offset = Math.Clamp(offset, 0, _length);
        if (offset >= _length)
            return _length;

        var pos = offset;
        if (this[pos] == '\n')
            return pos + 1;

        var kind = ClassifyChar(this[pos]);
        while (pos < _length && ClassifyChar(this[pos]) == kind)
            pos++;

        while (pos < _length && IsHorizontalWhitespace(this[pos]))
            pos++;

        return pos;
    }

    public SelectionRange GetWordRangeAt(int offset)
    {
        if (_length == 0)
            return SelectionRange.Empty(0);

        var pos = Math.Clamp(offset, 0, _length - 1);
        if (this[pos] == '\n' && pos > 0)
            pos--;

        var kind = ClassifyChar(this[pos]);
        var start = pos;
        while (start > 0 && ClassifyChar(this[start - 1]) == kind)
            start--;

        var end = pos + 1;
        while (end < _length && ClassifyChar(this[end]) == kind)
            end++;

        return new SelectionRange(start, end);
    }

    public string GetLeadingWhitespace(int line)
    {
        var text = GetLine(line);
        var count = 0;
        while (count < text.Length && (text[count] is ' ' or '\t'))
            count++;

        return count == 0 ? string.Empty : text[..count];
    }

    private void FinalizeMutation(int deltaLength)
    {
        _length += deltaLength;
        _lineStarts = null;
        Version++;
    }

    private (int Index, int InnerOffset) Locate(int offset)
    {
        var pos = 0;
        for (var i = 0; i < _pieces.Count; i++)
        {
            var len = _pieces[i].Length;
            if (offset < pos + len)
                return (i, offset - pos);

            pos += len;
        }

        return (_pieces.Count - 1, _pieces[^1].Length);
    }

    private char GetChar(Piece piece, int innerOffset) =>
        piece.IsAdd ? _add[piece.Start + innerOffset] : _original[piece.Start + innerOffset];

    private int[] EnsureLineStarts()
    {
        if (_lineStarts is not null)
            return _lineStarts;

        var starts = new List<int> { 0 };
        var pos = 0;

        foreach (var piece in _pieces)
        {
            if (piece.IsAdd)
            {
                for (var i = 0; i < piece.Length; i++)
                {
                    if (_add[piece.Start + i] == '\n')
                        starts.Add(pos + i + 1);
                }
            }
            else
            {
                var span = _original.AsSpan(piece.Start, piece.Length);
                var searchFrom = 0;
                while (true)
                {
                    var idx = span[searchFrom..].IndexOf('\n');
                    if (idx < 0)
                        break;

                    var abs = searchFrom + idx;
                    starts.Add(pos + abs + 1);
                    searchFrom = abs + 1;
                }
            }

            pos += piece.Length;
        }

        _lineStarts = [.. starts];
        return _lineStarts;
    }

    private static string NormalizeNewlines(string input)
    {
        if (!input.Contains('\r', StringComparison.Ordinal))
            return input;

        return input.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace("\r", "\n", StringComparison.Ordinal);
    }

    private static EolMode DetectEol(string input) =>
        input.Contains("\r\n", StringComparison.Ordinal) ? EolMode.CrLf : EolMode.Lf;

    private static bool IsHorizontalWhitespace(char c) => c is ' ' or '\t';

    private static int ClassifyChar(char c)
    {
        if (char.IsLetterOrDigit(c) || c == '_')
            return 1;
        if (c is ' ' or '\t')
            return 2;
        if (c == '\n')
            return 3;
        return 4;
    }
}
