using Microsoft.Maui.Platform.Skia.MacOS;

namespace InkCanvas.MacOS;

public static class Program
{
    public static void Main(string[] args) => MacSkiaApplication.Run<MacSkiaApp>(args);
}
