using System.Drawing;
using Lab6.Geometry;

namespace Lab6.Lab8;

/// <summary>
/// Простое диффузное затенение граней: цвет зависит от угла между внешней
/// нормалью и направлением света. Используется и при отсечении граней,
/// и при z-буфере.
/// </summary>
public static class FaceShading
{
    private static readonly Point3D LightDirection = new Point3D(-0.4, 0.55, 0.75).Normalized();

    public static Color Shade(Color baseColor, Point3D normal)
    {
        double diffuse = Math.Max(0, Point3D.Dot(normal.Normalized(), LightDirection));
        double k = 0.32 + 0.68 * diffuse;
        return Color.FromArgb(
            Clamp(baseColor.R * k),
            Clamp(baseColor.G * k),
            Clamp(baseColor.B * k));
    }

    private static int Clamp(double value) =>
        (int)Math.Clamp(Math.Round(value), 0, 255);
}
