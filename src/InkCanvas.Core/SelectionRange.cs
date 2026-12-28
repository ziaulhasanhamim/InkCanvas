namespace InkCanvas.Core;

/// <summary>
/// Represents an ordered character selection between an anchor (where selection started)
/// and an active end (where the caret currently sits).
/// </summary>
public readonly record struct SelectionRange(int Anchor, int Active)
{
    public static SelectionRange Empty(int offset) => new(offset, offset);

    public int Start => Math.Min(Anchor, Active);

    public int End => Math.Max(Anchor, Active);

    public int Length => End - Start;

    public bool HasSelection => Anchor != Active;

    public bool Contains(int offset) => offset >= Start && offset < End;

    public SelectionRange CollapseToStart() => Empty(Start);

    public SelectionRange CollapseToEnd() => Empty(End);

    public SelectionRange Clamp(int maxLength)
    {
        var anchor = Math.Clamp(Anchor, 0, maxLength);
        var active = Math.Clamp(Active, 0, maxLength);
        return new SelectionRange(anchor, active);
    }
}

public readonly record struct LineColumn(int Line, int Column);
