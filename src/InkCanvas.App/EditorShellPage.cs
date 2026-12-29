using InkCanvas.Core;
using MauiReactor;
using Microsoft.Maui.Controls;

namespace InkCanvas.App;

public sealed class EditorShellState
{
    public int Revision { get; set; }
    public string FindQuery { get; set; } = string.Empty;
    public string ReplaceText { get; set; } = string.Empty;
    public string BridgeInput { get; set; } = string.Empty;
    public bool ShowInputBridge { get; set; }
    public bool MatchCase { get; set; }
    public bool WholeWord { get; set; }
}

/// <summary>
/// Minimalist MauiReactor 5 shell hosting the Shiny Platform.Maui.Drawn code editor surface.
/// </summary>
public sealed class EditorShellPage : Component<EditorShellState>
{
    private readonly EditorController _controller;

    public EditorShellPage()
    {
        var sample = SampleDocuments.CSharpSample;
        _controller = new EditorController(sample.Content, sample.Language, sample.Title)
        {
            IsFocused = true,
            LastStatusMessage = "Ready",
        };
        _controller.SaveRequested += HandleSaveRequested;
    }

    public override VisualNode Render()
    {
        var theme = _controller.Theme;
        var bg = theme.Background.ToMauiColor();
        var surface = theme.Surface.ToMauiColor();
        var border = theme.SurfaceBorder.ToMauiColor();
        var fg = theme.Foreground.ToMauiColor();
        var muted = theme.MutedForeground.ToMauiColor();
        var accent = theme.Accent.ToMauiColor();
        var lc = _controller.CaretPosition;
        var dirtyDot = _controller.Metadata.IsDirty ? " •" : "";
        var matchSummary = _controller.FindMatches.Count > 0
            ? $"{_controller.ActiveMatchIndex + 1}/{_controller.FindMatches.Count}"
            : (_controller.FindQuery.Length > 0 ? "0/0" : "");

        return ContentPage(
            Grid("Auto,Auto,*,Auto,Auto", "*",
                // Row 0: Minimalist toolbar
                Border(
                    Grid("*", "Auto,*,Auto",
                        // Left: file tab pill + dirty indicator
                        HStack(spacing: 8,
                            Label("InkCanvas")
                                .FontSize(13)
                                .FontAttributes(FontAttributes.Bold)
                                .TextColor(accent)
                                .VCenter(),
                            BoxView()
                                .WidthRequest(1)
                                .HeightRequest(16)
                                .Color(border)
                                .VCenter(),
                            Border(
                                HStack(spacing: 6,
                                    Label($"{_controller.Metadata.DisplayName}{dirtyDot}")
                                        .FontSize(12)
                                        .FontFamily("Menlo")
                                        .TextColor(fg)
                                        .VCenter(),
                                    Label(_controller.Metadata.Language.DisplayName())
                                        .FontSize(10)
                                        .TextColor(muted)
                                        .VCenter()
                                )
                            )
                            .Padding(10, 4)
                            .Stroke(border)
                            .StrokeThickness(1)
                            .BackgroundColor(bg)
                            .StrokeCornerRadius(6)
                        ).VCenter(),

                        // Center: sample switcher pills
                        HStack(spacing: 4,
                            SampleButton("C#", SampleDocuments.CSharpSample, theme),
                            SampleButton("JSON", SampleDocuments.JsonSample, theme),
                            SampleButton("Markdown", SampleDocuments.MarkdownSample, theme)
                        )
                        .HCenter()
                        .VCenter()
                        .GridColumn(1),

                        // Right: controls
                        HStack(spacing: 6,
                            ToolbarButton("−", () =>
                            {
                                _controller.SetFontMetrics(_controller.FontSize - 1);
                                Bump();
                            }, theme),
                            Label($"{(int)_controller.FontSize}px")
                                .FontSize(11)
                                .TextColor(muted)
                                .VCenter(),
                            ToolbarButton("+", () =>
                            {
                                _controller.SetFontMetrics(_controller.FontSize + 1);
                                Bump();
                            }, theme),
                            ToolbarButton(_controller.WordWrap ? "Wrap: On" : "Wrap", () =>
                            {
                                _controller.ToggleWordWrap();
                                Bump();
                            }, theme, _controller.WordWrap),
                            ToolbarButton("Find", () =>
                            {
                                _controller.ToggleFind();
                                Bump();
                            }, theme, _controller.IsFindVisible),
                            ToolbarButton("Input", () =>
                            {
                                SetState(s => s.ShowInputBridge = !s.ShowInputBridge);
                            }, theme, State.ShowInputBridge),
                            ToolbarButton(theme.IsDark ? "Paper" : "Slate", () =>
                            {
                                _controller.ToggleTheme();
                                Bump();
                            }, theme)
                        ).VCenter().GridColumn(2)
                    )
                    .Padding(12, 8)
                )
                .BackgroundColor(surface)
                .Stroke(border)
                .StrokeThickness(1)
                .GridRow(0),

                // Row 1: Collapsible Find & Replace bar
                _controller.IsFindVisible
                    ? RenderFindBar(theme, matchSummary)
                    : null,

                // Row 2: Main DrawnView editor canvas
                new EditorDrawnNode()
                    .Controller(_controller)
                    .Theme(theme)
                    .FontSize(_controller.FontSize)
                    .OnStateChanged(Bump)
                    .HFill()
                    .VFill()
                    .GridRow(2),

                // Row 3: Optional native keyboard/text-input bridge (for UseDrawnNative() on MacCatalyst/Android)
                State.ShowInputBridge
                    ? RenderInputBridge(theme)
                    : null,

                // Row 4: Calm status bar
                Border(
                    Grid("*", "Auto,*,Auto",
                        HStack(spacing: 10,
                            StatusButton("Undo", _controller.UndoStack.CanUndo, () =>
                            {
                                _controller.Undo();
                                Bump();
                            }, theme),
                            StatusButton("Redo", _controller.UndoStack.CanRedo, () =>
                            {
                                _controller.Redo();
                                Bump();
                            }, theme),
                            Label(_controller.LastStatusMessage ?? "")
                                .FontSize(11)
                                .TextColor(muted)
                                .VCenter()
                        ).VCenter(),

                        HStack(spacing: 14,
                            Label($"Ln {lc.Line + 1}, Col {lc.Column + 1}")
                                .FontSize(11)
                                .FontFamily("Menlo")
                                .TextColor(fg)
                                .VCenter(),
                            _controller.Selection.HasSelection
                                ? Label($"{_controller.Selection.Length} sel")
                                    .FontSize(11)
                                    .TextColor(accent)
                                    .VCenter()
                                : null,
                            Label($"{_controller.Buffer.LineCount} lines")
                                .FontSize(11)
                                .TextColor(muted)
                                .VCenter(),
                            Label(_controller.Metadata.Language.DisplayName())
                                .FontSize(11)
                                .TextColor(muted)
                                .VCenter(),
                            Label(_controller.Metadata.Eol.DisplayName())
                                .FontSize(11)
                                .TextColor(muted)
                                .VCenter(),
                            Label(_controller.Metadata.EncodingName)
                                .FontSize(11)
                                .TextColor(muted)
                                .VCenter()
                        )
                        .VCenter()
                        .GridColumn(2)
                    )
                    .Padding(12, 5)
                )
                .BackgroundColor(surface)
                .Stroke(border)
                .StrokeThickness(1)
                .GridRow(4)
            )
            .BackgroundColor(bg)
        )
        .Title($"InkCanvas — {_controller.Metadata.DisplayName}");
    }

