namespace InkCanvas.Core;

public static class SampleDocuments
{
    public static (string Title, LanguageMode Language, string Content) CSharpSample { get; } = (
        "DocumentLoader.cs",
        LanguageMode.CSharp,
        """
        using BetterErrors;

        namespace InkCanvas.Samples;

        /// <summary>
        /// Example showcasing BetterErrors v2 zero-boxing C# 15 union Results.
        /// </summary>
        public sealed class DocumentLoader
        {
            private readonly Dictionary<string, string> _cache = new(StringComparer.Ordinal);

            public Result<string> Load(string path)
            {
                if (string.IsNullOrWhiteSpace(path))
                    return ValidationError.ForField("path", "A file path is required.");

                if (_cache.TryGetValue(path, out var cached))
                    return cached;

                if (!File.Exists(path))
                    return NotFoundError.For("Document", path);

                var text = File.ReadAllText(path);
                _cache[path] = text;
                return text;
            }

            public string FormatOutcome(string path) => Load(path) switch
            {
                string content => $"Loaded {content.Length} chars from {path}",
                NotFoundError nf => $"Missing document: {nf.Message}",
                ValidationError ve => $"Invalid input: {ve.Message}",
                Fault fault => $"[{fault.Code}] {fault.Message}",
            };
        }
        """);

    public static (string Title, LanguageMode Language, string Content) JsonSample { get; } = (
        "editor.settings.json",
        LanguageMode.Json,
        """
        {
          "editor": {
            "theme": "slate",
            "fontSize": 14,
            "tabSize": 4,
            "wordWrap": false,
            "insertSpaces": true,
            "eol": "lf"
          },
          "renderer": {
            "engine": "Platform.Maui.Drawn",
            "caretBlinkMs": 530,
            "lineNumbers": true,
            "targets": ["maccatalyst", "macos-skia", "web-skia"]
          },
          "telemetry": null
        }
        """);

    public static (string Title, LanguageMode Language, string Content) MarkdownSample { get; } = (
        "NOTES.md",
        LanguageMode.Markdown,
        """
        # InkCanvas Architecture Notes

        A calm, drawn-surface code editor built with **MauiReactor 5** and
        Shiny `Platform.Maui.Drawn`.

        ## Core Components

        - `TextBuffer` — piece-table buffer with lazy line-start indexing
        - `UndoStack` — coalesced typing history with hard edit boundaries
        - `SyntaxTokenizer` — single-pass per-line scanner (zero regex)
        - `EditorController` — pure headless engine, 100% unit-testable

        > Keep the surface quiet so the code reads clearly.

        ```csharp
        var buffer = new TextBuffer("hello world");
        buffer.Insert(5, ", drawn");
        ```

        See [Shiny mauiplatforms](https://github.com/shinyorg/mauiplatforms) for host adapters.
        """);
}
