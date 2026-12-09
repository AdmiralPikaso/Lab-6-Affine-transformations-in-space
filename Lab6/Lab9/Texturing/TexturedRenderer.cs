using Lab6.Geometry;
using Lab6.Lab8;
using Lab6.Rendering;
using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Runtime.InteropServices;

namespace Lab6.Lab9.Texturing;

public static class TexturedRenderer
{
    private const double WClipEpsilon = 1e-9;

    public static Bitmap Render(Scene scene, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

        var pixels = new int[checked(width * height)];
        var depths = new double[pixels.Length];
        Array.Fill(pixels, Color.White.ToArgb());
        Array.Fill(depths, double.NegativeInfinity);

        using var sampler = new TextureSampler(scene.Texture);
        Matrix4 projection = scene.Projection.GetMatrix();
        ViewInfo view = ViewInfo.FromProjection(scene.Projection);
        bool perspective = view.IsPerspective;
        Point3D eye = view.Eye;

        Polyhedron model = scene.Model;
        Point3D objectCenter = model.Center();
        double scale = SceneRenderer.PixelsPerUnit(new Rectangle(0, 0, width, height));
        double centerX = width / 2.0;
        double centerY = height / 2.0;

        foreach (Face face in model.Faces)
        {
            if (!face.HasTextureCoordinates)
                TextureMapper.AssignFaceTextureCoordinates(face, model.Vertices);

            bool frontFacing = perspective
                ? FaceCulling.IsFrontFacingFromPoint(face, model.Vertices, objectCenter, eye)
                : FaceCulling.IsFrontFacing(face, model.Vertices, objectCenter, view.Direction);
            if (!frontFacing)
                continue;

            var polygon = new List<Corner>(face.Count);
            for (int k = 0; k < face.Count; k++)
            {
                polygon.Add(new Corner(
                    model.Vertices[face.Indices[k]],
                    face.TextureCoordinates[k]));
            }

            if (perspective)
                polygon = ClipByPositiveW(polygon, projection);
            if (polygon.Count < 3)
                continue;

            var screen = new ScreenSample[polygon.Count];
            bool visible = true;

            for (int k = 0; k < polygon.Count; k++)
            {
                Corner corner = polygon[k];
                double w = perspective ? HomogeneousW(corner.Position, projection) : 1.0;
                if (!double.IsFinite(w) || w <= WClipEpsilon)
                {
                    visible = false;
                    break;
                }

                Point3D projected = projection.Transform(corner.Position);
                if (!projected.IsFinite)
                {
                    visible = false;
                    break;
                }

                double inverseW = 1.0 / w;
                double depth = perspective
                    ? inverseW
                    : Point3D.Dot(corner.Position, view.Direction);

                screen[k] = new ScreenSample(
                    centerX + projected.X * scale,
                    centerY - projected.Y * scale,
                    corner.Texture.X * inverseW,
                    corner.Texture.Y * inverseW,
                    inverseW,
                    depth);
            }

            if (visible)
                FillPolygon(screen, sampler, scene.TextureFiltering, width, height, pixels, depths);
        }

        return ToBitmap(pixels, width, height);
    }

    private static List<Corner> ClipByPositiveW(List<Corner> polygon, Matrix4 projection)
    {
        var result = new List<Corner>(polygon.Count + 1);
        Corner previous = polygon[^1];
        double previousW = HomogeneousW(previous.Position, projection);
        bool previousInside = previousW > WClipEpsilon;

        foreach (Corner current in polygon)
        {
            double currentW = HomogeneousW(current.Position, projection);
            bool currentInside = currentW > WClipEpsilon;

            if (previousInside != currentInside)
            {
                double t = (WClipEpsilon - previousW) / (currentW - previousW);
                result.Add(Corner.Lerp(previous, current, t));
            }

            if (currentInside)
                result.Add(current);

            previous = current;
            previousW = currentW;
            previousInside = currentInside;
        }

        return result;
    }

