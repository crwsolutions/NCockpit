using System.Globalization;
using NCockpit.Models;
using NCockpit.ViewModels;
using SkiaSharp;
using Svg.Skia;

namespace NCockpit.Converters;

/// <summary>
/// Composites a project's declared icon into the single rounded-square
/// <see cref="ImageSource"/> of a 40 DIP slot: the background image with the
/// optional MAUI foreground glyph drawn over it, masked to rounded corners.
/// Accepts a <see cref="ProjectListItem"/> (overview rows) or a
/// <see cref="Project"/> (details header). PNG and SVG are rasterized in
/// memory at load time (the Windows image pipeline has no SVG decoder);
/// nothing is written to disk. ICO paths pass through untouched, since
/// SkiaSharp has no ICO decoder.
/// </summary>
public class ProjectIconConverter : IValueConverter
{
    /// <summary>Raster size in pixels: the 40 DIP list slot at 2x scale.</summary>
    private const int RasterSize = 80;

    /// <summary>Corner radius in pixels: 8 DIP at 2x, matching the initial box.</summary>
    private const float CornerRadius = 16f;

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var (background, foreground) = value switch
        {
            ProjectListItem item => (NullIfEmpty(item.IconPath), NullIfEmpty(item.IconForegroundPath)),
            Project project => (NullIfEmpty(project.IconPath), NullIfEmpty(project.IconForegroundPath)),
            _ => (null, null)
        };
        if (background is null && foreground is null)
        {
            return null!;
        }

        // SkiaSharp has no ICO decoder: let the Windows pipeline render it,
        // without the rounded mask.
        if (background is not null
            && string.Equals(Path.GetExtension(background), ".ico", StringComparison.OrdinalIgnoreCase))
        {
            return background;
        }

        return Render(background, foreground)
            ?? (background is not null ? background : null!);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }

    private static string? NullIfEmpty(string? path) =>
        string.IsNullOrEmpty(path) ? null : path;

    /// <summary>
    /// Draws the background and, over it, the foreground glyph, each fitted
    /// into the square raster, then encodes the result as a PNG stream.
    /// Returns null when the raster could not be built at all.
    /// </summary>
    private static ImageSource? Render(string? background, string? foreground)
    {
        try
        {
            using var bitmap = new SKBitmap(RasterSize, RasterSize);
            using var canvas = new SKCanvas(bitmap);
            canvas.Clear(SKColors.Transparent);

            // The rounded-square mask clips everything drawn afterwards.
            using (var builder = new SKPathBuilder())
            {
                builder.AddRoundRect(new SKRect(0, 0, bitmap.Width, bitmap.Height), CornerRadius, CornerRadius);
                using var mask = builder.Detach();
                canvas.ClipPath(mask);
            }

            DrawFit(canvas, background);
            DrawFit(canvas, foreground);

            using var stream = new MemoryStream();
            bitmap.Encode(stream, SKEncodedImageFormat.Png, 100);
            var bytes = stream.ToArray();
            return ImageSource.FromStream(() => new MemoryStream(bytes));
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Draws one icon file (PNG or SVG) into the canvas, scaled to fit the
    /// square and centered, preserving its aspect ratio.
    /// </summary>
    private static void DrawFit(SKCanvas canvas, string? path)
    {
        if (path is null)
        {
            return;
        }

        using var image = LoadImage(path);
        if (image is null)
        {
            return;
        }

        var scale = Math.Min(RasterSize / (double)image.Width, RasterSize / (double)image.Height);
        var width = (float)(image.Width * scale);
        var height = (float)(image.Height * scale);
        var destination = new SKRect(
            (RasterSize - width) / 2f,
            (RasterSize - height) / 2f,
            (RasterSize + width) / 2f,
            (RasterSize + height) / 2f);

        // High-quality filtering: these icons downscale up to ~6x, and cheap
        // sampling drops thin light strokes (the artwork then reads black).
        var sampling = new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear);
        canvas.DrawBitmap(image, new SKRect(0, 0, image.Width, image.Height), destination, sampling);
    }

    private static SKBitmap? LoadImage(string path)
    {
        if (string.Equals(Path.GetExtension(path), ".svg", StringComparison.OrdinalIgnoreCase))
        {
            return LoadSvg(path);
        }

        return SKBitmap.Decode(File.ReadAllBytes(path));
    }

    private static SKBitmap? LoadSvg(string path)
    {
        using var svg = new SKSvg();
        if (svg.Load(path) is null)
        {
            return null;
        }

        var picture = svg.Picture;
        if (picture is null)
        {
            return null;
        }

        var bounds = picture.CullRect;
        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return null;
        }

        // Rasterize at the SVG's own size; DrawFit scales it into the slot.
        using var stream = new MemoryStream();
        picture.ToImage(stream, SKColors.Transparent, SKEncodedImageFormat.Png, 100, 1f, 1f,
            SKColorType.Rgba8888, SKAlphaType.Premul, null!);
        return SKBitmap.Decode(stream.ToArray());
    }
}