using Microsoft.Maui.Hosting;
using Microsoft.Maui.Platform.Skia.Web;

namespace InkCanvas.App;

public sealed class WebSkiaApp : WebSkiaApplication
{
    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}
