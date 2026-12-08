using Lab6.Geometry;

namespace Lab6.Rendering;

public enum CameraProjectionMode
{
    Parallel,
    Perspective,
}

public sealed class OrbitProjection : IViewProjection
{
    private readonly Matrix4 matrix;

    public OrbitProjection(
        CameraProjectionMode mode,
        double azimuthDegrees,
        double elevationDegrees,
        double distance = 6,
        Point3D target = null)
        : this(mode, DirectionFromAngles(azimuthDegrees, elevationDegrees), azimuthDegrees, elevationDegrees,
            distance, target)
    {
    }

    private OrbitProjection(
        CameraProjectionMode mode,
        Point3D viewDirection,
        double azimuthDegrees,
        double elevationDegrees,
        double distance,
        Point3D target)
    {
        if (!double.IsFinite(distance) || distance <= 1e-3)
            throw new ArgumentOutOfRangeException(nameof(distance), "Расстояние до камеры должно быть положительным.");

        Mode = mode;
        AzimuthDegrees = azimuthDegrees;
        ElevationDegrees = elevationDegrees;
        Distance = distance;
        Target = (target ?? new Point3D(0, 0, 0)).Clone();
        ViewDirection = viewDirection.Normalized();
        EyePosition = mode == CameraProjectionMode.Perspective
            ? Target + ViewDirection * Distance
            : null;

        matrix = BuildMatrix();
    }

    public CameraProjectionMode Mode { get; }

    public double AzimuthDegrees { get; }

    public double ElevationDegrees { get; }

    public double Distance { get; }

    public Point3D Target { get; }

    public Point3D ViewDirection { get; }

    public Point3D EyePosition { get; }

    public bool IsPerspective => Mode == CameraProjectionMode.Perspective;

    public string Name => IsPerspective
        ? $"Перспективная (d = {Distance:0.##}; азимут {AzimuthDegrees:0.#}°; высота {ElevationDegrees:0.#}°)"
        : $"Параллельная (азимут {AzimuthDegrees:0.#}°; высота {ElevationDegrees:0.#}°)";

    public static OrbitProjection FromViewVector(
        CameraProjectionMode mode,
        Point3D viewDirection,
        double distance = 6,
        Point3D target = null)
    {
        ArgumentNullException.ThrowIfNull(viewDirection);
        if (viewDirection.Length < 1e-9)
            throw new ArgumentException("Вектор обзора не должен быть нулевым.", nameof(viewDirection));

        Point3D unit = viewDirection.Normalized();
        double elevation = Math.Asin(Math.Clamp(unit.Z, -1, 1)) * 180.0 / Math.PI;
        double azimuth = Math.Atan2(unit.Y, unit.X) * 180.0 / Math.PI;
        return new OrbitProjection(mode, unit, azimuth, elevation, distance, target);
    }

    public static Point3D DirectionFromAngles(double azimuthDegrees, double elevationDegrees)
    {
        if (!double.IsFinite(azimuthDegrees) || !double.IsFinite(elevationDegrees))
            throw new ArgumentOutOfRangeException(nameof(azimuthDegrees), "Углы обзора должны быть конечными числами.");
        if (elevationDegrees < -90 || elevationDegrees > 90)
            throw new ArgumentOutOfRangeException(nameof(elevationDegrees), "Высота обзора должна быть от −90° до 90°.");

        double azimuth = azimuthDegrees * Math.PI / 180.0;
        double elevation = elevationDegrees * Math.PI / 180.0;
        double cosElevation = Math.Cos(elevation);

        return new Point3D(
            cosElevation * Math.Cos(azimuth),
            cosElevation * Math.Sin(azimuth),
            Math.Sin(elevation));
    }

    public Matrix4 GetMatrix() => matrix;

    private Matrix4 BuildMatrix()
    {
        Point3D forward = -ViewDirection;
        Point3D worldUp = Math.Abs(Point3D.Dot(forward, new Point3D(0, 1, 0))) > 0.999
            ? new Point3D(0, 0, 1)
            : new Point3D(0, 1, 0);

        Point3D right = Point3D.Cross(forward, worldUp).Normalized();
        if (right.Length < 1e-9)
            right = new Point3D(1, 0, 0);
        Point3D up = Point3D.Cross(right, forward).Normalized();

        Point3D origin = IsPerspective ? EyePosition : Target;

        var m = Matrix4.Identity();
        m[0, 0] = right.X;
        m[1, 0] = right.Y;
        m[2, 0] = right.Z;
        m[3, 0] = -Point3D.Dot(origin, right);

        m[0, 1] = up.X;
        m[1, 1] = up.Y;
        m[2, 1] = up.Z;
        m[3, 1] = -Point3D.Dot(origin, up);

        m[0, 2] = forward.X;
        m[1, 2] = forward.Y;
        m[2, 2] = forward.Z;
        m[3, 2] = -Point3D.Dot(origin, forward);

        if (IsPerspective)
        {
            m[0, 3] = forward.X / Distance;
            m[1, 3] = forward.Y / Distance;
            m[2, 3] = forward.Z / Distance;
            m[3, 3] = -Point3D.Dot(origin, forward) / Distance;
        }

        return m;
    }

    public override string ToString() => Name;
}