    private static void FillPolygon(ScreenSample[] polygon, TextureSampler sampler,
        TextureFiltering filtering, int width, int height, int[] pixels, double[] depths)
    {
        int top = (int)Math.Clamp(Math.Ceiling(polygon.Min(point => point.Y) - 0.5), 0, height);
        int bottom = (int)Math.Clamp(Math.Ceiling(polygon.Max(point => point.Y) - 0.5), 0, height);
        var intersections = new List<ScreenSample>(polygon.Length);

        for (int y = top; y < bottom; y++)
        {
            double scanY = y + 0.5;
            intersections.Clear();

            for (int i = 0; i < polygon.Length; i++)
            {
                ScreenSample a = polygon[i];
                ScreenSample b = polygon[(i + 1) % polygon.Length];
                if ((a.Y <= scanY && b.Y > scanY) || (b.Y <= scanY && a.Y > scanY))
                    intersections.Add(ScreenSample.Lerp(a, b, (scanY - a.Y) / (b.Y - a.Y)));
            }

            intersections.Sort((a, b) => a.X.CompareTo(b.X));

            for (int i = 0; i + 1 < intersections.Count; i += 2)
            {
                ScreenSample left = intersections[i];
                ScreenSample right = intersections[i + 1];
                double span = right.X - left.X;
                if (span <= 1e-9)
                    continue;

                int start = (int)Math.Clamp(Math.Ceiling(left.X - 0.5), 0, width);
                int end = (int)Math.Clamp(Math.Ceiling(right.X - 0.5), 0, width);

                for (int x = start; x < end; x++)
                {
                    double t = (x + 0.5 - left.X) / span;
                    double inverseW = left.InverseW + t * (right.InverseW - left.InverseW);
                    if (inverseW <= 1e-12)
                        continue;

                    double u = (left.UOverW + t * (right.UOverW - left.UOverW)) / inverseW;
                    double v = (left.VOverW + t * (right.VOverW - left.VOverW)) / inverseW;
                    double depth = left.Depth + t * (right.Depth - left.Depth);
                    int index = y * width + x;

                    if (depth <= depths[index])
                        continue;

                    depths[index] = depth;
                    pixels[index] = sampler.Sample(u, v, filtering).ToArgb();
                }
            }
        }
    }

    private static double HomogeneousW(Point3D point, Matrix4 matrix) =>
        point.X * matrix[0, 3] +
        point.Y * matrix[1, 3] +
        point.Z * matrix[2, 3] +
        matrix[3, 3];

    private static Bitmap ToBitmap(int[] pixels, int width, int height)
    {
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

    private readonly struct Corner
    {
        public Corner(Point3D position, Point2D texture)
        {
            Position = position;
            Texture = texture;
        }

        public Point3D Position { get; }

        public Point2D Texture { get; }

        public static Corner Lerp(Corner a, Corner b, double t) =>
            new(a.Position + (b.Position - a.Position) * t,
                Point2D.Lerp(a.Texture, b.Texture, t));
    }

    private readonly struct ScreenSample
    {
        public ScreenSample(double x, double y, double uOverW, double vOverW,
            double inverseW, double depth)
        {
            X = x;
            Y = y;
            UOverW = uOverW;
            VOverW = vOverW;
            InverseW = inverseW;
            Depth = depth;
        }

        public double X { get; }

        public double Y { get; }

        public double UOverW { get; }

        public double VOverW { get; }

        public double InverseW { get; }

        public double Depth { get; }

        public static ScreenSample Lerp(ScreenSample a, ScreenSample b, double t) =>
            new(a.X + (b.X - a.X) * t,
                a.Y + (b.Y - a.Y) * t,
                a.UOverW + (b.UOverW - a.UOverW) * t,
                a.VOverW + (b.VOverW - a.VOverW) * t,
                a.InverseW + (b.InverseW - a.InverseW) * t,
                a.Depth + (b.Depth - a.Depth) * t);
    }
}
