# InkCanvas

A calm, drawn-surface code and text editor built with **MauiReactor 5** (`Reactor.Maui 5.0.0-beta.3`) and **Shiny `Platform.Maui.Drawn`** (`0.1.0-beta.2`), structured as a **single-project MAUI app** (`Platform.Maui.Web.Sdk/0.9.6-beta`) backed by a zero-UI-dependency piece-table editor engine in `InkCanvas.Core`.

## Architecture

- **`src/InkCanvas.Core/`** (`net11.0`, zero UI deps, `TreatWarningsAsErrors=true`, `IsAotCompatible=true`)
  - `TextBuffer` — piece-table editable buffer with append-only add buffer, piece coalescing, lazy line-start index cache, EOL detection/export (`LF` / `CRLF`), offset/line-column binary search conversions, word-boundary navigation, and leading-whitespace helpers.
  - `SelectionRange` — normalized anchor/active selection model.
  - `UndoStack` — bounded undo/redo history with typed-character coalescing and hard breaks on newlines, deletes, selection replacements, pastes, indents, and explicit pauses.
  - `FindEngine` — literal find and replace-all supporting `matchCase` and `wholeWord`.
  - `SyntaxTokenizer` — single-pass, zero-regex per-line scanner for **C#**, **JSON**, and **Markdown** (with cross-line state for C# `/* ... */` block comments and Markdown ```` ``` ```` fenced code blocks).
  - `EditorTheme` — calm neutral **Slate Dark** and **Paper Light** palettes.
  - `EditorFileService` — file open/save returning **BetterErrors v2** zero-boxing `Result` / `Result<T>` values (`ValidationError`, `NotFoundError`, `Error.FromException`).
  - `EditorController` — pure headless editor engine handling keyboard commands, shortcuts (`Cmd/Ctrl+Z/Y/A/F/S/C/X/V`), auto-indent on Enter, Tab/Shift+Tab block indent/outdent, pointer hit-testing, double/triple click selection, drag selection, scroll clamping, viewport calculation, and line-token caching.
  - `SampleDocuments` — built-in C# (showcasing BetterErrors v2 C# 15 union `Result<T>`), JSON, and Markdown samples.
- **`src/InkCanvas.App/`** (Single MAUI project via `Platform.Maui.Web.Sdk/0.9.6-beta`, targeting `net11.0-maccatalyst;net11.0-macos;net11.0-browser`)
  - Shared UI at the project root: `EditorColors.cs`, `EditorDrawnNode.cs` (`View<EditorDrawnView>`), `EditorDrawnView.cs` (`DrawnView`), and `EditorShellPage.cs` (`Component<EditorShellState>`).
  - `Platforms/MacCatalyst/` — stock MAUI host (`UseMauiReactorApp<EditorShellPage>(...).UseDrawnNative()`).
  - `Platforms/MacOS/` — AppKit Skia host (`Platform.Maui.Skia.MacOS 0.3.13-beta` + `Platform.Maui.Drawn.Skia 0.1.0-beta.2` via `UseMauiAppSkiaMacOS(sp => new ReactorApplication<EditorShellPage>(sp)).UseSkiaMacOSEssentials().UseDrawnSkia().UseMauiReactor()`).
  - `Platforms/Browser/` — WebAssembly Skia host (`Platform.Maui.Skia.Web 0.3.13-beta` + `Platform.Maui.Web.Essentials 0.9.6-beta` + `Platform.Maui.Drawn.Skia 0.1.0-beta.2` via `UseMauiAppSkiaWeb(sp => new ReactorApplication<EditorShellPage>(sp)).UseWebEssentials().UseDrawnSkia().UseMauiReactor()`).
  - Sets `<MauiWebImplicitPackageReference>false</MauiWebImplicitPackageReference>` so the browser target uses the Skia backend instead of the implicit DOM `Platform.Maui.Web` package.
- **`tests/InkCanvas.Tests/`** (`net11.0`, xUnit) — fast unit tests for `TextBuffer`, `UndoStack`, `FindEngine`, `SyntaxTokenizer`, `EditorController`, and `EditorFileService` (zero MAUI workloads required).

## Workloads Required to Run Locally

```bash
# Install macOS AppKit and WebAssembly workloads (requires sudo for /usr/local/share/dotnet)
sudo dotnet workload install macos wasm-tools
```

## Build & Run

```bash
# Core + xUnit test suite (no MAUI workloads needed)
dotnet test tests/InkCanvas.Tests/InkCanvas.Tests.csproj -c Release

# macOS AppKit Skia desktop app (builds full .app bundle; pass -p:ValidateXcodeVersion=false on Xcode 26.x)
dotnet build src/InkCanvas.App/InkCanvas.App.csproj -f net11.0-macos -p:ValidateXcodeVersion=false
dotnet run --project src/InkCanvas.App/InkCanvas.App.csproj -f net11.0-macos -p:ValidateXcodeVersion=false

# WebAssembly Skia browser app (compiles & links libSkiaSharp.a + libHarfBuzzSharp.a)
dotnet build src/InkCanvas.App/InkCanvas.App.csproj -f net11.0-browser
dotnet run --project src/InkCanvas.App/InkCanvas.App.csproj -f net11.0-browser

# Mac Catalyst target (requires Xcode 27.3 for native bundling/linking)
dotnet build src/InkCanvas.App/InkCanvas.App.csproj -f net11.0-maccatalyst -c Release -p:CodesignKey=-
```

| Target | Status | Notes |
| --- | --- | --- |
| `InkCanvas.Core` (`net11.0`) | Built & tested (0 warnings, 0 errors) | Zero UI dependencies, `IsAotCompatible=true` |
| `InkCanvas.Tests` (`net11.0`) | 27/27 passing | Covers buffer, undo/redo, find/replace, tokenizer, controller, file I/O |
| `InkCanvas.App` (`net11.0-macos`) | **Built full `.app` (0 warnings, 0 errors)** | Pass `-p:ValidateXcodeVersion=false` on Xcode 26.3 |
| `InkCanvas.App` (`net11.0-browser`) | **Built full Wasm + Skia/HarfBuzz (0 warnings, 0 errors)** | Native `dotnet.native.wasm` linked with `wasm-tools` |
| `InkCanvas.App` (`net11.0-maccatalyst`) | C# compiled; bundle requires Xcode 27.3 | Local Xcode 26.3 lacks MacCatalyst 27.0/27.2 UIKit types (`MT4162`) |

### `UseDrawnNative()` Keyboard Limitation

Under stock MAUI (`UseDrawnNative()` on Mac Catalyst / Android), `Platform.Maui.Drawn.DrawnView` wires drawing, pointer/touch, and hover only. Keyboard, focus, and text input are not wired by `GraphicsViewHandler`. `EditorShellPage` includes a toggleable **Input** bridge bar on Mac Catalyst, while the Skia targets (`UseDrawnSkia()` on `net11.0-macos` and `net11.0-browser`) receive full native keyboard, focus, IME, cursor, and semantics support.

## Note on Local Packages

`local-packages/BetterErrors.2.0.0.nupkg` is included alongside `nuget.config` (with `<packageSourceMapping>` routing only `BetterErrors` to `./local-packages` and all other packages to `nuget.org`).

## License

MIT — Copyright (c) 2026 Ziaul Hasan Hamim.