    private VisualNode RenderFindBar(EditorTheme theme, string matchSummary)
    {
        var bg = theme.Background.ToMauiColor();
        var surface = theme.Surface.ToMauiColor();
        var border = theme.SurfaceBorder.ToMauiColor();
        var fg = theme.Foreground.ToMauiColor();
        var muted = theme.MutedForeground.ToMauiColor();

        return Border(
            HStack(spacing: 8,
                Entry()
                    .Placeholder("Find…")
                    .Text(State.FindQuery)
                    .OnTextChanged(text =>
                    {
                        SetState(s => s.FindQuery = text ?? string.Empty);
                        _controller.SetFindQuery(text ?? string.Empty, State.MatchCase, State.WholeWord);
                    })
                    .FontSize(12)
                    .FontFamily("Menlo")
                    .TextColor(fg)
                    .PlaceholderColor(muted)
                    .BackgroundColor(bg)
                    .WidthRequest(190),
                Entry()
                    .Placeholder("Replace…")
                    .Text(State.ReplaceText)
                    .OnTextChanged(text =>
                    {
                        var val = text ?? string.Empty;
                        _controller.ReplaceText = val;
                        SetState(s => s.ReplaceText = val);
                    })
                    .FontSize(12)
                    .FontFamily("Menlo")
                    .TextColor(fg)
                    .PlaceholderColor(muted)
                    .BackgroundColor(bg)
                    .WidthRequest(170),
                Label(matchSummary)
                    .FontSize(11)
                    .TextColor(muted)
                    .WidthRequest(42)
                    .HorizontalTextAlignment(TextAlignment.Center)
                    .VCenter(),
                ToolbarButton("Aa", () =>
                {
                    var next = !State.MatchCase;
                    SetState(s => s.MatchCase = next);
                    _controller.SetFindQuery(State.FindQuery, next, State.WholeWord);
                }, theme, State.MatchCase),
                ToolbarButton("W", () =>
                {
                    var next = !State.WholeWord;
                    SetState(s => s.WholeWord = next);
                    _controller.SetFindQuery(State.FindQuery, State.MatchCase, next);
                }, theme, State.WholeWord),
                ToolbarButton("Prev", () =>
                {
                    _controller.FindPrevious();
                    Bump();
                }, theme),
                ToolbarButton("Next", () =>
                {
                    _controller.FindNext();
                    Bump();
                }, theme),
                ToolbarButton("Replace", () =>
                {
                    _controller.ReplaceActive();
                    Bump();
                }, theme),
                ToolbarButton("All", () =>
                {
                    _controller.ReplaceAll();
                    Bump();
                }, theme),
                ToolbarButton("×", () =>
                {
                    _controller.ToggleFind(false);
                    Bump();
                }, theme)
            )
            .Padding(12, 6)
        )
        .BackgroundColor(surface)
        .Stroke(border)
        .StrokeThickness(1)
        .GridRow(1);
    }

