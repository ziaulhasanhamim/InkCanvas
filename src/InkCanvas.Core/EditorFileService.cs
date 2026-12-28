using System.Text;
using BetterErrors;

namespace InkCanvas.Core;

public sealed record LoadedDocument(
    string FilePath,
    string Content,
    LanguageMode Language,
    EolMode Eol);

/// <summary>
/// File open/save helpers returning zero-boxing BetterErrors v2 Result values.
/// </summary>
public static class EditorFileService
{
    public static Result<LoadedDocument> LoadFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return ValidationError.ForField("path", "File path cannot be empty.");

        if (!File.Exists(path))
            return NotFoundError.For("File", path, ErrorCode.From("Editor.FileNotFound"));

        try
        {
            var raw = File.ReadAllText(path, Encoding.UTF8);
            var eol = raw.Contains("\r\n", StringComparison.Ordinal) ? EolMode.CrLf : EolMode.Lf;
            var language = LanguageModeExtensions.DetectFromPath(path);
            return new LoadedDocument(path, raw, language, eol);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Error.FromException(ex, ErrorCode.From("Editor.ReadFailed"));
        }
    }

    public static Result SaveFile(string path, string content, EolMode eol = EolMode.Lf)
    {
        if (string.IsNullOrWhiteSpace(path))
            return ValidationError.ForField("path", "File path cannot be empty.");

        ArgumentNullException.ThrowIfNull(content);

        try
        {
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(directory) && !Directory.Exists(directory))
                Directory.CreateDirectory(directory);

            var normalized = content.Replace("\r\n", "\n", StringComparison.Ordinal)
                .Replace("\r", "\n", StringComparison.Ordinal);

            if (eol == EolMode.CrLf)
                normalized = normalized.Replace("\n", "\r\n", StringComparison.Ordinal);

            File.WriteAllText(path, normalized, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            return Result.Success;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Error.FromException(ex, ErrorCode.From("Editor.WriteFailed"));
        }
    }
}
