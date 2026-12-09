using System.Drawing;
using System.Text;
using System.Windows.Forms;
using Lab6.Cameras;
using Lab6.Geometry;
using Lab6.IO;
using Lab6.Lab8;
using Lab6.Lab9;
using Lab6.Lab9.Texturing;
using Lab6.Rendering;
using Lab6.Transformations;

Console.OutputEncoding = Encoding.UTF8;

if (args.Length == 2 && args[0] == "export-samples")
{
    Directory.CreateDirectory(args[1]);
    foreach (PolyhedronKind kind in Enum.GetValues<PolyhedronKind>())
    {
        Polyhedron p = PolyhedronFactory.Create(kind);
        string path = Path.Combine(args[1], kind.ToString().ToLowerInvariant() + ".obj");
        ObjSaver.Save(p, path);
        Console.WriteLine($"Сохранено: {path} ({p})");
    }
    return 0;
}

int passed = 0, failed = 0;

void Run(string name, Action test)
{
    try
    {
        test();
        passed++;
        Console.WriteLine($"[OK]   {name}");
    }
    catch (Exception ex)
    {
        failed++;
        Console.WriteLine($"[FAIL] {name}: {ex.Message}");
    }
}

void Assert(bool condition, string message)
{
    if (!condition)
        throw new Exception(message);
}

void AssertSameModel(Polyhedron expected, Polyhedron actual)
{
    Assert(actual.Name == expected.Name, $"имя: ожидали \"{expected.Name}\", получили \"{actual.Name}\"");
    Assert(actual.Vertices.Count == expected.Vertices.Count,
        $"вершин: ожидали {expected.Vertices.Count}, получили {actual.Vertices.Count}");
    Assert(actual.Faces.Count == expected.Faces.Count,
        $"граней: ожидали {expected.Faces.Count}, получили {actual.Faces.Count}");
    for (int i = 0; i < expected.Vertices.Count; i++)
    {
        Point3D e = expected.Vertices[i], a = actual.Vertices[i];
        Assert(e.X == a.X && e.Y == a.Y && e.Z == a.Z,
            $"вершина {i}: ожидали {e}, получили {a}");
    }
    for (int i = 0; i < expected.Faces.Count; i++)
        Assert(expected.Faces[i].Indices.SequenceEqual(actual.Faces[i].Indices),
            $"грань {i}: индексы не совпали");
}

IEnumerable<Button> FindButtons(Control parent)
{
    foreach (Control child in parent.Controls)
    {
        if (child is Button button)
            yield return button;
        foreach (Button nested in FindButtons(child))
            yield return nested;
    }
}

bool IsClosedSurface(Polyhedron p)
{
    var counts = new Dictionary<(int, int), int>();
    foreach (Face face in p.Faces)
    {
        for (int k = 0; k < face.Count; k++)
        {
            int a = face.Indices[k];
            int b = face.Indices[(k + 1) % face.Count];
            var key = a < b ? (a, b) : (b, a);
            counts[key] = counts.GetValueOrDefault(key) + 1;
        }
    }
    return counts.Count > 0 && counts.Values.All(count => count == 2);
}

double SignedVolume(Polyhedron p)
{
    double volume6 = 0;
    foreach (Face face in p.Faces)
    {
        Point3D a = p.Vertices[face.Indices[0]];
        for (int k = 1; k < face.Count - 1; k++)
        {
            Point3D b = p.Vertices[face.Indices[k]];
            Point3D c = p.Vertices[face.Indices[k + 1]];
            volume6 += Point3D.Dot(a, Point3D.Cross(b, c));
        }
    }
    return volume6 / 6.0;
}

foreach (PolyhedronKind kind in Enum.GetValues<PolyhedronKind>())
{
    PolyhedronKind k = kind;
    Run($"Round-trip через файл: {PolyhedronFactory.DisplayName(k)}", () =>
    {
        Polyhedron original = PolyhedronFactory.Create(k);
        string path = Path.Combine(Path.GetTempPath(), $"lab6_obj_test_{k}.obj");
        try
        {
            ObjSaver.Save(original, path);
            Polyhedron loaded = ObjLoader.Load(path);
            AssertSameModel(original, loaded);
        }
        finally
        {
            File.Delete(path);
        }
    });
}

Run("Round-trip через строку: додекаэдр", () =>
{
    Polyhedron original = PolyhedronFactory.Dodecahedron();
    Polyhedron loaded = ObjLoader.Parse(ObjSaver.Write(original), "ignored");
    AssertSameModel(original, loaded);
});

