using BetterErrors;
using InkCanvas.Core;
using Xunit;

namespace InkCanvas.Tests;

public sealed class EditorFileServiceTests : IDisposable
{
    private readonly string _tempDir;

    public EditorFileServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"inkcanvas-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void LoadFile_MissingFile_ReturnsNotFoundError()
    {
        var missing = Path.Combine(_tempDir, "does-not-exist.cs");
        var result = EditorFileService.LoadFile(missing);

        var matched = result switch
        {
            LoadedDocument => "ok",
            NotFoundError nf => $"notfound:{nf.Code}",
            Fault f => $"other:{f.Code}",
        };

        Assert.Equal("notfound:Editor.FileNotFound", matched);
    }

    [Fact]
    public void LoadFile_EmptyPath_ReturnsValidationError()
    {
        var result = EditorFileService.LoadFile("   ");
        Assert.True(result.IsFailure);
        Assert.True(result.TryGetError(out var fault));
        Assert.IsType<ValidationError>(fault);
    }

    [Fact]
    public void SaveAndLoad_RoundTripsContentLanguageAndEol()
    {
        var path = Path.Combine(_tempDir, "sample.json");
        var saveResult = EditorFileService.SaveFile(path, "{\n  \"ok\": true\n}", EolMode.CrLf);
        Assert.True(saveResult.IsSuccess);

        var loadResult = EditorFileService.LoadFile(path);
        Assert.True(loadResult.TryGetValue(out LoadedDocument? doc));
        Assert.NotNull(doc);
        Assert.Equal(LanguageMode.Json, doc.Language);
        Assert.Equal(EolMode.CrLf, doc.Eol);
        Assert.Equal("{\r\n  \"ok\": true\r\n}", doc.Content);
    }

    [Fact]
    public void SaveFile_InvalidPath_ReturnsValidationError()
    {
        var result = EditorFileService.SaveFile("", "content");
        Assert.True(result.TryGetError(out var fault));
        Assert.IsType<ValidationError>(fault);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }
}
