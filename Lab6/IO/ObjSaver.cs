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

        foreach (Face face in polyhedron.Faces)
            sb.AppendLine("f " + string.Join(" ", face.Indices.Select(i => (i + 1).ToString(CultureInfo.InvariantCulture))));

        return sb.ToString();
    }
}