Run("Загрузка внешнего OBJ (v/vt/vn, комментарии, o)", () =>
{
    Polyhedron cube = ObjLoader.Load(Path.Combine(AppContext.BaseDirectory, "samples", "cube.obj"));
    Assert(cube.Name == "TestCube", $"имя из o: \"{cube.Name}\"");
    Assert(cube.Vertices.Count == 8, $"вершин {cube.Vertices.Count}, ожидали 8");
    Assert(cube.Faces.Count == 6, $"граней {cube.Faces.Count}, ожидали 6");
    Assert(cube.Faces.All(f => f.Count == 4), "все грани куба должны быть четырёхугольными");
    Assert(cube.Vertices.All(v => Math.Abs(Math.Abs(v.X) - 1) < 1e-12
                               && Math.Abs(Math.Abs(v.Y) - 1) < 1e-12
                               && Math.Abs(Math.Abs(v.Z) - 1) < 1e-12),
        "координаты вершин куба должны быть ±1");
});

Run("Отрицательные индексы граней", () =>
{
    Polyhedron p = ObjLoader.Parse("v 0 0 0\nv 1 0 0\nv 0 1 0\nf -3 -2 -1\n", "neg");
    Assert(p.Faces[0].Indices.SequenceEqual(new[] { 0, 1, 2 }), "f -3 -2 -1 должна дать грань (0,1,2)");
});

Run("Аффинное преобразование загруженной модели", () =>
{
    Polyhedron cube = ObjLoader.Load(Path.Combine(AppContext.BaseDirectory, "samples", "cube.obj"));
    cube.Apply(AffineTransformations.Translation(2, 3, 4));
    Point3D center = cube.Center();
    Assert(Math.Abs(center.X - 2) < 1e-9 && Math.Abs(center.Y - 3) < 1e-9 && Math.Abs(center.Z - 4) < 1e-9,
        $"центр после смещения: {center}, ожидали (2; 3; 4)");
});

void ExpectFormatError(string name, string objText)
{
    Run($"Ошибка формата: {name}", () =>
    {
        try
        {
            ObjLoader.Parse(objText, "bad");
        }
        catch (FormatException)
        {
            return;
        }
        throw new Exception("ожидали FormatException, но парсер не выбросил исключение");
    });
}

ExpectFormatError("пустой файл", "");
ExpectFormatError("нет граней", "v 0 0 0\nv 1 0 0\nv 0 1 0\n");
ExpectFormatError("грань из 2 вершин", "v 0 0 0\nv 1 0 0\nf 1 2\n");
ExpectFormatError("индекс вне диапазона", "v 0 0 0\nv 1 0 0\nv 0 1 0\nf 1 2 5\n");
ExpectFormatError("нулевой индекс", "v 0 0 0\nv 1 0 0\nv 0 1 0\nf 0 1 2\n");
ExpectFormatError("некорректная координата", "v 0 0 abc\nf 1 1 1\n");
ExpectFormatError("у вершины 2 координаты", "v 0 1\nf 1 1 1\n");

Run("Фигура вращения: цилиндр вокруг Z", () =>
{
    var profile = new[] { new Point3D(1, 0, -1), new Point3D(1, 0, 1) };
    Polyhedron p = RevolutionBuilder.Build("cylinder", profile, CoordinateAxis.Z, 12);
    Assert(p.Vertices.Count == 24, $"вершин {p.Vertices.Count}, ожидали 24");
    Assert(p.Faces.Count == 14, $"граней {p.Faces.Count}, ожидали 14 (12 боковых + 2 торца)");
    Assert(IsClosedSurface(p), "цилиндр должен быть замкнут");
    Assert(SignedVolume(p) > 0, "грани должны быть ориентированы наружу");
    Assert(p.Vertices.All(v => Math.Abs(Math.Sqrt(v.X * v.X + v.Y * v.Y) - 1) < 1e-9),
        "все вершины должны лежать на радиусе 1");
    Assert(Math.Abs(p.Vertices.Min(v => v.Z) + 1) < 1e-9 && Math.Abs(p.Vertices.Max(v => v.Z) - 1) < 1e-9,
        "высота цилиндра должна быть от -1 до 1");
});

