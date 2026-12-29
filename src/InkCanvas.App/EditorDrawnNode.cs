using InkCanvas.Core;
using MauiReactor;

namespace InkCanvas.App;

/// <summary>
/// MauiReactor 5 wrapper around <see cref="EditorDrawnView"/> exposing fluent
/// properties for composition inside <c>Component&lt;TState&gt;</c>.
/// </summary>
public sealed class EditorDrawnNode : View<EditorDrawnView>
{
    private EditorController? _controller;
    private EditorTheme? _theme;
    private double? _fontSize;
    private Action? _onStateChanged;

    public EditorDrawnNode Controller(EditorController controller)
    {
        _controller = controller;
        return this;
    }

    public EditorDrawnNode Theme(EditorTheme theme)
    {
        _theme = theme;
        return this;
    }

    public EditorDrawnNode FontSize(double fontSize)
    {
        _fontSize = fontSize;
        return this;
    }

    public EditorDrawnNode OnStateChanged(Action handler)
    {
        _onStateChanged = handler;
        return this;
    }

    protected override void OnUpdate()
    {
        base.OnUpdate();

        if (NativeControl is not { } control || _controller is null)
            return;

        if (_theme is not null)
            _controller.SetTheme(_theme);

        if (_fontSize.HasValue && Math.Abs(_controller.FontSize - _fontSize.Value) > 0.01)
            _controller.SetFontMetrics(_fontSize.Value);

        control.Bind(_controller, _onStateChanged);
    }
}
