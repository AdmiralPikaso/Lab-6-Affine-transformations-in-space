using System.Drawing.Drawing2D;
using System.Drawing.Text;
using Lab6.Advanced;
using Lab6.Cameras;
using Lab6.Geometry;
using Lab6.Lab8;
using Lab6.Lab9;
using Lab6.Lab9.Texturing;

namespace Lab6.Rendering;


public static class SceneRenderer
{

    public const double AxisLength = 2.2;


    private const double UnitsPerMinSide = 5.0;

    private const float MaxScreenCoordinate = 1e6f;

    private static readonly Color BackgroundColor = Color.White;
    private static readonly Color EdgeColor = Color.FromArgb(35, 35, 35);
    private static readonly Color VertexColor = Color.FromArgb(200, 40, 40);
    private static readonly Color HiddenEdgeColor = Color.FromArgb(165, 165, 170);

    private static readonly Color FaceColor = Color.FromArgb(72, 128, 200);

    private static readonly (Point3D Direction, Color Color, string Label)[] Axes =
    {
        (new Point3D(1, 0, 0), Color.FromArgb(215, 45, 45), "X"),
        (new Point3D(0, 1, 0), Color.FromArgb(30, 150, 55), "Y"),
        (new Point3D(0, 0, 1), Color.FromArgb(40, 95, 225), "Z"),
    };


    public static double PixelsPerUnit(Rectangle area) => Math.Min(area.Width, area.Height) / UnitsPerMinSide;

    public static void Draw(Graphics g, Rectangle area, Scene scene)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.Clear(BackgroundColor);
        if (area.Width <= 0 || area.Height <= 0)
            return;

        switch (scene.RenderMode)
        {
            case RenderMode.Wireframe:
                DrawWireframe(g, area, scene);
                break;
            case RenderMode.BackFaceCulling:
                DrawWithFaceCulling(g, area, scene);
                break;
            case RenderMode.Lighting:
            case RenderMode.Gouraud:
            case RenderMode.PhongToon:
                DrawWithLighting(g, area, scene);
                break;
            case RenderMode.ZBuffer:
                using (Bitmap image = ZBuffer.Render(scene.Model, area.Width, area.Height, scene.ZBufferDemo))
                    g.DrawImageUnscaled(image, area.Location);
                break;
            case RenderMode.Camera:
                using (Bitmap image = CameraRenderer.Render(scene, area.Width, area.Height))
                    g.DrawImageUnscaled(image, area.Location);
                break;
            case RenderMode.Textured:
                using (Bitmap image = TexturedRenderer.Render(scene, area.Width, area.Height))
                    g.DrawImageUnscaled(image, area.Location);
                DrawTexturedOutlines(g, area, scene);
                if (scene.ShowAxes)
                    DrawTexturedAxes(g, area, scene);
                break;
            default:
                DrawWireframe(g, area, scene);
                break;
        }

        if (scene.ShowCameraGizmo &&
            scene.RenderMode is not (RenderMode.Camera or RenderMode.ZBuffer or RenderMode.Textured))
        {
            DrawCameraGizmo(g, area, scene);
        }

