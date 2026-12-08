using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Lab6.Advanced;
using Lab6.Geometry;
using Lab6.Lab8;
using Lab6.Rendering;

namespace Lab6.Lab9;

public static class SmoothShading
{
    private readonly record struct Sample(Point3D Screen, Point3D Position,
        Point3D Normal, Point3D Color, double Weight);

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
        Point3D[] normals = VertexNormals.Compute(model);
        Matrix4 projection = scene.Projection.GetMatrix();
        var perspective = scene.Projection as PerspectiveProjection;
        Point3D viewDirection = Point3D.Cross(
            new Point3D(projection[0, 0], projection[1, 0], projection[2, 0]),
            new Point3D(projection[0, 1], projection[1, 1], projection[2, 1])).Normalized();
        Point3D eye = new Point3D(0, 0, perspective?.Distance ?? 0);
        Point3D center = model.Center();
        double scale = SceneRenderer.PixelsPerUnit(new Rectangle(0, 0, width, height));

        Sample[] vertices = model.Vertices.Select((point, index) =>
        {
            Color color = FlatLighting.Shade(scene.ObjectColor, normals[index], point, scene.LightPosition);
            return new Sample(point, point, normals[index], new Point3D(color.R, color.G, color.B), 1);
        }).ToArray();

        foreach (Face face in model.Faces)
        {
            bool visible = perspective == null
                ? FaceCulling.IsFrontFacing(face, model.Vertices, center, viewDirection)
                : FaceCulling.IsFrontFacingFromPoint(face, model.Vertices, center, eye);
            if (!visible)
                continue;

            var polygon = face.Indices.Select(index => vertices[index]).ToList();
            if (perspective != null)
                polygon = ClipNearPlane(polygon, perspective.Distance * (1 - 1e-6));
            if (polygon.Count < 3)
                continue;

            Sample[] projected = polygon.Select(vertex =>
            {
                Point3D point = projection.Transform(vertex.Position);
                double weight = perspective == null ? 1 : 1 / (1 - vertex.Position.Z / perspective.Distance);
                double depth = perspective == null ? Point3D.Dot(vertex.Position, viewDirection) : point.Z;
                return new Sample(new Point3D(width / 2.0 + point.X * scale,
                    height / 2.0 - point.Y * scale, depth), vertex.Position * weight,
                    vertex.Normal * weight, vertex.Color * weight, weight);
            }).ToArray();
            if (projected.All(vertex => vertex.Screen.IsFinite))
                FillFace(projected, scene, width, height, pixels, depths);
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

    private static void FillFace(Sample[] polygon, Scene scene, int width, int height,
        int[] pixels, double[] depths)
    {
        int top = (int)Math.Clamp(Math.Ceiling(polygon.Min(vertex => vertex.Screen.Y) - 0.5), 0, height);
        int bottom = (int)Math.Clamp(Math.Ceiling(polygon.Max(vertex => vertex.Screen.Y) - 0.5), 0, height);
        var intersections = new List<Sample>();
        for (int y = top; y < bottom; y++)
        {
            double scanY = y + 0.5;
            intersections.Clear();
            for (int i = 0; i < polygon.Length; i++)
            {
                Sample a = polygon[i];
                Sample b = polygon[(i + 1) % polygon.Length];
                if ((a.Screen.Y <= scanY && b.Screen.Y > scanY) || (b.Screen.Y <= scanY && a.Screen.Y > scanY))
                    intersections.Add(Interpolate(a, b, (scanY - a.Screen.Y) / (b.Screen.Y - a.Screen.Y)));
            }

            intersections.Sort((a, b) => a.Screen.X.CompareTo(b.Screen.X));
            for (int i = 0; i + 1 < intersections.Count; i += 2)
            {
                Sample left = intersections[i];
                Sample right = intersections[i + 1];
                double span = right.Screen.X - left.Screen.X;
                if (span <= 0)
                    continue;
                int start = (int)Math.Clamp(Math.Ceiling(left.Screen.X - 0.5), 0, width);
                int end = (int)Math.Clamp(Math.Ceiling(right.Screen.X - 0.5), 0, width);
                for (int x = start; x < end; x++)
                {
                    double t = (x + 0.5 - left.Screen.X) / span;
                    double z = left.Screen.Z + t * (right.Screen.Z - left.Screen.Z);
                    int index = y * width + x;
                    if (z <= depths[index])
                        continue;

                    double weight = left.Weight + t * (right.Weight - left.Weight);
                    Color color;
                    if (scene.RenderMode == RenderMode.Gouraud)
                        color = ToColor(Lerp(left.Color, right.Color, t) / weight);
                    else
                    {
                        Point3D normal = Lerp(left.Normal, right.Normal, t).Normalized();
                        Point3D position = Lerp(left.Position, right.Position, t) / weight;
                        color = ToonColor(scene.ObjectColor, normal, position, scene.LightPosition);
                    }
                    depths[index] = z;
                    pixels[index] = color.ToArgb();
                }
            }
        }
    }

    public static Color ToonColor(Color color, Point3D normal, Point3D point, Point3D light)
    {
        double diffuse = Math.Max(0, Point3D.Dot(normal.Normalized(), (light - point).Normalized()));
        double intensity = diffuse switch { > 0.8 => 1, > 0.5 => 0.7, > 0.2 => 0.4, _ => 0.2 };
        return ToColor(new Point3D(color.R * intensity, color.G * intensity, color.B * intensity));
    }

    private static List<Sample> ClipNearPlane(List<Sample> polygon, double limit)
    {
        var clipped = new List<Sample>();
        Sample previous = polygon[^1];
        foreach (Sample current in polygon)
        {
            bool inside = current.Position.Z <= limit;
            if (inside != (previous.Position.Z <= limit))
                clipped.Add(Interpolate(previous, current,
                    (limit - previous.Position.Z) / (current.Position.Z - previous.Position.Z)));
            if (inside)
                clipped.Add(current);
            previous = current;
        }
        return clipped;
    }

    private static Point3D Lerp(Point3D a, Point3D b, double t) => a * (1 - t) + b * t;

    private static Sample Interpolate(Sample a, Sample b, double t) =>
        new Sample(Lerp(a.Screen, b.Screen, t), Lerp(a.Position, b.Position, t),
            Lerp(a.Normal, b.Normal, t), Lerp(a.Color, b.Color, t), a.Weight + t * (b.Weight - a.Weight));

    private static Color ToColor(Point3D color) => Color.FromArgb(
        (int)Math.Clamp(Math.Round(color.X), 0, 255),
        (int)Math.Clamp(Math.Round(color.Y), 0, 255),
        (int)Math.Clamp(Math.Round(color.Z), 0, 255));
}
