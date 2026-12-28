# InkCanvas

A calm, drawn-surface code and text editor built with **MauiReactor 5** (`Reactor.Maui 5.0.0-beta.3`) and **Shiny `Platform.Maui.Drawn`** (`0.1.0-beta.2`), backed by a zero-UI-dependency piece-table editor engine in `InkCanvas.Core`.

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
- **`src/InkCanvas.UI/`** (`net11.0`, `Reactor.Maui 5.0.0-beta.3`, `Platform.Maui.Drawn 0.1.0-beta.2`)
  - `EditorDrawnView : DrawnView` — sets `HandlesInput = true`, `IsFocusable = true`, `Cursor = DrawnCursor.IBeam`, `SemanticRole = DrawnSemanticRole.TextField`, and `AcceptsTextInput => true`. Renders background, line-number gutter + divider, active-line highlight, find matches, selection bands, syntax-highlighted token runs with measured monospace font metrics, blinking caret via `RequestAnimationFrame`, and minimal scrollbars.
  - `EditorDrawnNode : View<EditorDrawnView>` — MauiReactor 5 wrapper exposing fluent `.Controller(...)`, `.Theme(...)`, `.FontSize(...)`, and `.OnStateChanged(...)` methods.
  - `EditorShellPage : Component<EditorShellState>` — minimalist toolbar (file tab + dirty dot, C#/JSON/Markdown sample switcher, font-size `-`/`+`, wrap toggle, find toggle, input bridge toggle, Slate/Paper theme toggle), collapsible Find & Replace bar, `EditorDrawnNode` canvas, optional native input bridge strip, and status bar (`Undo`/`Redo`, status message, `Ln X, Col Y`, selection length, line count, language, EOL, encoding).
- **Platform Heads**
  - **`src/InkCanvas.MacCatalyst/`** (`net11.0-maccatalyst`) — stock MAUI host using `UseMauiReactorApp<EditorShellPage>(...).UseDrawnNative()`.
  - **`src/InkCanvas.MacOS/`** (`net11.0-macos`) — AppKit Skia host using `Platform.Maui.Skia.MacOS 0.3.13-beta` + `Platform.Maui.Drawn.Skia 0.1.0-beta.2` via `UseMauiAppSkiaMacOS(sp => new ReactorApplication<EditorShellPage>(sp)).UseSkiaMacOSEssentials().UseDrawnSkia().UseMauiReactor()`.
  - **`src/InkCanvas.Web/`** (`net11.0-browser`) — WebAssembly Skia host using `Platform.Maui.Skia.Web 0.3.13-beta` + `Platform.Maui.Web.Essentials 0.9.6-beta` + `Platform.Maui.Drawn.Skia 0.1.0-beta.2` via `UseMauiAppSkiaWeb(sp => new ReactorApplication<EditorShellPage>(sp)).UseWebEssentials().UseDrawnSkia().UseMauiReactor()`.
- **`tests/InkCanvas.Tests/`** (`net11.0`, xUnit) — unit tests for `TextBuffer`, `UndoStack`, `FindEngine`, `SyntaxTokenizer`, `EditorController`, and `EditorFileService`.

## Note on Local Packages

`local-packages/BetterErrors.2.0.0.nupkg` is included alongside `nuget.config` (with `<packageSourceMapping>` routing only `BetterErrors` to `./local-packages` and all other packages to `nuget.org`).

## Build & Test Status

Commands verified on macOS arm64 with .NET SDK `11.0.100`:

```bash
# Core + xUnit test suite
dotnet test tests/InkCanvas.Tests/InkCanvas.Tests.csproj -c Release

# Shared MauiReactor 5 + DrawnView UI library
dotnet build src/InkCanvas.UI/InkCanvas.UI.csproj -c Release

# MacCatalyst host head
dotnet build src/InkCanvas.MacCatalyst/InkCanvas.MacCatalyst.csproj -c Release -p:CodesignKey=-
```

| Target | Status on this machine | Notes |
| --- | --- | --- |
| `InkCanvas.Core` (`net11.0`) | Built & tested (0 warnings, 0 errors) | Zero UI dependencies, `IsAotCompatible=true` |
| `InkCanvas.Tests` (`net11.0`) | 27/27 passing | Covers buffer, undo/redo, find/replace, tokenizer, controller, file I/O |
| `InkCanvas.UI` (`net11.0`) | Built (0 warnings, 0 errors) | `Reactor.Maui 5.0.0-beta.3` + `Platform.Maui.Drawn 0.1.0-beta.2` |
| `InkCanvas.MacCatalyst` (`net11.0-maccatalyst`) | C# compiled (0 warnings, 0 errors); bundle blocked by Xcode | `Microsoft.MacCatalyst.Sdk.net11.0_27.3` requires **Xcode 27.3**; local machine has **Xcode 26.3** (`Build 17C529`), so `ManagedRegistrar`/`TrimmableRegistrar` fails with `MT4162`/`MT2431`/`MT2471` on MacCatalyst 27.0/27.2 SDK types |
| `InkCanvas.MacOS` (`net11.0-macos`) | Not built locally | Requires `dotnet workload install macos` |
| `InkCanvas.Web` (`net11.0-browser`) | Not built locally | Requires `dotnet workload install wasm-tools` |

### `UseDrawnNative()` Keyboard Limitation

Under stock MAUI (`UseDrawnNative()` on Mac Catalyst / Android), `Platform.Maui.Drawn.DrawnView` wires drawing, pointer/touch, and hover only — keyboard, focus, and text input are not wired by `GraphicsViewHandler`. `EditorShellPage` includes a toggleable **Input** bridge bar so text can be inserted directly into the buffer on Mac Catalyst, while the Skia heads (`UseDrawnSkia()` on `InkCanvas.MacOS` and `InkCanvas.Web`) receive full native keyboard, focus, IME, cursor, and semantics support.

## License

MIT — Copyright (c) 2026 Ziaul Hasan Hamim.
