using Lab6.Geometry;

namespace Lab6.Lab9;

/// <summary>
/// Нормали к вершинам (пункт 1). Вычисляются усреднением внешних нормалей
/// смежных граней с весом площади: чем больше грань, тем сильнее её вклад.
/// Нормали пересчитываются по текущей геометрии, поэтому аффинные
/// преобразования объекта учитываются автоматически.
/// </summary>
public static class VertexNormals
{
    public static Point3D[] Compute(Polyhedron polyhedron)
    {
        ArgumentNullException.ThrowIfNull(polyhedron);

        var accumulated = new Point3D[polyhedron.Vertices.Count];
        for (int i = 0; i < accumulated.Length; i++)
            accumulated[i] = new Point3D(0, 0, 0);

        Point3D center = polyhedron.Center();
        foreach (Face face in polyhedron.Faces)
        {
            Point3D normal = AreaNormal(face, polyhedron.Vertices, center);
            foreach (int index in face.Indices)
                accumulated[index] = accumulated[index] + normal;
        }

        for (int i = 0; i < accumulated.Length; i++)
            accumulated[i] = accumulated[i].Normalized();

        return accumulated;
    }

    /// <summary>
    /// Ненормированная нормаль Ньюэла: её длина пропорциональна площади грани,
    /// а направление разворачивается наружу относительно центра тела.
    /// </summary>
    private static Point3D AreaNormal(Face face, IList<Point3D> vertices, Point3D objectCenter)
    {
        double nx = 0, ny = 0, nz = 0;
        for (int k = 0; k < face.Count; k++)
        {
            Point3D a = vertices[face.Indices[k]];
            Point3D b = vertices[face.Indices[(k + 1) % face.Count]];
            nx += (a.Y - b.Y) * (a.Z + b.Z);
            ny += (a.Z - b.Z) * (a.X + b.X);
            nz += (a.X - b.X) * (a.Y + b.Y);
        }

        var normal = new Point3D(nx, ny, nz);
        Point3D outward = face.Center(vertices) - objectCenter;
        return Point3D.Dot(normal, outward) < 0 ? -normal : normal;
    }
}