Run("Фигура вращения: конус с вершиной на оси", () =>
{
    var profile = new[] { new Point3D(1, 0, -1), new Point3D(0, 0, 1) };
    Polyhedron p = RevolutionBuilder.Build("cone", profile, CoordinateAxis.Z, 12);
    Assert(p.Vertices.Count == 13, $"вершин {p.Vertices.Count}, ожидали 13 (12 кольца + вершина)");
    Assert(p.Faces.Count == 13, $"граней {p.Faces.Count}, ожидали 13 (12 боковых + основание)");
    Assert(IsClosedSurface(p), "конус должен быть замкнут");
    Assert(SignedVolume(p) > 0, "грани должны быть ориентированы наружу");
});

Run("Фигура вращения: сфера (оба конца на оси)", () =>
{
    const int steps = 16;
    var profile = new Point3D[steps + 1];
    for (int i = 0; i <= steps; i++)
    {
        double t = -Math.PI / 2 + Math.PI * i / steps;
        double x = i == 0 || i == steps ? 0 : Math.Cos(t);
        double z = i == 0 ? -1 : i == steps ? 1 : Math.Sin(t);
        profile[i] = new Point3D(x, 0, z);
    }

    Polyhedron p = RevolutionBuilder.Build("sphere", profile, CoordinateAxis.Z, 16);
    Assert(p.Vertices.Count == 15 * 16 + 2, $"вершин {p.Vertices.Count}, ожидали {15 * 16 + 2}");
    Assert(IsClosedSurface(p), "сфера должна быть замкнута");
    Assert(SignedVolume(p) > 0, "грани должны быть ориентированы наружу");
    Assert(Math.Abs(p.Vertices.Max(v => v.Length) - 1) < 1e-9, "радиус сферы должен быть 1");
});

Run("Фигура вращения: тор (замкнутая образующая)", () =>
{
    const int profileSteps = 24;
    const int segments = 24;
    var profile = new Point3D[profileSteps + 1];
    for (int i = 0; i <= profileSteps; i++)
    {
        double t = 2 * Math.PI * i / profileSteps;
        profile[i] = new Point3D(1 + 0.35 * Math.Cos(t), 0, 0.35 * Math.Sin(t));
    }

    Polyhedron p = RevolutionBuilder.Build("torus", profile, CoordinateAxis.Z, segments);
    Assert(p.Vertices.Count == profileSteps * segments,
        $"вершин {p.Vertices.Count}, ожидали {profileSteps * segments}");
    Assert(p.Faces.Count == profileSteps * segments,
        $"граней {p.Faces.Count}, ожидали {profileSteps * segments}");
    Assert(IsClosedSurface(p), "тор должен быть замкнут");
    Assert(SignedVolume(p) > 0, "грани тора должны быть ориентированы наружу");
});

Run("Фигура вращения: обратный порядок точек сохраняет внешнюю ориентацию", () =>
{
    var forward = new[] { new Point3D(1, 0, -1), new Point3D(1, 0, 1) };
    var backward = new[] { new Point3D(1, 0, 1), new Point3D(1, 0, -1) };
    Polyhedron a = RevolutionBuilder.Build("forward", forward, CoordinateAxis.Z, 12);
    Polyhedron b = RevolutionBuilder.Build("backward", backward, CoordinateAxis.Z, 12);
    Assert(SignedVolume(a) > 0 && SignedVolume(b) > 0,
        "оба варианта должны быть ориентированы наружу");
});

Run("Фигура вращения вокруг оси X", () =>
{
    var profile = new[] { new Point3D(-1, 1, 0), new Point3D(1, 1, 0) };
    Polyhedron p = RevolutionBuilder.Build("axis-x", profile, CoordinateAxis.X, 12);
    Assert(IsClosedSurface(p), "тело должно быть замкнуто");
    Assert(SignedVolume(p) > 0, "грани должны быть ориентированы наружу");
    Assert(p.Vertices.All(v => Math.Abs(Math.Sqrt(v.Y * v.Y + v.Z * v.Z) - 1) < 1e-9),
        "все вершины должны лежать на радиусе 1 от оси X");
});

Run("Фигура вращения: сохранение и загрузка OBJ", () =>
{
    var profile = new[]
    {
        new Point3D(1, 0, -1),
        new Point3D(0.5, 0, 0),
        new Point3D(1, 0, 1),
    };
    Polyhedron original = RevolutionBuilder.Build("rev", profile, CoordinateAxis.Z, 10);
    Polyhedron loaded = ObjLoader.Parse(ObjSaver.Write(original), "ignored");
    AssertSameModel(original, loaded);
});

