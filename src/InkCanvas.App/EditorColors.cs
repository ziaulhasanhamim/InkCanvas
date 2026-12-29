using InkCanvas.Core;
using Microsoft.Maui.Graphics;

namespace InkCanvas.App;

internal static class EditorColors
{
    public static Color ToMauiColor(this RgbColor c) =>
        Color.FromRgba(c.R, c.G, c.B, c.A);

    public static Color WithAlpha(this RgbColor c, byte alpha) =>
        Color.FromRgba(c.R, c.G, c.B, alpha);
}
