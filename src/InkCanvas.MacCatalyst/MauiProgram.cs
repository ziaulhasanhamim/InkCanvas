using System.Diagnostics;
using InkCanvas.UI;
using MauiReactor;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Hosting;
using Microsoft.Maui.Platform.Drawn;

namespace InkCanvas.MacCatalyst;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiReactorApp<EditorShellPage>(
                unhandledExceptionAction: e => Debug.WriteLine($"Unhandled InkCanvas exception: {e.ExceptionObject}"))
            .UseDrawnNative();

#if DEBUG
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}
