namespace Lab6.Geometry;


public class Face
{
    public List<int> Indices { get; }

    public List<Point2D> TextureCoordinates { get; }

    public bool HasTextureCoordinates =>
        TextureCoordinates.Count == Indices.Count && TextureCoordinates.Count > 0;

    public Face(params int[] indices)
        : this((IEnumerable<int>)indices)
    {
    }

    public Face(IEnumerable<int> indices)
        : this(indices, null)
    {
    }

    public Face(IEnumerable<int> indices, IEnumerable<Point2D> textureCoordinates)
    {
        Indices = new List<int>(indices);
        if (Indices.Count < 3)
            throw new ArgumentException("У грани должно быть хотя бы 3 вершины", nameof(indices));

        TextureCoordinates = textureCoordinates == null
            ? new List<Point2D>()
            : new List<Point2D>(textureCoordinates);

        if (TextureCoordinates.Count != 0 && TextureCoordinates.Count != Indices.Count)
            throw new ArgumentException(
                "Число текстурных координат должно совпадать с числом вершин грани",
                nameof(textureCoordinates));
    }

    public int Count => Indices.Count;

    public Point2D TextureCoordinateAt(int corner)
    {
        if (!HasTextureCoordinates)
            throw new InvalidOperationException("Для грани не заданы текстурные координаты");
        return TextureCoordinates[corner];
    }

    public void SetTextureCoordinates(IEnumerable<Point2D> textureCoordinates)
    {
        ArgumentNullException.ThrowIfNull(textureCoordinates);
        var values = new List<Point2D>(textureCoordinates);
        if (values.Count != Indices.Count)
            throw new ArgumentException(
                "Число текстурных координат должно совпадать с числом вершин грани",
                nameof(textureCoordinates));

        TextureCoordinates.Clear();
        TextureCoordinates.AddRange(values);
    }

    public void ClearTextureCoordinates() => TextureCoordinates.Clear();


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
        return new Point3D(nx, ny, nz).Normalized();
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


    public void Reverse()
    {
        Indices.Reverse();
        if (HasTextureCoordinates)
            TextureCoordinates.Reverse();
    }

    public Face Clone() => TextureCoordinates.Count == 0
        ? new Face(Indices)
        : new Face(Indices, TextureCoordinates);

    public override string ToString() => "f " + string.Join(" ", Indices);
}