Run("Фигура вращения: аффинное преобразование", () =>
{
    var profile = new[] { new Point3D(1, 0, -1), new Point3D(1, 0, 1) };
    Polyhedron p = RevolutionBuilder.Build("rev", profile, CoordinateAxis.Z, 12);
    p.Apply(AffineTransformations.Translation(2, 3, 4));
    Point3D center = p.Center();
    Assert(Math.Abs(center.X - 2) < 1e-9 && Math.Abs(center.Y - 3) < 1e-9 && Math.Abs(center.Z - 4) < 1e-9,
        $"центр после смещения: {center}, ожидали (2; 3; 4)");
});

Run("Фигура вращения: слишком мало разбиений", () =>
{
    try
    {
        RevolutionBuilder.Build("bad",
            new[] { new Point3D(1, 0, 0), new Point3D(0, 0, 1) },
            CoordinateAxis.Z, 2);
    }
    catch (ArgumentOutOfRangeException)
    {
        return;
    }
    throw new Exception("ожидали ArgumentOutOfRangeException");
});

Run("Фигура вращения: образующая целиком на оси", () =>
{
    try
    {
        RevolutionBuilder.Build("bad",
            new[] { new Point3D(0, 0, -1), new Point3D(0, 0, 1) },
            CoordinateAxis.Z, 12);
    }
    catch (ArgumentException)
    {
        return;
    }
    throw new Exception("ожидали ArgumentException");
});

Run("Лаб.8: нормали куба направлены наружу", () =>
{
    Polyhedron cube = PolyhedronFactory.Hexahedron();
    Point3D center = cube.Center();
    foreach (Face face in cube.Faces)
    {
        Point3D normal = face.NormalOutward(cube.Vertices, center);
        Point3D outward = face.Center(cube.Vertices) - center;
        Assert(Point3D.Dot(normal, outward) > 0.1,
            $"нормаль грани {face} должна смотреть наружу");
    }
});

Run("Лаб.8: отсечение нелицевых граней (параллельная проекция)", () =>
{
    Polyhedron cube = PolyhedronFactory.Hexahedron();
    int front = FaceCulling.CountFrontFaces(cube, new Point3D(1, 1, 1).Normalized());
    Assert(front == 3, $"для направления (1;1;1) ожидали 3 лицевые грани, получили {front}");

    int frontZ = FaceCulling.CountFrontFaces(cube, new Point3D(0, 0, 1));
    Assert(frontZ == 1, $"для направления (0;0;1) ожидали 1 лицевую грань, получили {frontZ}");
});

Run("Лаб.8: отсечение нелицевых граней (перспектива)", () =>
{
    Polyhedron cube = PolyhedronFactory.Hexahedron();
    Point3D center = cube.Center();
    Point3D eye = new Point3D(0, 0, 5);
    int front = cube.Faces.Count(face =>
        FaceCulling.IsFrontFacingFromPoint(face, cube.Vertices, center, eye));
    Assert(front == 1, $"из точки (0;0;5) у куба видна 1 грань, получили {front}");
});

Run("Лаб.9: нормали вершин куба направлены наружу", () =>
{
    Polyhedron cube = PolyhedronFactory.Hexahedron();
    Point3D center = cube.Center();
    Point3D[] normals = VertexNormals.Compute(cube);

    Assert(normals.Length == cube.Vertices.Count,
        $"нормалей {normals.Length}, ожидали {cube.Vertices.Count}");
    for (int i = 0; i < normals.Length; i++)
    {
        Assert(Math.Abs(normals[i].Length - 1) < 1e-9,
            $"нормаль вершины {i} не нормирована: {normals[i]}");
        Point3D outward = (cube.Vertices[i] - center).Normalized();
        Assert(Point3D.Dot(normals[i], outward) > 0.9,
            $"нормаль вершины {i} не смотрит наружу: {normals[i]} против {outward}");
    }
});

Run("Лаб.9: освещение зависит от положения источника", () =>
{
    Color color = Color.FromArgb(150, 150, 150);
    Point3D normal = new Point3D(0, 0, 1);
    Point3D point = new Point3D(0, 0, 0);

    Color front = FlatLighting.Shade(color, normal, point, new Point3D(0, 0, 5));
    Color behind = FlatLighting.Shade(color, normal, point, new Point3D(0, 0, -5));

    Assert(front.R > behind.R + 50,
        $"грань к свету должна быть ярче: front={front.R}, behind={behind.R}");
    Assert(Math.Abs(behind.R - 150 * FlatLighting.Ambient) <= 1,
        $"грань от света должна быть только с ambient, получили {behind.R}");
});

