using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Lab6.Lab9.Texturing;

public enum TextureFiltering
{
    Bilinear,
    Nearest,
}

public static class TextureFilteringNames
{
    public static string DisplayName(this TextureFiltering filtering) => filtering switch
    {
        TextureFiltering.Bilinear => "Билинейная",
        TextureFiltering.Nearest => "Ближайший сосед",
        _ => throw new ArgumentOutOfRangeException(nameof(filtering)),
    };
}

public sealed class TextureSampler : IDisposable
{
    private readonly Bitmap bitmap;
    private readonly int[] pixels;
    private readonly int width;
    private readonly int height;

    public TextureSampler(Bitmap source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Width <= 0 || source.Height <= 0)
            throw new ArgumentException("Текстура должна иметь положительный размер.", nameof(source));

        width = source.Width;
        height = source.Height;
        bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);

        using (Graphics graphics = Graphics.FromImage(bitmap))
            graphics.DrawImageUnscaled(source, 0, 0);

        pixels = new int[checked(width * height)];
        BitmapData data = bitmap.LockBits(new Rectangle(0, 0, width, height),
            ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
        }
        finally
        {
            bitmap.UnlockBits(data);
        }
    }

    public int Width => width;

    public int Height => height;

    public Color Sample(double u, double v, TextureFiltering filtering)
    {
        if (!double.IsFinite(u))
            u = 0;
        if (!double.IsFinite(v))
            v = 0;

        u = Math.Clamp(u, 0.0, 1.0);
        v = Math.Clamp(v, 0.0, 1.0);

        double x = u * (width - 1);
        double y = (1.0 - v) * (height - 1);

        if (filtering == TextureFiltering.Nearest)
            return Pixel((int)Math.Round(x), (int)Math.Round(y));

        int x0 = (int)Math.Floor(x);
        int y0 = (int)Math.Floor(y);
        int x1 = Math.Min(x0 + 1, width - 1);
        int y1 = Math.Min(y0 + 1, height - 1);
        double fx = x - x0;
        double fy = y - y0;

        Color c00 = Pixel(x0, y0);
        Color c10 = Pixel(x1, y0);
        Color c01 = Pixel(x0, y1);
        Color c11 = Pixel(x1, y1);

        int r = (int)Math.Round(
            (c00.R * (1 - fx) + c10.R * fx) * (1 - fy) +
            (c01.R * (1 - fx) + c11.R * fx) * fy);
        int g = (int)Math.Round(
            (c00.G * (1 - fx) + c10.G * fx) * (1 - fy) +
            (c01.G * (1 - fx) + c11.G * fx) * fy);
        int b = (int)Math.Round(
            (c00.B * (1 - fx) + c10.B * fx) * (1 - fy) +
            (c01.B * (1 - fx) + c11.B * fx) * fy);

        return Color.FromArgb(
            Math.Clamp(r, 0, 255),
            Math.Clamp(g, 0, 255),
            Math.Clamp(b, 0, 255));
    }

    private Color Pixel(int x, int y)
    {
        x = Math.Clamp(x, 0, width - 1);
        y = Math.Clamp(y, 0, height - 1);
        int argb = pixels[y * width + x];
        return Color.FromArgb(
            255,
            (argb >> 16) & 0xFF,
            (argb >> 8) & 0xFF,
            argb & 0xFF);
    }

    public void Dispose() => bitmap.Dispose();
}