        using var font = new Font("Segoe UI", 9f);
        using var brush = new SolidBrush(Color.DimGray);
        string mode = scene.RenderMode == RenderMode.Wireframe
            ? scene.Projection.Name
            : $"{scene.RenderMode.DisplayName()}  •  {scene.Projection.Name}";
        if (scene.RenderMode == RenderMode.ZBuffer)
            mode = "Z-буфер  •  Фиксированная параллельная проекция";
        else if (scene.RenderMode == RenderMode.Camera)
            mode = $"Вид с камеры  •  перспектива, поле зрения {scene.SceneCamera.FieldOfViewDegrees:0.#}°";
        g.DrawString($"{scene.Model.Name}  •  {mode}", font, brush, area.Left + 8, area.Bottom - 24);
    }

    private static void DrawCameraGizmo(Graphics g, Rectangle area, Scene scene)
    {
        Camera camera = scene.SceneCamera;
        Matrix4 projection = scene.Projection.GetMatrix();
        double scale = PixelsPerUnit(area);
        double cx = area.Left + area.Width / 2.0;
        double cy = area.Top + area.Height / 2.0;

        PointF? ToScreen(Point3D p)
        {
            Point3D q = projection.Transform(p);
            if (!q.IsFinite)
                return null;
            float x = (float)(cx + q.X * scale);
            float y = (float)(cy - q.Y * scale);
            if (Math.Abs(x) > MaxScreenCoordinate || Math.Abs(y) > MaxScreenCoordinate)
                return null;
            return new PointF(x, y);
        }

        if (ToScreen(camera.Position) is not PointF eye)
            return;

        Point3D center = scene.Model.Center();
        double radius = scene.Model.Vertices.Count == 0
            ? 1.0
            : scene.Model.Vertices.Max(vertex => (vertex - center).Length);
        double depth = Math.Clamp(camera.Distance * 0.35, radius * 0.6, radius * 2.0);
        double aspect = area.Height > 0 ? area.Width / (double)area.Height : 1.0;
        Point3D[] corners = camera.GetFrustumCorners(depth, aspect);

        using var frustumPen = new Pen(Color.FromArgb(150, 120, 80, 190), 1.2f)
        {
            DashStyle = DashStyle.Dash,
        };
        using var bodyPen = new Pen(Color.FromArgb(210, 95, 55, 165), 1.8f);
        using var fill = new SolidBrush(Color.FromArgb(95, 150, 95, 210));

        PointF?[] projectedCorners = corners.Select(ToScreen).ToArray();
        for (int i = 0; i < projectedCorners.Length; i++)
        {
            if (projectedCorners[i] is PointF corner)
                g.DrawLine(frustumPen, eye, corner);
        }

        for (int i = 0; i < projectedCorners.Length; i++)
        {
            if (projectedCorners[i] is PointF a && projectedCorners[(i + 1) % projectedCorners.Length] is PointF b)
                g.DrawLine(frustumPen, a, b);
        }

        Point3D forward = camera.Direction;
        camera.GetBasis(out Point3D right, out Point3D up, out _);
        double body = Math.Max(0.12, radius * 0.18);
        Point3D[] bodyPoints =
        {
            camera.Position - forward * body,
            camera.Position + right * body * 0.8 + up * body * 0.55,
            camera.Position - right * body * 0.8 + up * body * 0.55,
        };

        PointF?[] screenBody = bodyPoints.Select(ToScreen).ToArray();
        if (screenBody.All(point => point != null))
        {
            PointF[] triangle = screenBody.Select(point => point.Value).ToArray();
            g.FillPolygon(fill, triangle);
            g.DrawPolygon(bodyPen, triangle);
        }

        if (ToScreen(camera.Position + forward * body * 1.8) is PointF tip)
        {
            using var arrow = new Pen(Color.FromArgb(210, 95, 55, 165), 1.6f)
            {
                CustomEndCap = new AdjustableArrowCap(3, 4),
            };
            g.DrawLine(arrow, eye, tip);
        }

        using var font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        using var text = new SolidBrush(Color.FromArgb(180, 95, 55, 165));
        g.DrawString("Камера", font, text, eye.X + 9, eye.Y - 18);
    }

    private static void DrawWireframe(Graphics g, Rectangle area, Scene scene)
    {
        Matrix4 projection = scene.Projection.GetMatrix();
        double scale = PixelsPerUnit(area);
        double cx = area.Left + area.Width / 2.0;
        double cy = area.Top + area.Height / 2.0;

        PointF? ToScreen(Point3D p)
        {
            Point3D q = projection.Transform(p);
            if (!q.IsFinite)
                return null;

            float x = (float)(cx + q.X * scale);
            float y = (float)(cy - q.Y * scale);
            if (Math.Abs(x) > MaxScreenCoordinate || Math.Abs(y) > MaxScreenCoordinate)
                return null;
            return new PointF(x, y);
        }

        if (scene.ShowAxes)
            DrawAxisLines(g, ToScreen, scale);

        DrawPolyhedron(g, scene.Model, ToScreen, scene.DashHiddenEdges);

        if (scene.ShowAxes)
            DrawAxisLabels(g, ToScreen, scale);
    }

    private static void DrawTexturedOutlines(Graphics g, Rectangle area, Scene scene)
    {
        Matrix4 projection = scene.Projection.GetMatrix();
        double scale = PixelsPerUnit(area);
        double cx = area.Left + area.Width / 2.0;
        double cy = area.Top + area.Height / 2.0;

        PointF? ToScreen(Point3D p)
        {
            Point3D q = projection.Transform(p);
            if (!q.IsFinite)
                return null;
            float x = (float)(cx + q.X * scale);
            float y = (float)(cy - q.Y * scale);
            if (Math.Abs(x) > MaxScreenCoordinate || Math.Abs(y) > MaxScreenCoordinate)
                return null;
            return new PointF(x, y);
        }

        ViewInfo view = ViewInfo.FromProjection(scene.Projection);
        Polyhedron model = scene.Model;
        Point3D center = model.Center();

        using var outline = new Pen(Color.FromArgb(110, 35, 35, 35), 1.1f)
        {
            LineJoin = LineJoin.Round,
        };

        foreach (Face face in model.Faces)
        {
            bool frontFacing = view.IsPerspective
                ? FaceCulling.IsFrontFacingFromPoint(face, model.Vertices, center, view.Eye)
                : FaceCulling.IsFrontFacing(face, model.Vertices, center, view.Direction);
            if (!frontFacing)
                continue;

            PointF?[] projected = face.Indices.Select(index => ToScreen(model.Vertices[index])).ToArray();
            if (projected.Any(point => point == null))
                continue;

            g.DrawPolygon(outline, projected.Select(point => point.Value).ToArray());
        }
    }

    private static void DrawTexturedAxes(Graphics g, Rectangle area, Scene scene)
    {
        Matrix4 projection = scene.Projection.GetMatrix();
        double scale = PixelsPerUnit(area);
        double cx = area.Left + area.Width / 2.0;
        double cy = area.Top + area.Height / 2.0;

        PointF? ToScreen(Point3D p)
        {
            Point3D q = projection.Transform(p);
            if (!q.IsFinite)
                return null;
            float x = (float)(cx + q.X * scale);
            float y = (float)(cy - q.Y * scale);
            if (Math.Abs(x) > MaxScreenCoordinate || Math.Abs(y) > MaxScreenCoordinate)
                return null;
            return new PointF(x, y);
        }

        DrawAxisLines(g, ToScreen, scale);
        DrawAxisLabels(g, ToScreen, scale);
    }

    private static void DrawWithFaceCulling(Graphics g, Rectangle area, Scene scene)
    {
        Matrix4 projection = scene.Projection.GetMatrix();
        double scale = PixelsPerUnit(area);
        double cx = area.Left + area.Width / 2.0;
        double cy = area.Top + area.Height / 2.0;

        PointF? ToScreen(Point3D p)
        {
            Point3D q = projection.Transform(p);
            if (!q.IsFinite)
                return null;
            float x = (float)(cx + q.X * scale);
            float y = (float)(cy - q.Y * scale);
            if (Math.Abs(x) > MaxScreenCoordinate || Math.Abs(y) > MaxScreenCoordinate)
                return null;
            return new PointF(x, y);
        }

        if (scene.ShowAxes)
            DrawAxisLines(g, ToScreen, scale);

        ViewInfo view = ViewInfo.FromProjection(scene.Projection);
        bool perspective = view.IsPerspective;
        Point3D eye = view.Eye;

        var faces = new List<(Face Face, PointF[] Points, Point3D Normal, double Depth, Color Color)>();
        Polyhedron model = scene.Model;
        Point3D objectCenter = model.Center();

        foreach (Face face in model.Faces)
        {
            Point3D normal = face.NormalOutward(model.Vertices, objectCenter);
            bool frontFacing = perspective
                ? FaceCulling.IsFrontFacingFromPoint(face, model.Vertices, objectCenter, eye)
                : FaceCulling.IsFrontFacing(face, model.Vertices, objectCenter, scene.ViewDirection);
            if (!frontFacing)
                continue;

            PointF?[] projected = face.Indices
                .Select(i => ToScreen(model.Vertices[i]))
                .ToArray();
            if (projected.Any(p => p == null))
                continue;

            Point3D faceCenter = face.Center(model.Vertices);
            double depth = perspective
                ? (faceCenter - eye).Length
                : -Point3D.Dot(faceCenter, scene.ViewDirection);

            faces.Add((
                face,
                projected.Select(p => p.Value).ToArray(),
                normal,
                depth,
                FaceShading.Shade(FaceColor, normal)));
        }

        faces.Sort((a, b) => b.Depth.CompareTo(a.Depth));

        using var outline = new Pen(Color.FromArgb(55, 20, 20, 20), 1.1f) { LineJoin = LineJoin.Round };
        foreach (var item in faces)
        {
            using var brush = new SolidBrush(item.Color);
            g.FillPolygon(brush, item.Points);
            g.DrawPolygon(outline, item.Points);
        }

        if (scene.ShowNormals)
            DrawNormals(g, scene, ToScreen);

        if (scene.ShowAxes)
            DrawAxisLabels(g, ToScreen, scale);
    }

    private static void DrawWithLighting(Graphics g, Rectangle area, Scene scene)
    {
        Matrix4 projection = scene.Projection.GetMatrix();
        double scale = PixelsPerUnit(area);
        double cx = area.Left + area.Width / 2.0;
        double cy = area.Top + area.Height / 2.0;

        PointF? ToScreen(Point3D p)
        {
            Point3D q = projection.Transform(p);
            if (!q.IsFinite)
                return null;
            float x = (float)(cx + q.X * scale);
            float y = (float)(cy - q.Y * scale);
            if (Math.Abs(x) > MaxScreenCoordinate || Math.Abs(y) > MaxScreenCoordinate)
                return null;
            return new PointF(x, y);
        }

        if (scene.RenderMode is RenderMode.Gouraud or RenderMode.PhongToon)
        {
            using Bitmap image = SmoothShading.Render(scene, area.Width, area.Height);
            g.DrawImageUnscaled(image, area.Location);
            DrawLightSource(g, scene, ToScreen);
            if (scene.ShowVertexNormals)
                DrawVertexNormals(g, scene, ToScreen);
            if (scene.ShowAxes)
            {
                DrawAxisLines(g, ToScreen, scale);
                DrawAxisLabels(g, ToScreen, scale);
            }
            return;
        }

        if (scene.ShowAxes)
            DrawAxisLines(g, ToScreen, scale);

        ViewInfo view = ViewInfo.FromProjection(scene.Projection);
        bool perspective = view.IsPerspective;
        Point3D eye = view.Eye;

        Polyhedron model = scene.Model;
        Point3D center = model.Center();
        var faces = new List<(PointF[] Points, double Depth, Color Color)>();

        foreach (Face face in model.Faces)
        {
            Point3D normal = face.NormalOutward(model.Vertices, center);
            bool frontFacing = perspective
                ? FaceCulling.IsFrontFacingFromPoint(face, model.Vertices, center, eye)
                : FaceCulling.IsFrontFacing(face, model.Vertices, center, scene.ViewDirection);
            if (!frontFacing)
                continue;

            PointF?[] projected = face.Indices
                .Select(i => ToScreen(model.Vertices[i]))
                .ToArray();
            if (projected.Any(p => p == null))
                continue;

            Point3D faceCenter = face.Center(model.Vertices);
            Color color = FlatLighting.Shade(scene.ObjectColor, normal, faceCenter, scene.LightPosition);
            double depth = perspective
                ? (faceCenter - eye).Length
                : -Point3D.Dot(faceCenter, scene.ViewDirection);

            faces.Add((projected.Select(p => p.Value).ToArray(), depth, color));
        }

        faces.Sort((a, b) => b.Depth.CompareTo(a.Depth));

        using var outline = new Pen(Color.FromArgb(55, 20, 20, 20), 1.1f) { LineJoin = LineJoin.Round };
        foreach (var item in faces)
        {
            using var brush = new SolidBrush(item.Color);
            g.FillPolygon(brush, item.Points);
            g.DrawPolygon(outline, item.Points);
        }

        DrawLightSource(g, scene, ToScreen);

        if (scene.ShowVertexNormals)
            DrawVertexNormals(g, scene, ToScreen);

        if (scene.ShowAxes)
            DrawAxisLabels(g, ToScreen, scale);
    }

    private static void DrawLightSource(Graphics g, Scene scene, Func<Point3D, PointF?> toScreen)
    {
        if (toScreen(scene.LightPosition) is not PointF p)
            return;

        using var glow = new SolidBrush(Color.FromArgb(70, 255, 200, 40));
        using var core = new SolidBrush(Color.FromArgb(255, 220, 60));
        using var pen = new Pen(Color.FromArgb(190, 190, 130, 0), 1.3f);

        g.FillEllipse(glow, p.X - 13, p.Y - 13, 26, 26);
        g.FillEllipse(core, p.X - 5, p.Y - 5, 10, 10);
        g.DrawEllipse(pen, p.X - 9, p.Y - 9, 18, 18);

        for (int i = 0; i < 8; i++)
        {
            double angle = i * Math.PI / 4;
            var from = new PointF(
                (float)(p.X + Math.Cos(angle) * 12),
                (float)(p.Y + Math.Sin(angle) * 12));
            var to = new PointF(
                (float)(p.X + Math.Cos(angle) * 17),
                (float)(p.Y + Math.Sin(angle) * 17));
            g.DrawLine(pen, from, to);
        }

        using var font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        using var text = new SolidBrush(Color.FromArgb(180, 150, 105, 0));
        g.DrawString("L", font, text, p.X + 11, p.Y - 19);
    }

    private static void DrawVertexNormals(Graphics g, Scene scene, Func<Point3D, PointF?> toScreen)
    {
        Point3D[] normals = VertexNormals.Compute(scene.Model);
        Point3D center = scene.Model.Center();
        double radius = 0;
        foreach (Point3D vertex in scene.Model.Vertices)
            radius = Math.Max(radius, (vertex - center).Length);
        double length = Math.Max(0.05, radius * 0.22);

        using var pen = new Pen(Color.FromArgb(200, 30, 125, 70), 1.5f)
        {
            CustomEndCap = new AdjustableArrowCap(2.5f, 3.5f),
        };

        for (int i = 0; i < normals.Length; i++)
        {
            Point3D start = scene.Model.Vertices[i];
            Point3D end = start + normals[i] * length;
            if (toScreen(start) is not PointF a || toScreen(end) is not PointF b)
                continue;
            g.DrawLine(pen, a, b);
        }
    }

    private static void DrawNormals(Graphics g, Scene scene, Func<Point3D, PointF?> toScreen)
    {
        using var pen = new Pen(Color.FromArgb(170, 55, 55, 55), 1.4f)
        {
            CustomEndCap = new AdjustableArrowCap(2.5f, 3.5f),
        };

        Polyhedron model = scene.Model;
        Point3D center = model.Center();
        foreach (Face face in model.Faces)
        {
            Point3D faceCenter = face.Center(model.Vertices);
            Point3D normal = face.NormalOutward(model.Vertices, center);
            if (toScreen(faceCenter) is not PointF from ||
                toScreen(faceCenter + normal * scene.FaceNormalLength) is not PointF to)
                continue;
            g.DrawLine(pen, from, to);
        }
    }

    private static void DrawPolyhedron(Graphics g, Polyhedron polyhedron, Func<Point3D, PointF?> toScreen, bool dashHidden)
    {
        PointF?[] screen = polyhedron.Vertices.Select(toScreen).ToArray();


        var visibleEdges = new HashSet<(int, int)>();
        foreach (Face face in polyhedron.Faces)
        {
            if (dashHidden && !IsFrontFacing(face, screen))
                continue;
            for (int k = 0; k < face.Count; k++)
            {
                int a = face.Indices[k], b = face.Indices[(k + 1) % face.Count];
                visibleEdges.Add(a < b ? (a, b) : (b, a));
            }
        }

        var visibleVertices = new HashSet<int>();
        using (var hiddenPen = new Pen(HiddenEdgeColor, 1.3f) { DashStyle = DashStyle.Dash })
        using (var pen = new Pen(EdgeColor, 2f) { LineJoin = LineJoin.Round })
        {
            List<(int A, int B)> edges = polyhedron.Edges();


            foreach (var (a, b) in edges)
            {
                if (!visibleEdges.Contains((a, b)) && screen[a] is PointF pa && screen[b] is PointF pb)
                    g.DrawLine(hiddenPen, pa, pb);
            }
            foreach (var (a, b) in edges)
            {
                if (visibleEdges.Contains((a, b)) && screen[a] is PointF pa && screen[b] is PointF pb)
                {
                    g.DrawLine(pen, pa, pb);
                    visibleVertices.Add(a);
                    visibleVertices.Add(b);
                }
            }
        }

        using var brush = new SolidBrush(VertexColor);
        using var hiddenBrush = new SolidBrush(HiddenEdgeColor);
        for (int i = 0; i < screen.Length; i++)
        {
            if (screen[i] is not PointF p)
                continue;
            if (visibleVertices.Contains(i))
                g.FillEllipse(brush, p.X - 3, p.Y - 3, 6, 6);
            else
                g.FillEllipse(hiddenBrush, p.X - 2, p.Y - 2, 4, 4);
        }
    }


    private static bool IsFrontFacing(Face face, PointF?[] screen)
    {
        double doubledArea = 0;
        for (int k = 0; k < face.Count; k++)
        {
            if (screen[face.Indices[k]] is not PointF p || screen[face.Indices[(k + 1) % face.Count]] is not PointF q)
                return true;
            doubledArea += (double)p.X * q.Y - (double)q.X * p.Y;
        }
        return doubledArea <= 1e-6;
    }



    private static void DrawAxisLines(Graphics g, Func<Point3D, PointF?> toScreen, double scale)
    {
        if (toScreen(new Point3D(0, 0, 0)) is not PointF origin)
            return;

        foreach (var (direction, color, _) in Axes)
        {
            double length = AxisWorldLength(direction, origin, toScreen, scale);


            if (toScreen(direction * -length) is PointF negative)
            {
                using var dashed = new Pen(Color.FromArgb(140, color), 1.5f) { DashStyle = DashStyle.Dash };
                g.DrawLine(dashed, origin, negative);
            }


            if (toScreen(direction * length) is PointF positive)
            {
                using var pen = new Pen(color, 2.5f) { CustomEndCap = new AdjustableArrowCap(4, 5) };
                g.DrawLine(pen, origin, positive);

                float dx = positive.X - origin.X, dy = positive.Y - origin.Y;
                float len = MathF.Sqrt(dx * dx + dy * dy);
                if (len < 1)
                    continue;
                float nx = -dy / len * 5, ny = dx / len * 5;

                using var tickPen = new Pen(color, 2f);
                for (int unit = 1; unit < length - 0.3; unit++)
                {
                    if (toScreen(direction * unit) is PointF t)
                        g.DrawLine(tickPen, t.X - nx, t.Y - ny, t.X + nx, t.Y + ny);
                }
            }
        }

        using var originBrush = new SolidBrush(Color.FromArgb(90, 90, 90));
        g.FillEllipse(originBrush, origin.X - 4, origin.Y - 4, 8, 8);
    }

    private static void DrawAxisLabels(Graphics g, Func<Point3D, PointF?> toScreen, double scale)
    {
        if (toScreen(new Point3D(0, 0, 0)) is not PointF origin)
            return;

        using var font = new Font("Segoe UI", 13f, FontStyle.Bold);
        foreach (var (direction, color, label) in Axes)
        {
            double length = AxisWorldLength(direction, origin, toScreen, scale);
            if (toScreen(direction * length) is PointF tip)
                DrawLabelBeyond(g, label, origin, tip, 16, font, color);
        }
    }


    private static double AxisWorldLength(Point3D direction, PointF origin, Func<Point3D, PointF?> toScreen, double scale)
    {
        if (toScreen(direction) is not PointF unitEnd)
            return AxisLength;

        float dx = unitEnd.X - origin.X, dy = unitEnd.Y - origin.Y;
        double ratio = Math.Sqrt(dx * dx + dy * dy) / scale;
        if (ratio < 0.05)
            return AxisLength;
        return Math.Clamp(AxisLength / ratio, AxisLength * 0.5, AxisLength * 3);
    }


    private static void DrawLabelBeyond(Graphics g, string text, PointF from, PointF to, float offset, Font font, Color color)
    {
        float dx = to.X - from.X, dy = to.Y - from.Y;
        float length = MathF.Sqrt(dx * dx + dy * dy);
        if (length < 1)
            return;

        var position = new PointF(to.X + dx / length * offset, to.Y + dy / length * offset);

        using var path = new GraphicsPath();
        using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        float emSize = g.DpiY * font.SizeInPoints / 72f;
        path.AddString(text, font.FontFamily, (int)font.Style, emSize, position, format);

        using var halo = new Pen(Color.White, 4f) { LineJoin = LineJoin.Round };
        using var fill = new SolidBrush(color);
        g.DrawPath(halo, path);
        g.FillPath(fill, path);
    }
}