Run("Лаб.9: цвет объекта влияет на освещение", () =>
{
    Point3D normal = new Point3D(0, 0, 1);
    Point3D point = new Point3D(0, 0, 0);
    Point3D light = new Point3D(0, 0, 5);

    Color red = FlatLighting.Shade(Color.FromArgb(220, 40, 40), normal, point, light);
    Color blue = FlatLighting.Shade(Color.FromArgb(40, 40, 220), normal, point, light);

    Assert(red.R > red.B, $"красный объект должен остаться красным: {red}");
    Assert(blue.B > blue.R, $"синий объект должен остаться синим: {blue}");
});

Run("Лаб.9: нормали вершин сохраняются после аффинных преобразований", () =>
{
    Polyhedron cube = PolyhedronFactory.Hexahedron();
    cube.Apply(AffineTransformations.Rotation(CoordinateAxis.X, 35));
    cube.Apply(AffineTransformations.Rotation(CoordinateAxis.Z, -20));
    cube.Apply(AffineTransformations.Scaling(1.4, 0.8, 1.1));
    cube.Apply(AffineTransformations.Translation(2, -1, 3));

    Point3D center = cube.Center();
    Point3D[] normals = VertexNormals.Compute(cube);
    for (int i = 0; i < normals.Length; i++)
    {
        Point3D outward = (cube.Vertices[i] - center).Normalized();
        Assert(Point3D.Dot(normals[i], outward) > 0.8,
            $"вершина {i}: нормаль {normals[i]} не смотрит наружу ({outward})");
    }
});

Run("Лаб.9: отражение не ломает внешние нормали", () =>
{
    var scene = new Lab6.Scene();
    scene.SetModel(PolyhedronFactory.Hexahedron());
    AffineTransformations.Apply(scene, AffineTransformations.Reflection(CoordinatePlane.XY));

    Point3D center = scene.Model.Center();
    Point3D[] normals = VertexNormals.Compute(scene.Model);
    for (int i = 0; i < normals.Length; i++)
    {
        Point3D outward = (scene.Model.Vertices[i] - center).Normalized();
        Assert(Point3D.Dot(normals[i], outward) > 0.9,
            $"после отражения нормаль вершины {i} не смотрит наружу");
    }
});

Run("Лаб.9: сцена хранит свет и цвет объекта", () =>
{
    var scene = new Lab6.Scene();
    scene.LightPosition = new Point3D(1, 2, 3);
    scene.ObjectColor = Color.FromArgb(10, 20, 30);
    scene.ShowVertexNormals = true;

    Assert(scene.LightPosition.X == 1 && scene.LightPosition.Y == 2 && scene.LightPosition.Z == 3,
        $"позиция света: {scene.LightPosition}");
    Assert(scene.ObjectColor == Color.FromArgb(10, 20, 30),
        $"цвет объекта: {scene.ObjectColor}");
    Assert(scene.ShowVertexNormals, "флаг показа нормалей вершин не сохранился");

    bool rejected = false;
    try
    {
        scene.LightPosition = new Point3D(double.NaN, 0, 0);
    }
    catch (ArgumentException)
    {
        rejected = true;
    }
    Assert(rejected, "некорректная позиция света должна отклоняться");
});

Run("Текстурирование: UV назначаются углам граней правильных многогранников", () =>
{
    PolyhedronKind[] kinds =
    {
        PolyhedronKind.Tetrahedron,
        PolyhedronKind.Hexahedron,
        PolyhedronKind.Octahedron,
    };

    foreach (PolyhedronKind kind in kinds)
    {
        Polyhedron model = PolyhedronFactory.Create(kind);
        TextureMapper.AssignTextureCoordinates(model);

        Assert(model.Faces.All(face => face.HasTextureCoordinates),
            $"{PolyhedronFactory.DisplayName(kind)}: не у всех граней есть UV");
        Assert(model.Faces.All(face => face.TextureCoordinates.Count == face.Count),
            $"{PolyhedronFactory.DisplayName(kind)}: число UV не совпало с числом вершин грани");

        foreach (Point2D uv in model.Faces.SelectMany(face => face.TextureCoordinates))
        {
            Assert(uv.IsFinite && uv.X >= 0 && uv.X <= 1 && uv.Y >= 0 && uv.Y <= 1,
                $"{PolyhedronFactory.DisplayName(kind)}: UV вне [0;1]: {uv}");
        }
    }
});

