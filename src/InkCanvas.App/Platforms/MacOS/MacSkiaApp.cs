using Microsoft.Maui.Hosting;
using Microsoft.Maui.Platform.Skia.MacOS;

namespace InkCanvas.App;

public sealed class MacSkiaApp : MacSkiaApplication
{
    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}
