using System.Text;
using Lab6.Geometry;
using Lab6.IO;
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

Console.WriteLine();
Console.WriteLine($"Итого: {passed} пройдено, {failed} провалено");
return failed == 0 ? 0 : 1;
