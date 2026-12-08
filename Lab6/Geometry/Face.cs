namespace Lab6.Geometry;


public class Face
{
    public List<int> Indices { get; }

    public Face(params int[] indices)
        : this((IEnumerable<int>)indices)
    {
    }

    public Face(IEnumerable<int> indices)
    {
        Indices = new List<int>(indices);
        if (Indices.Count < 3)
            throw new ArgumentException("У грани должно быть хотя бы 3 вершины", nameof(indices));
    }

    public int Count => Indices.Count;


    public Point3D Center(IList<Point3D> vertices)
    {
        double x = 0, y = 0, z = 0;
        foreach (int i in Indices)
        {
            x += vertices[i].X;
            y += vertices[i].Y;
            z += vertices[i].Z;
        }
        return new Point3D(x / Count, y / Count, z / Count);
    }

    public Point3D Normal(IList<Point3D> vertices)
    {
        double nx = 0, ny = 0, nz = 0;
        for (int k = 0; k < Count; k++)
        {
            Point3D a = vertices[Indices[k]];
            Point3D b = vertices[Indices[(k + 1) % Count]];
            nx += (a.Y - b.Y) * (a.Z + b.Z);
            ny += (a.Z - b.Z) * (a.X + b.X);
            nz += (a.X - b.X) * (a.Y + b.Y);
        }

        var normal = new Point3D(nx, ny, nz);
        double length = normal.Length;
        return length < 1e-12 ? new Point3D(0, 0, 0) : normal / length;
    }

    public Point3D CrossNormal(IList<Point3D> vertices)
    {
        ArgumentNullException.ThrowIfNull(vertices);
        if (Count < 3)
            return new Point3D(0, 0, 0);

        Point3D a = vertices[Indices[0]];
        Point3D b = vertices[Indices[1]];
        Point3D c = vertices[Indices[2]];
        Point3D normal = Point3D.Cross(b - a, c - a).Normalized();

        return normal.Length < 1e-9 ? Normal(vertices) : normal;
    }

    
    public Point3D NormalOutward(IList<Point3D> vertices, Point3D objectCenter)
    {
        Point3D normal = Normal(vertices);
        Point3D outward = Center(vertices) - objectCenter;
        return Point3D.Dot(normal, outward) < 0 ? -normal : normal;
    }

   
    public void Reverse() => Indices.Reverse();

    public Face Clone() => new Face(Indices);

    public override string ToString() => "f " + string.Join(" ", Indices);
}
