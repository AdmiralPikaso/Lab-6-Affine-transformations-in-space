using Lab6.Transformations;

namespace Lab6.Geometry;

public static class RevolutionBuilder
{
    public const int MinSegments = 3;
    public const int MaxSegments = 1024;

    public static Polyhedron Build(
        string name,
        IReadOnlyList<Point3D> generatrix,
        CoordinateAxis axis,
        int segments)
    {
        if (generatrix == null)
            throw new ArgumentNullException(nameof(generatrix));
        if (segments < MinSegments || segments > MaxSegments)
            throw new ArgumentOutOfRangeException(nameof(segments),
                $"Количество разбиений должно быть от {MinSegments} до {MaxSegments}.");

        int axisIndex = axis switch
        {
            CoordinateAxis.X => 0,
            CoordinateAxis.Y => 1,
            CoordinateAxis.Z => 2,
            _ => throw new ArgumentOutOfRangeException(nameof(axis)),
        };

        if (string.IsNullOrWhiteSpace(name))
            name = "Фигура вращения";

        var source = new List<Point3D>(generatrix.Count);
        foreach (Point3D point in generatrix)
        {
            if (point == null)
                throw new ArgumentException("Образующая содержит пустую точку.", nameof(generatrix));
            if (!point.IsFinite)
                throw new ArgumentException("Координаты точек образующей должны быть конечными числами.", nameof(generatrix));
            source.Add(point.Clone());
        }

        double scale = source.Count == 0
            ? 1
            : source.Max(p => Math.Max(Math.Abs(p.X), Math.Max(Math.Abs(p.Y), Math.Abs(p.Z))));
        double eps = 1e-9 * Math.Max(1, scale);

        var profile = new List<Point3D>();
        foreach (Point3D point in source)
            if (profile.Count == 0 || !SamePoint(profile[^1], point, eps))
                profile.Add(point);

        bool closed = profile.Count >= 3 && SamePoint(profile[0], profile[^1], eps);
        if (closed)
            profile.RemoveAt(profile.Count - 1);
        if (closed && profile.Count >= 2 && SamePoint(profile[0], profile[^1], eps))
            profile.RemoveAt(profile.Count - 1);

        if (closed && profile.Count < 3)
            closed = false;

        if (profile.Count < 2)
            throw new ArgumentException("Образующая должна содержать хотя бы две различные точки.", nameof(generatrix));

        double angleStep = 360.0 / segments;
        var rotations = new Matrix4[segments];
        for (int i = 0; i < segments; i++)
            rotations[i] = AffineTransformations.Rotation(axis, i * angleStep);

        var vertices = new List<Point3D>();
        var baseIndex = new int[profile.Count];
        var onAxis = new bool[profile.Count];

        for (int j = 0; j < profile.Count; j++)
        {
            Point3D point = profile[j];
            baseIndex[j] = vertices.Count;

            if (DistanceToAxis(point, axisIndex) <= eps)
            {
                onAxis[j] = true;
                vertices.Add(point.Clone());
            }
            else
            {
                onAxis[j] = false;
                for (int i = 0; i < segments; i++)
                    vertices.Add(rotations[i].Transform(point));
            }
        }

        int Vertex(int i, int j)
        {
            if (onAxis[j])
                return baseIndex[j];
            int ring = ((i % segments) + segments) % segments;
            return baseIndex[j] + ring;
        }

        var faces = new List<Face>();

        int segmentCount = closed ? profile.Count : profile.Count - 1;
        for (int j = 0; j < segmentCount; j++)
        {
            int j2 = (j + 1) % profile.Count;
            if (onAxis[j] && onAxis[j2])
                continue;

            for (int i = 0; i < segments; i++)
            {
                int a = Vertex(i, j);
                int b = Vertex(i + 1, j);
                int c = Vertex(i + 1, j2);
                int d = Vertex(i, j2);

                if (onAxis[j])
                    AddFace(faces, a, c, d);
                else if (onAxis[j2])
                    AddFace(faces, a, b, c);
                else
                    AddFace(faces, a, b, c, d);
            }
        }

        if (!closed)
        {
            int first = 0;
            int last = profile.Count - 1;

            bool firstSegmentIsCap =
                !onAxis[first] && onAxis[first + 1] &&
                SameAxisCoordinate(profile[first], profile[first + 1], axisIndex, eps);
            bool lastSegmentIsCap =
                !onAxis[last] && onAxis[last - 1] &&
                SameAxisCoordinate(profile[last], profile[last - 1], axisIndex, eps);

            if (!onAxis[first] && !firstSegmentIsCap)
                AddCap(first, atStart: true);
            if (!onAxis[last] && !lastSegmentIsCap)
                AddCap(last, atStart: false);
        }

        if (faces.Count == 0)
            throw new ArgumentException(
                "Образующая не образует ни одной грани (возможно, все точки лежат на оси).",
                nameof(generatrix));

        var model = new Polyhedron(name, vertices, faces);
       // OrientOutward(model);
        return model;

        void AddCap(int j, bool atStart)
        {
            var indices = new List<int>(segments);

            if (atStart)
            {
                indices.Add(Vertex(0, j));
                for (int i = segments - 1; i >= 1; i--)
                    indices.Add(Vertex(i, j));
            }
            else
            {
                for (int i = 0; i < segments; i++)
                    indices.Add(Vertex(i, j));
            }

            faces.Add(new Face(indices));
        }
    }

    private static void AddFace(List<Face> faces, params int[] indices)
    {
        if (indices.Distinct().Count() < 3)
            return;
        faces.Add(new Face(indices));
    }

    private static void OrientOutward(Polyhedron model)
    {
        double volume6 = 0;
        foreach (Face face in model.Faces)
        {
            Point3D a = model.Vertices[face.Indices[0]];
            for (int k = 1; k < face.Count - 1; k++)
            {
                Point3D b = model.Vertices[face.Indices[k]];
                Point3D c = model.Vertices[face.Indices[k + 1]];
                volume6 += Point3D.Dot(a, Point3D.Cross(b, c));
            }
        }

        double extent = model.Vertices.Count == 0 ? 1 : model.Vertices.Max(v => v.Length);
        double tolerance = 1e-12 * Math.Max(1, extent * extent * extent);

        if (volume6 < -tolerance)
        {
            foreach (Face face in model.Faces)
                face.Reverse();
        }
        else if (Math.Abs(volume6) <= tolerance)
        {
            model.OrientFacesOutward();
        }
    }

    private static bool SamePoint(Point3D a, Point3D b, double eps) =>
        Math.Abs(a.X - b.X) <= eps &&
        Math.Abs(a.Y - b.Y) <= eps &&
        Math.Abs(a.Z - b.Z) <= eps;

    private static bool SameAxisCoordinate(Point3D a, Point3D b, int axisIndex, double eps) =>
        Math.Abs(AxisCoordinate(a, axisIndex) - AxisCoordinate(b, axisIndex)) <= eps;

    private static double AxisCoordinate(Point3D p, int axisIndex) => axisIndex switch
    {
        0 => p.X,
        1 => p.Y,
        _ => p.Z,
    };

    private static double DistanceToAxis(Point3D p, int axisIndex) => axisIndex switch
    {
        0 => Math.Sqrt(p.Y * p.Y + p.Z * p.Z),
        1 => Math.Sqrt(p.X * p.X + p.Z * p.Z),
        _ => Math.Sqrt(p.X * p.X + p.Y * p.Y),
    };
}