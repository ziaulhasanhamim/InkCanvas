using InkCanvas.UI;
using MauiReactor;
using Microsoft.Maui.Essentials.Web;
using Microsoft.Maui.Hosting;
using Microsoft.Maui.Platform.Drawn.Skia;
using Microsoft.Maui.Platform.Skia.Web;

namespace InkCanvas.Web;

public sealed class WebSkiaApp : WebSkiaApplication
{
    protected override MauiApp CreateMauiApp() => MauiApp.CreateBuilder()
        .UseMauiAppSkiaWeb(sp => new ReactorApplication<EditorShellPage>(sp))
        .UseWebEssentials()
        .UseDrawnSkia()
        .UseMauiReactor()
        .Build();
}
