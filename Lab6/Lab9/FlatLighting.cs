using System.Drawing;
using Lab6.Geometry;

namespace Lab6.Lab9;

/// <summary>
/// Базовая модель освещения пункта 1: диффузное отражение Ламберта
/// по нормали грани. Это видимый результат инфраструктуры освещения:
/// источник света, цвет объекта и нормали. Интерполяция цвета (Гуро)
/// и нормалей (Фонг/туншейдинг) — отдельные пункты 1.1 и 1.2.
/// </summary>
public static class FlatLighting
{
    /// <summary>Доля фонового света, чтобы теневые грани не были чёрными.</summary>
    public const double Ambient = 0.25;

    public static Color Shade(Color objectColor, Point3D normal, Point3D point, Point3D lightPosition)
    {
        double intensity = Intensity(normal, point, lightPosition);
        return Color.FromArgb(
            Scale(objectColor.R, intensity),
            Scale(objectColor.G, intensity),
            Scale(objectColor.B, intensity));
    }

    /// <summary>Коэффициент освещённости: ambient + diffuse·max(0, N·L).</summary>
    public static double Intensity(Point3D normal, Point3D point, Point3D lightPosition)
    {
        Point3D toLight = lightPosition - point;
        double diffuse = toLight.Length < 1e-9
            ? 0
            : Math.Max(0, Point3D.Dot(normal.Normalized(), toLight.Normalized()));
        return Ambient + (1 - Ambient) * diffuse;
    }

    private static int Scale(int channel, double intensity) =>
        (int)Math.Clamp(Math.Round(channel * intensity), 0, 255);
}
