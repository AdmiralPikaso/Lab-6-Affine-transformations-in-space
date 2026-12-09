using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace Lab6.Lab9.Texturing;

public enum TexturePattern
{
    Checkerboard,
    ColoredGrid,
    Gradient,
}

public static class TextureGenerator
{
    public const int DefaultSize = 256;

    public static string DisplayName(this TexturePattern pattern) => pattern switch
    {
        TexturePattern.Checkerboard => "Шахматная",
        TexturePattern.ColoredGrid => "Цветная сетка",
        TexturePattern.Gradient => "Градиент",
        _ => throw new ArgumentOutOfRangeException(nameof(pattern)),
    };

    public static Bitmap Create(TexturePattern pattern, int size = DefaultSize)
    {
        if (size < 8)
            throw new ArgumentOutOfRangeException(nameof(size), "Размер текстуры должен быть не меньше 8 пикселей.");

        var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using Graphics graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;

        switch (pattern)
        {
            case TexturePattern.Checkerboard:
                DrawCheckerboard(graphics, size);
                break;
            case TexturePattern.ColoredGrid:
                DrawColoredGrid(graphics, size);
                break;
            case TexturePattern.Gradient:
                DrawGradient(graphics, size);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(pattern));
        }

        return bitmap;
    }

    private static void DrawCheckerboard(Graphics graphics, int size)
    {
        const int cells = 8;
        int cell = Math.Max(1, size / cells);
        Color light = Color.FromArgb(246, 248, 252);
        Color dark = Color.FromArgb(70, 130, 190);

        for (int row = 0; row < cells; row++)
        {
            for (int column = 0; column < cells; column++)
            {
                using var brush = new SolidBrush((row + column) % 2 == 0 ? light : dark);
                graphics.FillRectangle(brush, column * cell, row * cell, cell, cell);
            }
        }

        using (var grid = new Pen(Color.FromArgb(80, 255, 255, 255), 1f))
        {
            for (int i = 1; i < cells; i++)
            {
                graphics.DrawLine(grid, i * cell, 0, i * cell, size);
                graphics.DrawLine(grid, 0, i * cell, size, i * cell);
            }
        }

        using (var marker = new SolidBrush(Color.FromArgb(235, 90, 50)))
        {
            float radius = size * 0.075f;
            graphics.FillEllipse(marker, size * 0.105f - radius, size * 0.105f - radius,
                radius * 2, radius * 2);
        }

        using var border = new Pen(Color.FromArgb(225, 140, 45), Math.Max(3f, size / 48f));
        float inset = Math.Max(2f, size / 96f);
        graphics.DrawRectangle(border, inset, inset, size - 2 * inset, size - 2 * inset);
    }

    private static void DrawColoredGrid(Graphics graphics, int size)
    {
        const int cells = 4;
        int cell = Math.Max(1, size / cells);
        Color[] palette =
        {
            Color.FromArgb(225, 85, 85),
            Color.FromArgb(240, 175, 55),
            Color.FromArgb(235, 220, 70),
            Color.FromArgb(80, 185, 110),
            Color.FromArgb(65, 175, 215),
            Color.FromArgb(65, 110, 205),
            Color.FromArgb(145, 95, 205),
            Color.FromArgb(225, 90, 165),
        };

        for (int row = 0; row < cells; row++)
        {
            for (int column = 0; column < cells; column++)
            {
                using var brush = new SolidBrush(palette[(row * cells + column) % palette.Length]);
                graphics.FillRectangle(brush, column * cell, row * cell, cell, cell);
            }
        }

        using var grid = new Pen(Color.FromArgb(230, 255, 255, 255), Math.Max(1f, size / 128f));
        for (int i = 1; i < cells; i++)
        {
            graphics.DrawLine(grid, i * cell, 0, i * cell, size);
            graphics.DrawLine(grid, 0, i * cell, size, i * cell);
        }

        using var border = new Pen(Color.FromArgb(220, 40, 40, 50), Math.Max(3f, size / 64f));
        graphics.DrawRectangle(border, 0, 0, size - 1, size - 1);
    }

    private static void DrawGradient(Graphics graphics, int size)
    {
        var bounds = new Rectangle(0, 0, size, size);
        using (var gradient = new LinearGradientBrush(bounds,
                   Color.FromArgb(42, 82, 175),
                   Color.FromArgb(245, 180, 55),
                   35f))
        {
            graphics.FillRectangle(gradient, bounds);
        }

        using (var stripe = new Pen(Color.FromArgb(90, 255, 255, 255), Math.Max(1f, size / 128f)))
        {
            for (int i = 1; i < 8; i++)
            {
                int x = size * i / 8;
                graphics.DrawLine(stripe, x, 0, x, size);
                graphics.DrawLine(stripe, 0, x, size, x);
            }
        }

        using var border = new Pen(Color.FromArgb(220, 255, 255, 255), Math.Max(3f, size / 64f));
        graphics.DrawRectangle(border, 0, 0, size - 1, size - 1);
    }
}
