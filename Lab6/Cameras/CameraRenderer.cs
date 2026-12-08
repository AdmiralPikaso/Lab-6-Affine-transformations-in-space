using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Lab6.Geometry;
using Lab6.Lab9;

namespace Lab6.Cameras;

public static class CameraRenderer
{
    private static readonly Color BackgroundColor = Color.White;

    public static double LastAspectRatio { get; private set; } = 16.0 / 9.0;

    public static Bitmap Render(Scene scene, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

        Camera camera = scene.SceneCamera;
        double aspect = width / (double)height;
        LastAspectRatio = aspect;
        scene.CameraAspectRatio = aspect;

        var pixels = new int[checked(width * height)];
        var inverseDepths = new double[pixels.Length];

        Array.Fill(inverseDepths, -1.0);
        Array.Fill(pixels, BackgroundColor.ToArgb());

        Matrix4 view = camera.GetViewMatrix();
        Matrix4 projection = camera.GetProjectionMatrix(aspect);
        Point3D eye = camera.Position;
        double nearPlane = camera.NearPlane;
        Polyhedron model = scene.Model;

        foreach (Face face in model.Faces)
        {

            Point3D normal = face.Normal(model.Vertices);
            Point3D faceCenter = face.Center(model.Vertices);

            if (Point3D.Dot(normal, eye - faceCenter) <= 1e-9)
                continue;

            var eyeSpace = new Point3D[face.Count];
            bool anyInFront = false;
            for (int k = 0; k < face.Count; k++)
            {
                Point3D world = model.Vertices[face.Indices[k]];
                eyeSpace[k] = view.Transform(world);
                if (!eyeSpace[k].IsFinite)
                {
                    anyInFront = false;
                    break;
                }
                if (eyeSpace[k].Z > nearPlane)
                    anyInFront = true;
            }

            if (!anyInFront)
                continue;

            var clipped = ClipNear(eyeSpace, nearPlane);
            if (clipped.Count < 3)
                continue;

            var polygon = new ScreenPoint[clipped.Count];
            bool visible = true;
            for (int k = 0; k < clipped.Count; k++)
            {
                Point3D ndc = projection.Transform(clipped[k]);
                if (!ndc.IsFinite)
                {
                    visible = false;
                    break;
                }

                polygon[k] = new ScreenPoint(
                    (ndc.X + 1.0) * 0.5 * width,
                    (1.0 - ndc.Y) * 0.5 * height,
                    1.0 / clipped[k].Z);
            }

            if (!visible)
                continue;

            Color color = FlatLighting.Shade(scene.ObjectColor, normal, faceCenter, scene.LightPosition);
            FillPolygon(polygon, color.ToArgb(), width, height, pixels, inverseDepths);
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

    private static List<Point3D> ClipNear(Point3D[] vertices, double nearPlane)
    {
        var result = new List<Point3D>();
        int count = vertices.Length;

        for (int i = 0; i < count; i++)
        {
            Point3D current = vertices[i];
            Point3D next = vertices[(i + 1) % count];

            bool currentInside = current.Z >= nearPlane;
            bool nextInside = next.Z >= nearPlane;

            if (currentInside)
                result.Add(current);

            if (currentInside != nextInside)
            {
                double t = (nearPlane - current.Z) / (next.Z - current.Z);
                if (!double.IsFinite(t))
                    continue;

                double x = current.X + t * (next.X - current.X);
                double y = current.Y + t * (next.Y - current.Y);
                result.Add(new Point3D(x, y, nearPlane));
            }
        }

        return result;
    }

    private static void FillPolygon(ScreenPoint[] polygon, int color, int width, int height,
        int[] pixels, double[] inverseDepths)
    {
        if (polygon.Length < 3)
            return;

        int top = (int)Math.Clamp(Math.Ceiling(polygon.Min(point => point.Y) - 0.5), 0, height);
        int bottom = (int)Math.Clamp(Math.Ceiling(polygon.Max(point => point.Y) - 0.5), 0, height);
        var intersections = new List<(double X, double InverseDepth)>();

        for (int y = top; y < bottom; y++)
        {
            double scanY = y + 0.5;
            intersections.Clear();

            for (int i = 0; i < polygon.Length; i++)
            {
                ScreenPoint a = polygon[i];
                ScreenPoint b = polygon[(i + 1) % polygon.Length];
                if ((a.Y <= scanY && b.Y > scanY) || (b.Y <= scanY && a.Y > scanY))
                {
                    double t = (scanY - a.Y) / (b.Y - a.Y);
                    intersections.Add((
                        a.X + t * (b.X - a.X),
                        a.InverseDepth + t * (b.InverseDepth - a.InverseDepth)));
                }
            }

            intersections.Sort((a, b) => a.X.CompareTo(b.X));

            for (int i = 0; i + 1 < intersections.Count; i += 2)
            {
                var left = intersections[i];
                var right = intersections[i + 1];
                double span = right.X - left.X;
                if (span <= 1e-9)
                    continue;

                int start = (int)Math.Clamp(Math.Ceiling(left.X - 0.5), 0, width);
                int end = (int)Math.Clamp(Math.Ceiling(right.X - 0.5), 0, width);

                for (int x = start; x < end; x++)
                {
                    double t = (x + 0.5 - left.X) / span;
                    double inverseDepth = left.InverseDepth + t * (right.InverseDepth - left.InverseDepth);
                    int index = y * width + x;

                    if (inverseDepth <= inverseDepths[index])
                        continue;

                    inverseDepths[index] = inverseDepth;
                    pixels[index] = color;
                }
            }
        }
    }

    private readonly struct ScreenPoint
    {
        public ScreenPoint(double x, double y, double inverseDepth)
        {
            X = x;
            Y = y;
            InverseDepth = inverseDepth;
        }

        public double X { get; }
        public double Y { get; }
        public double InverseDepth { get; }
    }
}