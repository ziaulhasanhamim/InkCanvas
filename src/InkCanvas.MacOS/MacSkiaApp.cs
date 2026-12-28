using InkCanvas.UI;
using MauiReactor;
using Microsoft.Maui.Essentials.Skia.MacOS;
using Microsoft.Maui.Hosting;
using Microsoft.Maui.Platform.Drawn.Skia;
using Microsoft.Maui.Platform.Skia.MacOS;

namespace InkCanvas.MacOS;

public sealed class MacSkiaApp : MacSkiaApplication
{
    protected override MauiApp CreateMauiApp() => MauiApp.CreateBuilder()
        .UseMauiAppSkiaMacOS(sp => new ReactorApplication<EditorShellPage>(sp))
        .UseSkiaMacOSEssentials()
        .UseDrawnSkia()
        .UseMauiReactor()
        .Build();
}