Run("Текстурирование: UV сохраняются при сохранении и загрузке OBJ", () =>
{
    Polyhedron original = PolyhedronFactory.Create(PolyhedronKind.Hexahedron);
    TextureMapper.AssignTextureCoordinates(original);

    Polyhedron loaded = ObjLoader.Parse(ObjSaver.Write(original), "uv-roundtrip");
    Assert(loaded.Faces.Count == original.Faces.Count, "число граней после round-trip не совпало");

    for (int i = 0; i < original.Faces.Count; i++)
    {
        Face expected = original.Faces[i];
        Face actual = loaded.Faces[i];
        Assert(actual.HasTextureCoordinates, $"грань {i}: UV потерялись при сохранении в OBJ");
        for (int k = 0; k < expected.Count; k++)
        {
            Point2D e = expected.TextureCoordinates[k];
            Point2D a = actual.TextureCoordinates[k];
            Assert(Math.Abs(e.X - a.X) < 1e-12 && Math.Abs(e.Y - a.Y) < 1e-12,
                $"грань {i}, угол {k}: ожидали {e}, получили {a}");
        }
    }
});

Run("Текстурирование: аффинные преобразования не меняют UV", () =>
{
    var scene = new Lab6.Scene();
    scene.SetModel(PolyhedronFactory.Hexahedron());

    Point2D[][] before = scene.Model.Faces
        .Select(face => face.TextureCoordinates.ToArray())
        .ToArray();

    AffineTransformations.Apply(scene, AffineTransformations.Rotation(CoordinateAxis.X, 25));
    AffineTransformations.Apply(scene, AffineTransformations.Rotation(CoordinateAxis.Z, -40));
    AffineTransformations.Apply(scene, AffineTransformations.Translation(1.5, -0.5, 2));

    for (int i = 0; i < scene.Model.Faces.Count; i++)
    {
        Face face = scene.Model.Faces[i];
        Assert(face.HasTextureCoordinates, $"грань {i}: UV пропали после преобразования");
        for (int k = 0; k < face.Count; k++)
        {
            Point2D a = before[i][k];
            Point2D b = face.TextureCoordinates[k];
            Assert(Math.Abs(a.X - b.X) < 1e-12 && Math.Abs(a.Y - b.Y) < 1e-12,
                $"грань {i}, угол {k}: UV изменились после преобразования");
        }
    }
});

Run("Текстурирование: растеризация заполняет грани текстурой", () =>
{
    var scene = new Lab6.Scene();
    scene.SetModel(PolyhedronFactory.Hexahedron());
    scene.Texture = TextureGenerator.Create(TexturePattern.Checkerboard);
    scene.TextureFiltering = TextureFiltering.Bilinear;
    scene.TexturingEnabled = true;
    scene.ShowAxes = false;
    scene.ShowCameraGizmo = false;

    using Bitmap image = TexturedRenderer.Render(scene, 320, 240);
    Assert(image.Width == 320 && image.Height == 240, "размер изображения не совпал");

    int colored = 0;
    var colors = new HashSet<int>();
    for (int y = 0; y < image.Height; y++)
    {
        for (int x = 0; x < image.Width; x++)
        {
            int argb = image.GetPixel(x, y).ToArgb();
            if (argb == Color.White.ToArgb())
                continue;
            colored++;
            colors.Add(argb);
        }
    }

    Assert(colored > 1000, $"текстурированный куб занял слишком мало пикселей: {colored}");
    Assert(colors.Count > 4, $"на изображении не видно разных цветов текстуры: {colors.Count}");
});

Run("Текстурирование: перспективная проекция и поворот объекта", () =>
{
    var scene = new Lab6.Scene();
    scene.SetModel(PolyhedronFactory.Octahedron());
    scene.Projection = new Lab6.Advanced.PerspectiveProjection(6);
    scene.TexturingEnabled = true;
    scene.ShowAxes = false;
    scene.ShowCameraGizmo = false;
    scene.TextureFiltering = TextureFiltering.Nearest;

    AffineTransformations.Apply(scene, AffineTransformations.Rotation(CoordinateAxis.Y, 35));
    AffineTransformations.Apply(scene, AffineTransformations.ScalingAroundCenter(scene.Model, 1.3, 1.0, 0.8));

    using Bitmap image = TexturedRenderer.Render(scene, 300, 260);
    int colored = 0;
    for (int y = 0; y < image.Height; y += 2)
        for (int x = 0; x < image.Width; x += 2)
            if (image.GetPixel(x, y).ToArgb() != Color.White.ToArgb())
                colored++;

    Assert(colored > 500, $"после перспективного текстурирования почти нет пикселей: {colored}");
});

