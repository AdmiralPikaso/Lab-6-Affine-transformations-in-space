using System.Globalization;
using System.Text;
using Lab6.Geometry;

namespace Lab6.IO;

public static class ObjSaver
{
    public static void Save(Polyhedron polyhedron, string path) =>
        File.WriteAllText(path, Write(polyhedron), new UTF8Encoding(false));


    public static string Write(Polyhedron polyhedron)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# " + polyhedron.Name);
        sb.AppendLine("o " + polyhedron.Name);

        foreach (Point3D v in polyhedron.Vertices)
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "v {0:R} {1:R} {2:R}", v.X, v.Y, v.Z));

        var uvIndices = new Dictionary<(double X, double Y), int>();
        var uvList = new List<Point2D>();
        foreach (Face face in polyhedron.Faces)
        {
            if (!HasValidTextureCoordinates(face))
                continue;

            foreach (Point2D uv in face.TextureCoordinates)
            {
                var key = (uv.X, uv.Y);
                if (!uvIndices.ContainsKey(key))
                {
                    uvIndices[key] = uvList.Count + 1;
                    uvList.Add(uv);
                }
            }
        }

        foreach (Point2D uv in uvList)
        {
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "vt {0:R} {1:R}", uv.X, uv.Y));
        }

        foreach (Face face in polyhedron.Faces)
        {
            if (HasValidTextureCoordinates(face))
            {
                sb.AppendLine("f " + string.Join(" ", face.Indices.Select((index, corner) =>
                {
                    Point2D uv = face.TextureCoordinates[corner];
                    int uvIndex = uvIndices[(uv.X, uv.Y)];
                    return $"{index + 1}/{uvIndex.ToString(CultureInfo.InvariantCulture)}";
                })));
            }
            else
            {
                sb.AppendLine("f " + string.Join(" ",
                    face.Indices.Select(i => (i + 1).ToString(CultureInfo.InvariantCulture))));
            }
        }

        return sb.ToString();
    }

    private static bool HasValidTextureCoordinates(Face face) =>
        face.HasTextureCoordinates && face.TextureCoordinates.All(uv => uv.IsFinite);
}
