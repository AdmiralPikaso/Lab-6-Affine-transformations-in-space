using Lab6.Geometry;
using System.Reflection;

namespace Lab6.Lab9.Texturing;

public static class TextureMapper
{
    private const double Epsilon = 1e-12;

    public static void EnsureTextureCoordinates(Polyhedron polyhedron)
    {
        ArgumentNullException.ThrowIfNull(polyhedron);
        foreach (Face face in polyhedron.Faces)
        {
            if (!face.HasTextureCoordinates)
                AssignFaceTextureCoordinates(face, polyhedron.Vertices);
        }
    }

    public static void AssignTextureCoordinates(Polyhedron polyhedron)
    {
        ArgumentNullException.ThrowIfNull(polyhedron);
        foreach (Face face in polyhedron.Faces)
            AssignFaceTextureCoordinates(face, polyhedron.Vertices);
    }

    public static void AssignFaceTextureCoordinates(Face face, IList<Point3D> vertices)
    {
        ArgumentNullException.ThrowIfNull(face);
        ArgumentNullException.ThrowIfNull(vertices);

        Point3D normal = face.Normal(vertices);
        if (normal.Length < 1e-9)
            normal = new Point3D(0, 0, 1);
        normal = normal.Normalized();

        Point3D center = face.Center(vertices);
        Point3D uAxis = FindTangentAxis(face, vertices, normal);
        Point3D vAxis = Point3D.Cross(normal, uAxis).Normalized();
        if (vAxis.Length < 1e-9)
            vAxis = FindAnyPerpendicular(normal);

        var localU = new double[face.Count];
        var localV = new double[face.Count];
        double minU = double.PositiveInfinity, maxU = double.NegativeInfinity;
        double minV = double.PositiveInfinity, maxV = double.NegativeInfinity;

        for (int k = 0; k < face.Count; k++)
        {
            Point3D relative = vertices[face.Indices[k]] - center;
            localU[k] = Point3D.Dot(relative, uAxis);
            localV[k] = Point3D.Dot(relative, vAxis);
            minU = Math.Min(minU, localU[k]);
            maxU = Math.Max(maxU, localU[k]);
            minV = Math.Min(minV, localV[k]);
            maxV = Math.Max(maxV, localV[k]);
        }

        double spanU = maxU - minU;
        double spanV = maxV - minV;

        var coordinates = new Point2D[face.Count];
        for (int k = 0; k < face.Count; k++)
        {
            double u = spanU > Epsilon ? (localU[k] - minU) / spanU : 0.5;
            double v = spanV > Epsilon ? (localV[k] - minV) / spanV : 0.5;
            coordinates[k] = new Point2D(u, v);
        }

        face.SetTextureCoordinates(coordinates);
    }

    private static Point3D FindTangentAxis(Face face, IList<Point3D> vertices, Point3D normal)
    {
        for (int k = 0; k < face.Count; k++)
        {
            Point3D a = vertices[face.Indices[k]];
            Point3D b = vertices[face.Indices[(k + 1) % face.Count]];
            Point3D edge = b - a;
            Point3D tangent = edge - normal * Point3D.Dot(edge, normal);
            if (tangent.Length > 1e-9)
                return tangent.Normalized();
        }
        return FindAnyPerpendicular(normal);
    }

    private static Point3D FindAnyPerpendicular(Point3D normal)
    {
        Point3D helper = Math.Abs(normal.X) < 0.9
            ? new Point3D(1, 0, 0)
            : new Point3D(0, 1, 0);
        return Point3D.Cross(normal, helper).Normalized();
    }
}