Run("UI: панель текстурирования включает режим и строит куб", () =>
{
    Exception error = null;
    var thread = new Thread(() =>
    {
        try
        {
            using var form = new Form { ClientSize = new Size(300, 700) };
            var scene = new Lab6.Scene();
            var panel = new TexturingPanel(scene) { Dock = DockStyle.Fill };
            form.Controls.Add(panel);
            form.Show();
            Application.DoEvents();

            Button cube = FindButtons(panel).First(button => button.Text == "Куб");
            cube.PerformClick();
            Application.DoEvents();

            Assert(scene.RenderMode == RenderMode.Textured,
                $"режим после демонстрации: {scene.RenderMode}");
            Assert(scene.Model.Faces.Count == 6, $"у куба {scene.Model.Faces.Count} граней");
            Assert(scene.Model.Faces.All(face => face.HasTextureCoordinates),
                "после демонстрации не у всех граней есть UV");

            form.Close();
        }
        catch (Exception ex)
        {
            error = ex;
        }
    });
    thread.SetApartmentState(ApartmentState.STA);
    thread.Start();
    thread.Join();

    if (error != null)
        throw error;
});

Run("Камера: положение на орбите и направление обзора", () =>
{
    Point3D pivot = new Point3D(1, 2, 3);
    Point3D atZero = Camera.OrbitPosition(pivot, 0, 0, 5);
    Assert(Math.Abs(atZero.X - 1) < 1e-9 && Math.Abs(atZero.Y - 2) < 1e-9
           && Math.Abs(atZero.Z - 8) < 1e-9, $"азимут 0°: {atZero}");

    Point3D atNinety = Camera.OrbitPosition(pivot, 90, 0, 5);
    Assert(Math.Abs(atNinety.X - 6) < 1e-9 && Math.Abs(atNinety.Y - 2) < 1e-9
           && Math.Abs(atNinety.Z - 3) < 1e-9, $"азимут 90°: {atNinety}");

    var camera = Camera.FromOrbit(pivot, 0, 0, 5);
    Assert((camera.Direction - new Point3D(0, 0, -1)).Length < 1e-9,
        $"направление обзора: {camera.Direction}");
    Assert(Math.Abs(camera.Distance - 5) < 1e-9, $"расстояние: {camera.Distance}");
});

Run("Камера: вращение вокруг неподвижного объекта", () =>
{
    var camera = Camera.FromOrbit(new Point3D(0, 0, 0), 30, 20, 6);
    Point3D pivot = camera.Target;
    Point3D before = camera.Position;

    camera.RotateAround(pivot, 50, 0);

    Assert((camera.Target - pivot).Length < 1e-9, "точка визирования должна остаться неподвижной");
    Assert(Math.Abs(camera.Distance - 6) < 1e-9,
        $"расстояние после вращения изменилось: {camera.Distance}");
    Assert((camera.Position - before).Length > 0.5, "камера должна переместиться по орбите");
});

Run("Камера: матрица проекции переводит центр в центр экрана", () =>
{
    var camera = new Camera(new Point3D(0, 0, 5), new Point3D(0, 0, 0), 60);
    Matrix4 view = camera.GetViewMatrix();
    Matrix4 projection = camera.GetProjectionMatrix(1.5);

    Point3D eyeSpace = view.Transform(new Point3D(0, 0, 0));
    Assert(Math.Abs(eyeSpace.X) < 1e-9 && Math.Abs(eyeSpace.Y) < 1e-9
           && Math.Abs(eyeSpace.Z - 5) < 1e-9, $"координаты в системе камеры: {eyeSpace}");

    Point3D center = projection.Transform(eyeSpace);
    Assert(Math.Abs(center.X) < 1e-9 && Math.Abs(center.Y) < 1e-9,
        $"центр должен проецироваться в (0;0), получили {center}");
    Assert(center.Z > 0 && center.Z < 1, $"глубина вне [0;1]: {center.Z}");

    double halfWidth = 5 * Math.Tan(60 * Math.PI / 360.0) * 1.5;
    Point3D rightEdge = view.Transform(new Point3D(halfWidth, 0, 0));
    Point3D ndc = projection.Transform(rightEdge);
    Assert(Math.Abs(ndc.X - 1) < 1e-6, $"правый край должен дать x = 1, получили {ndc.X}");
});

