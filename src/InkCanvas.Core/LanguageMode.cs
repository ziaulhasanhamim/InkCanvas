namespace InkCanvas.Core;

public enum LanguageMode
{
    Plain,
    CSharp,
    Json,
    Markdown,
}

public enum EolMode
{
    Lf,
    CrLf,
}

public static class LanguageModeExtensions
{
    public static string DisplayName(this LanguageMode mode) => mode switch
    {
        LanguageMode.CSharp => "C#",
        LanguageMode.Json => "JSON",
        LanguageMode.Markdown => "Markdown",
        _ => "Plain",
    };

    public static LanguageMode DetectFromPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return LanguageMode.Plain;

        return Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".cs" or ".csx" => LanguageMode.CSharp,
            ".json" or ".jsonc" => LanguageMode.Json,
            ".md" or ".markdown" or ".mdx" => LanguageMode.Markdown,
            _ => LanguageMode.Plain,
        };
    }

    public static string NewLineString(this EolMode eol) =>
        eol == EolMode.CrLf ? "\r\n" : "\n";

    public static string DisplayName(this EolMode eol) =>
        eol == EolMode.CrLf ? "CRLF" : "LF";
}

public sealed class DocumentMetadata
{
    public string? FilePath { get; set; }

    public string DisplayName =>
        string.IsNullOrWhiteSpace(FilePath)
            ? FallbackTitle
            : Path.GetFileName(FilePath);

    public string FallbackTitle { get; set; } = "Untitled.cs";

    public bool IsDirty { get; set; }

    public EolMode Eol { get; set; } = EolMode.Lf;

    public LanguageMode Language { get; set; } = LanguageMode.CSharp;

    public string EncodingName { get; set; } = "UTF-8";
}
