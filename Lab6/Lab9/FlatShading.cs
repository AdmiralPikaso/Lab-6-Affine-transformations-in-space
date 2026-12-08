using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Lab6.Advanced;
using Lab6.Geometry;
using Lab6.Lab8;
using Lab6.Rendering;

namespace Lab6.Lab9;

/// <summary>
/// Плоское (пофасеточное) освещение по модели Ламберта с честным z-буфером.
/// Алгоритм художника (сортировка граней по глубине) для невыпуклых тел
/// (например, тора) неверен: грани внутренней и внешней части трубы
/// перекрываются, и при повороте они рисуются в неправильном порядке.
/// Z-буфер решает перекрытие попиксельно, поэтому картинка не «ломается».
/// </summary>
public static class FlatShading
{
    public static Bitmap Render(Scene scene, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

        var pixels = new int[checked(width * height)];
        var depths = new double[pixels.Length];
        Array.Fill(pixels, Color.White.ToArgb());
        Array.Fill(depths, double.NegativeInfinity);

        Polyhedron model = scene.Model;
        Matrix4 projection = scene.Projection.GetMatrix();
        ViewInfo view = ViewInfo.FromProjection(scene.Projection);
        bool perspective = view.IsPerspective;
        var perspectiveProjection = scene.Projection as PerspectiveProjection;
        Point3D viewDirection = view.Direction;
        Point3D eye = view.Eye;
        Point3D center = model.Center();
        double scale = SceneRenderer.PixelsPerUnit(new Rectangle(0, 0, width, height));

        foreach (Face face in model.Faces)
        {
            bool visible = perspective
                ? FaceCulling.IsFrontFacingFromPoint(face, model.Vertices, center, eye)
                : FaceCulling.IsFrontFacing(face, model.Vertices, center, viewDirection);
            if (!visible)
                continue;

            Point3D normal = face.NormalOutward(model.Vertices, center);
            int shade = FlatLighting
                .Shade(scene.ObjectColor, normal, face.Center(model.Vertices), scene.LightPosition)
                .ToArgb();

            Point3D[] polygon = face.Indices.Select(index => model.Vertices[index]).ToArray();
            if (perspectiveProjection != null)
                polygon = ClipNearPlane(polygon, perspectiveProjection.Distance * (1 - 1e-6));
            if (polygon.Length < 3)
                continue;

            var projected = new Point3D[polygon.Length];
            bool valid = true;
            for (int i = 0; i < polygon.Length; i++)
            {
                Point3D point = projection.Transform(polygon[i]);
                double depth = perspective ? point.Z : Point3D.Dot(polygon[i], viewDirection);
                projected[i] = new Point3D(width / 2.0 + point.X * scale,
                    height / 2.0 - point.Y * scale, depth);
                if (!projected[i].IsFinite)
                {
                    valid = false;
                    break;
                }
            }

            if (valid)
                FillFace(projected, shade, width, height, pixels, depths);
        }

        var image = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        BitmapData data = image.LockBits(new Rectangle(0, 0, width, height),
            ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        try
        {
            Marshal.Copy(pixels, 0, data.Scan0, pixels.Length);
        }
        finally
        {
            image.UnlockBits(data);
        }
        return image;
    }

    private static void FillFace(Point3D[] polygon, int color, int width, int height,
        int[] pixels, double[] depths)
    {
        int top = (int)Math.Clamp(Math.Ceiling(polygon.Min(point => point.Y) - 0.5), 0, height);
        int bottom = (int)Math.Clamp(Math.Ceiling(polygon.Max(point => point.Y) - 0.5), 0, height);
        var intersections = new List<(double X, double Z)>();

        for (int y = top; y < bottom; y++)
        {
            double scanY = y + 0.5;
            intersections.Clear();
            for (int i = 0; i < polygon.Length; i++)
            {
                Point3D a = polygon[i];
                Point3D b = polygon[(i + 1) % polygon.Length];
                if ((a.Y <= scanY && b.Y > scanY) || (b.Y <= scanY && a.Y > scanY))
                {
                    double t = (scanY - a.Y) / (b.Y - a.Y);
                    intersections.Add((a.X + t * (b.X - a.X), a.Z + t * (b.Z - a.Z)));
                }
            }

            intersections.Sort((a, b) => a.X.CompareTo(b.X));
            for (int i = 0; i + 1 < intersections.Count; i += 2)
            {
                var left = intersections[i];
                var right = intersections[i + 1];
                if (right.X <= left.X)
                    continue;
                int start = (int)Math.Clamp(Math.Ceiling(left.X - 0.5), 0, width);
                int end = (int)Math.Clamp(Math.Ceiling(right.X - 0.5), 0, width);
                for (int x = start; x < end; x++)
                {
                    double t = (x + 0.5 - left.X) / (right.X - left.X);
                    double z = left.Z + t * (right.Z - left.Z);
                    int index = y * width + x;
                    if (z > depths[index])
                    {
                        depths[index] = z;
                        pixels[index] = color;
                    }
                }
            }
        }
    }

    private static Point3D[] ClipNearPlane(Point3D[] polygon, double limit)
    {
        var clipped = new List<Point3D>();
        Point3D previous = polygon[^1];
        foreach (Point3D current in polygon)
        {
            bool inside = current.Z <= limit;
            if (inside != (previous.Z <= limit))
            {
                double t = (limit - previous.Z) / (current.Z - previous.Z);
                clipped.Add(previous * (1 - t) + current * t);
            }
            if (inside)
                clipped.Add(current);
            previous = current;
        }
        return clipped.ToArray();
    }
}