    private VisualNode RenderInputBridge(EditorTheme theme)
    {
        var bg = theme.Background.ToMauiColor();
        var surface = theme.Surface.ToMauiColor();
        var border = theme.SurfaceBorder.ToMauiColor();
        var fg = theme.Foreground.ToMauiColor();
        var muted = theme.MutedForeground.ToMauiColor();

        return Border(
            HStack(spacing: 8,
                Label("Native Input Bridge (MacCatalyst / Android UseDrawnNative):")
                    .FontSize(11)
                    .TextColor(muted)
                    .VCenter(),
                Entry()
                    .Placeholder("Type text and press Enter to insert at caret…")
                    .Text(State.BridgeInput)
                    .OnTextChanged(text => SetState(s => s.BridgeInput = text ?? string.Empty))
                    .OnCompleted(() =>
                    {
                        if (State.BridgeInput.Length > 0)
                        {
                            _controller.InsertText(State.BridgeInput);
                            SetState(s => s.BridgeInput = string.Empty);
                        }
                        else
                        {
                            _controller.HandleKey(EditorKey.Enter);
                            Bump();
                        }
                    })
                    .FontSize(12)
                    .FontFamily("Menlo")
                    .TextColor(fg)
                    .PlaceholderColor(muted)
                    .BackgroundColor(bg)
                    .WidthRequest(320),
                ToolbarButton("Insert", () =>
                {
                    if (State.BridgeInput.Length > 0)
                    {
                        _controller.InsertText(State.BridgeInput);
                        SetState(s => s.BridgeInput = string.Empty);
                    }
                }, theme),
                ToolbarButton("↵", () =>
                {
                    _controller.HandleKey(EditorKey.Enter);
                    Bump();
                }, theme),
                ToolbarButton("⌫", () =>
                {
                    _controller.HandleKey(EditorKey.Backspace);
                    Bump();
                }, theme)
            )
            .Padding(12, 6)
        )
        .BackgroundColor(surface)
        .Stroke(border)
        .StrokeThickness(1)
        .GridRow(3);
    }

    private VisualNode SampleButton(
        string label,
        (string Title, LanguageMode Language, string Content) sample,
        EditorTheme theme)
    {
        var active = _controller.Metadata.Language == sample.Language;
        return ToolbarButton(label, () =>
        {
            _controller.LoadDocument(sample.Content, sample.Language, sample.Title);
            Bump();
        }, theme, active);
    }

    private static VisualNode ToolbarButton(string text, Action onClick, EditorTheme theme, bool active = false)
    {
        var bg = active ? theme.AccentSoft.ToMauiColor() : theme.Background.ToMauiColor();
        var stroke = active ? theme.Accent.ToMauiColor() : theme.SurfaceBorder.ToMauiColor();
        var fg = active ? theme.Accent.ToMauiColor() : theme.Foreground.ToMauiColor();

        return Button(text)
            .OnClicked(onClick)
            .FontSize(11)
            .TextColor(fg)
            .BackgroundColor(bg)
            .BorderColor(stroke)
            .BorderWidth(1)
            .CornerRadius(5)
            .Padding(8, 3)
            .HeightRequest(26)
            .MinimumWidthRequest(28);
    }

    private static VisualNode StatusButton(string text, bool enabled, Action onClick, EditorTheme theme)
    {
        return Button(text)
            .OnClicked(onClick)
            .IsEnabled(enabled)
            .FontSize(11)
            .TextColor(enabled ? theme.Foreground.ToMauiColor() : theme.MutedForeground.ToMauiColor())
            .BackgroundColor(Colors.Transparent)
            .BorderWidth(0)
            .Padding(4, 1)
            .HeightRequest(22);
    }

    private void HandleSaveRequested()
    {
        if (string.IsNullOrWhiteSpace(_controller.Metadata.FilePath))
        {
            _controller.LastStatusMessage = "In-memory buffer — assign a file path to save";
            Bump();
            return;
        }

        _ = _controller.SaveFile();
        Bump();
    }

    private void Bump() => SetState(s => s.Revision++);
}
