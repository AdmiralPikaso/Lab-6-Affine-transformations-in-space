using System.Globalization;
using Lab6.Geometry;

namespace Lab6.IO;

public static class ObjLoader
{
    public static Polyhedron Load(string path)
    {
        string text = File.ReadAllText(path);
        return Parse(text, Path.GetFileNameWithoutExtension(path));
    }


    public static Polyhedron Parse(string text, string name)
    {
        var vertices = new List<Point3D>();
        var faces = new List<Face>();
        string objectName = null;

        string[] lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.Length == 0 || line[0] == '#')
                continue;

            string[] parts = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            int lineNo = i + 1;
            switch (parts[0])
            {
                case "v":
                    vertices.Add(ParseVertex(parts, lineNo));
                    break;
                case "f":
                    faces.Add(ParseFace(parts, vertices.Count, lineNo));
                    break;
                case "o":
                    if (objectName == null && parts.Length > 1)
                        objectName = string.Join(' ', parts.Skip(1));
                    break;
            }
        }

        if (vertices.Count == 0)
            throw new FormatException("В файле нет ни одной вершины (v)");
        if (faces.Count == 0)
            throw new FormatException("В файле нет ни одной грани (f)");

        return new Polyhedron(objectName ?? name, vertices, faces);
    }


    private static Point3D ParseVertex(string[] parts, int lineNo)
    {
        if (parts.Length < 4)
            throw new FormatException($"Строка {lineNo}: у вершины v должно быть 3 координаты");

        double[] xyz = new double[3];
        for (int k = 0; k < 3; k++)
        {
            if (!double.TryParse(parts[k + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out xyz[k])
                || !double.IsFinite(xyz[k]))
                throw new FormatException($"Строка {lineNo}: некорректная координата вершины \"{parts[k + 1]}\"");
        }
        return new Point3D(xyz[0], xyz[1], xyz[2]);
    }


    private static Face ParseFace(string[] parts, int vertexCount, int lineNo)
    {
        if (parts.Length < 4)
            throw new FormatException($"Строка {lineNo}: у грани f должно быть хотя бы 3 вершины");

        var indices = new List<int>();
        for (int k = 1; k < parts.Length; k++)
        {
            // токен грани может быть v, v/vt, v/vt/vn или v//vn — индекс вершины всегда первый
            string token = parts[k].Split('/')[0];
            if (!int.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out int idx) || idx == 0)
                throw new FormatException($"Строка {lineNo}: некорректный индекс вершины \"{parts[k]}\"");

            int zeroBased = idx > 0 ? idx - 1 : vertexCount + idx;
            if (zeroBased < 0 || zeroBased >= vertexCount)
                throw new FormatException($"Строка {lineNo}: грань ссылается на несуществующую вершину {idx}");
            indices.Add(zeroBased);
        }
        return new Face(indices);
    }
}