Run("Камера: строится изображение сцены через z-буфер", () =>
{
    var scene = new Lab6.Scene();
    scene.SetModel(PolyhedronFactory.Hexahedron());
    scene.ResetCamera();
    scene.CameraAspectRatio = 4.0 / 3.0;

    using Bitmap image = CameraRenderer.Render(scene, 320, 240);
    Assert(image.Width == 320 && image.Height == 240, "размер изображения камеры не совпал");

    int nonBackground = 0;
    for (int y = 0; y < image.Height; y += 2)
        for (int x = 0; x < image.Width; x += 2)
            if (image.GetPixel(x, y).ToArgb() != Color.White.ToArgb())
                nonBackground++;

    Assert(nonBackground > 100, $"изображение камеры почти пустое: {nonBackground} пикселей");
});

Run("Рендеринг: плоское освещение не вырождает цилиндр в диск", () =>
{
    int RenderPixels(RenderMode mode)
    {
        var scene = new Lab6.Scene();
        var profile = new[] { new Point3D(1, 0, -1), new Point3D(1, 0, 1) };
        scene.SetModel(RevolutionBuilder.Build("Цилиндр", profile, CoordinateAxis.Z, 32));
        scene.ShowAxes = false;
        scene.ShowVertexNormals = false;
        scene.ShowCameraGizmo = false;
        scene.RenderMode = mode;

        using var image = new Bitmap(400, 300);
        using (Graphics graphics = Graphics.FromImage(image))
            SceneRenderer.Draw(graphics, new Rectangle(0, 0, 400, 300), scene);

        int count = 0;
        for (int y = 0; y < image.Height; y++)
            for (int x = 0; x < image.Width; x++)
                if (image.GetPixel(x, y).ToArgb() != Color.White.ToArgb())
                    count++;
        return count;
    }

    int flat = RenderPixels(RenderMode.Lighting);
    int smooth = RenderPixels(RenderMode.Gouraud);

    Assert(flat > smooth * 0.85,
        $"плоское освещение потеряло боковую поверхность цилиндра: flat={flat}, gouraud={smooth}");
});

Run("UI: панель вращения строит модель по кнопке", () =>
{
    Exception error = null;
    var thread = new Thread(() =>
    {
        try
        {
            using var form = new Form { ClientSize = new Size(300, 600) };
            var scene = new Lab6.Scene();
            var panel = new Lab6.Revolution.RevolutionPanel(scene) { Dock = DockStyle.Fill };
            form.Controls.Add(panel);
            form.Show();
            Application.DoEvents();

            Button build = FindButtons(panel)
                .First(b => b.Text == "Построить фигуру вращения");
            build.PerformClick();
            Application.DoEvents();

            Assert(scene.Model.Name.StartsWith("Фигура вращения"),
                $"имя модели: \"{scene.Model.Name}\"");
            Assert(scene.Model.Vertices.Count == 48,
                $"вершин {scene.Model.Vertices.Count}, ожидали 48 (2 кольца × 24)");
            Assert(scene.Model.Faces.Count == 26,
                $"граней {scene.Model.Faces.Count}, ожидали 26 (24 боковых + 2 торца)");

            form.Close();
        }
        catch (Exception ex)
        {
            error = ex;
        }
    });
    thread.SetApartmentState(ApartmentState.STA);
    thread.Start();
    thread.Join();

    if (error != null)
        throw error;
});

Run("UI: главная форма создаётся вместе с панелью вращения", () =>
{
    Exception error = null;
    var thread = new Thread(() =>
    {
        try
        {
            using var form = new Lab6.MainForm();
            form.CreateControl();
        }
        catch (Exception ex)
        {
            error = ex;
        }
    });
    thread.SetApartmentState(ApartmentState.STA);
    thread.Start();
    thread.Join();

    if (error != null)
        throw error;
});

Console.WriteLine();
Console.WriteLine($"Итого: {passed} пройдено, {failed} провалено");
return failed == 0 ? 0 : 1;