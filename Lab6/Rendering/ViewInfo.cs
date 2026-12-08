using Lab6.Geometry;

namespace Lab6.Rendering;

public readonly struct ViewInfo
{
    public ViewInfo(Point3D direction, Point3D eye, bool isPerspective)
    {
        if (direction == null || direction.Length < 1e-12)
            throw new ArgumentException("Вектор обзора не должен быть нулевым.", nameof(direction));
        if (isPerspective && eye == null)
            throw new ArgumentException("Для перспективной проекции нужен глаз наблюдателя.", nameof(eye));

        Direction = direction.Normalized();
        Eye = isPerspective ? eye : null;
        IsPerspective = isPerspective;
    }

    public Point3D Direction { get; }

    public Point3D Eye { get; }

    public bool IsPerspective { get; }

    public static ViewInfo FromProjection(IProjection projection)
    {
        ArgumentNullException.ThrowIfNull(projection);

        if (projection is IViewProjection view)
            return new ViewInfo(view.ViewDirection, view.EyePosition, view.IsPerspective);

        Matrix4 matrix = projection.GetMatrix();

        var firstAxis = new Point3D(matrix[0, 0], matrix[1, 0], matrix[2, 0]);
        var secondAxis = new Point3D(matrix[0, 1], matrix[1, 1], matrix[2, 1]);
        Point3D direction = Point3D.Cross(firstAxis, secondAxis);
        if (direction.Length < 1e-12)
            direction = new Point3D(0, 0, 1);

        bool isPerspective = Math.Abs(matrix[2, 3]) > 1e-12;
        Point3D eye = isPerspective ? new Point3D(0, 0, -1.0 / matrix[2, 3]) : null;
        return new ViewInfo(direction, eye, isPerspective);
    }
}