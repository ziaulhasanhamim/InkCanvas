using InkCanvas.Core;
using MauiReactor;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.Hosting;
#if MACCATALYST
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Platform.Drawn;
#elif MACOS
using Microsoft.Maui.Essentials.Skia.MacOS;
using Microsoft.Maui.Platform.Drawn.Skia;
using Microsoft.Maui.Platform.Skia.MacOS;
#elif BROWSER
using Microsoft.Maui.Essentials.Web;
using Microsoft.Maui.Platform.Drawn.Skia;
using Microsoft.Maui.Platform.Skia.Web;
#endif

namespace InkCanvas.App;

/// <summary>
/// Shared cross-platform MAUI startup configuring the platform host, drawn backend,
/// MauiReactor 5, fonts, logging, and application services.
/// </summary>
public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();

        ConfigurePlatformHost(builder);
        ConfigureFontsAndStyles(builder);
        ConfigureServices(builder.Services);

#if DEBUG && MACCATALYST
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }

    private static void ConfigurePlatformHost(MauiAppBuilder builder)
    {
#if MACCATALYST
        builder
            .UseMauiReactorApp<EditorShellPage>(
                unhandledExceptionAction: e => Debug.WriteLine($"Unhandled InkCanvas exception: {e.ExceptionObject}"))
            .UseDrawnNative();
#elif MACOS
        builder
            .UseMauiAppSkiaMacOS(sp => new ReactorApplication<EditorShellPage>(sp))
            .UseSkiaMacOSEssentials()
            .UseDrawnSkia()
            .UseMauiReactor();
#elif BROWSER
        builder
            .UseMauiAppSkiaWeb(sp => new ReactorApplication<EditorShellPage>(sp))
            .UseWebEssentials()
            .UseDrawnSkia()
            .UseMauiReactor();
#endif
    }

    private static void ConfigureFontsAndStyles(MauiAppBuilder builder)
    {
        // Register custom fonts or shared theme/style resources here once added under Resources/Fonts.
        _ = builder;
    }

    private static void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton(_ =>
        {
            var sample = SampleDocuments.CSharpSample;
            return new EditorController(sample.Content, sample.Language, sample.Title)
            {
                IsFocused = true,
                LastStatusMessage = "Ready",
            };
        });
    }
}
