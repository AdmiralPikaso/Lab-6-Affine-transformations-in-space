using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Lab6.Geometry;
using Lab6.Rendering;
using Lab6.Transformations;

namespace Lab6.Lab8;

public static class ZBuffer
{
    public static Bitmap Render(Polyhedron model, int width, int height, bool demo = false)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

        var pixels = new int[checked(width * height)];
        var depths = new double[pixels.Length];
        Array.Fill(pixels, Color.White.ToArgb());
        Array.Fill(depths, double.NegativeInfinity);

        Matrix4 view = AffineTransformations.Rotation(CoordinateAxis.X, 30)
                     * AffineTransformations.Rotation(CoordinateAxis.Y, 45);
        double scale = SceneRenderer.PixelsPerUnit(new Rectangle(0, 0, width, height));

        DrawModel(model, Color.FromArgb(72, 128, 200));
        if (demo)
        {
            Polyhedron first = PolyhedronFactory.Hexahedron();
            first.Apply(AffineTransformations.Translation(0.65, -0.25, 0.7));
            DrawModel(first, Color.FromArgb(210, 105, 65));

            Polyhedron second = PolyhedronFactory.Hexahedron();
            second.Apply(AffineTransformations.Translation(-0.65, 0.25, -0.7));
            DrawModel(second, Color.FromArgb(75, 165, 95));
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

        void DrawModel(Polyhedron polyhedron, Color color)
        {
            Point3D[] projected = polyhedron.Vertices.Select(vertex =>
            {
                Point3D point = view.Transform(vertex);
                return new Point3D(width / 2.0 + point.X * scale,
                    height / 2.0 - point.Y * scale, point.Z);
            }).ToArray();

            foreach (Face face in polyhedron.Faces)
            {
                Point3D[] polygon = face.Indices.Select(index => projected[index]).ToArray();
                if (polygon.Any(point => !point.IsFinite))
                    continue;
                int shade = FaceShading.Shade(color, face.Normal(polyhedron.Vertices)).ToArgb();
                FillFace(polygon, shade, width, height, pixels, depths);
            }
        }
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
}

public sealed class ZBufferPanel : UserControl
{
    private readonly Scene scene;
    private readonly CheckBox enabled = new CheckBox { Text = "Включить Z-буфер", AutoSize = true };
    private readonly CheckBox demo = new CheckBox { Text = "Добавить два перекрывающихся куба", AutoSize = true };
    private bool syncing;

    public ZBufferPanel(Scene scene)
    {
        this.scene = scene ?? throw new ArgumentNullException(nameof(scene));
        Name = nameof(ZBufferPanel);
        Size = new Size(270, 95);
        Margin = new Padding(3, 0, 3, 8);
        var group = new GroupBox { Text = "8.2. Z-буфер", Bounds = new Rectangle(0, 0, 263, 90) };
        enabled.Location = new Point(10, 25);
        demo.Location = new Point(10, 55);
        group.Controls.AddRange(new Control[] { enabled, demo });
        Controls.Add(group);

        enabled.CheckedChanged += (_, _) =>
        {
            if (!syncing)
                scene.RenderMode = enabled.Checked ? RenderMode.ZBuffer : RenderMode.Wireframe;
        };
        demo.CheckedChanged += (_, _) =>
        {
            if (!syncing)
                scene.ZBufferDemo = demo.Checked;
        };
        scene.Changed += SceneChanged;
        Disposed += (_, _) => scene.Changed -= SceneChanged;
        SyncFromScene();
    }

    private void SceneChanged(object sender, EventArgs e) => SyncFromScene();

    private void SyncFromScene()
    {
        syncing = true;
        enabled.Checked = scene.RenderMode == RenderMode.ZBuffer;
        demo.Checked = scene.ZBufferDemo;
        syncing = false;
    }
}
