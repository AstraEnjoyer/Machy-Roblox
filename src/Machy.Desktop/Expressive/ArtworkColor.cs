using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Machy.Desktop.Expressive;

// Samples follow bitmap lifetime and never hold a game or its pixels alive.
internal sealed class ArtworkColor
{
    private static readonly ConditionalWeakTable<Bitmap, ArtworkColor> Samples = new();
    private Color? Tone { get; }

    internal static Color For(Bitmap bitmap, Color fallback) =>
        Samples.GetValue(bitmap, static image => new ArtworkColor(image)).Tone ?? fallback;

    internal static Color Action(Color tone, Color accent, bool darkSurface = true)
    {
        // Keep the button distinct from the surface even on a bright cover.
        byte Mix(byte channel, byte tint) => (byte)Math.Round(darkSurface
            ? 145 + .35 * channel + .08 * tint
            : .42 * channel + .04 * tint);
        return Color.FromRgb(Mix(tone.R, accent.R), Mix(tone.G, accent.G), Mix(tone.B, accent.B));
    }

    private ArtworkColor(Bitmap image)
    {
        // Prefer bright, saturated regions over sky haze, white lettering and
        // black bars. Average a tiny filtered image, once per decoded cover.
        const int width = 16, height = 9, stride = width * 4;
        try
        {
            using var sample = new RenderTargetBitmap(new PixelSize(width, height));
            using (var context = sample.CreateDrawingContext())
                context.DrawImage(image, new Rect(0, 0, width, height));
            bool bgra = sample.Format == PixelFormat.Bgra8888;
            if (!bgra && sample.Format != PixelFormat.Rgba8888) return;
            var bytes = GC.AllocateArray<byte>(height * stride, pinned: true);
            sample.CopyPixels(new PixelRect(0, 0, width, height), Marshal.UnsafeAddrOfPinnedArrayElement(bytes, 0), bytes.Length, stride);
            double r = 0, g = 0, b = 0, total = 0;
            for (int i = 0; i < bytes.Length; i += 4)
            {
                if (bytes[i + 3] < 200) continue;
                int red = bytes[i + (bgra ? 2 : 0)], green = bytes[i + 1], blue = bytes[i + (bgra ? 0 : 2)];
                int high = Math.Max(red, Math.Max(green, blue));
                int range = high - Math.Min(red, Math.Min(green, blue));
                if (range < 22) continue;
                double weight = range * range * high;
                r += red * weight;
                g += green * weight;
                b += blue * weight;
                total += weight;
            }
            if (total > 0) Tone = Color.FromRgb((byte)(r / total), (byte)(g / total), (byte)(b / total));
        }
        catch (NotSupportedException)
        {
            // Some rendering backends provide drawable, GPU-only images.
        }
    }
}
