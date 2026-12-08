using Lab6.Geometry;

namespace Lab6.Cameras;

public sealed class Camera
{
    private const double Epsilon = 1e-9;

    private Point3D position;
    private Point3D target;
    private double fieldOfViewDegrees;
    private double nearPlane;
    private double farPlane;

    public Camera(Point3D position = null, Point3D target = null, double fieldOfViewDegrees = 55)
    {
        this.position = (position ?? new Point3D(0, 0, 5)).Clone();
        this.target = (target ?? new Point3D(0, 0, 0)).Clone();

        if ((this.target - this.position).Length < Epsilon)
            this.target = this.position + new Point3D(0, 0, -1);

        FieldOfViewDegrees = fieldOfViewDegrees;
        nearPlane = 0.1;
        farPlane = 500;
    }

    public Point3D Position
    {
        get => position.Clone();
        set
        {
            if (value == null || !value.IsFinite)
                throw new ArgumentException("Положение камеры должно быть конечным.", nameof(value));
            if ((target - value).Length < Epsilon)
                throw new ArgumentException("Положение камеры не должно совпадать с точкой визирования.", nameof(value));
            position = value.Clone();
        }
    }

    public Point3D Target
    {
        get => target.Clone();
        set
        {
            if (value == null || !value.IsFinite)
                throw new ArgumentException("Точка визирования должна быть конечной.", nameof(value));
            if ((value - position).Length < Epsilon)
                throw new ArgumentException("Точка визирования не должна совпадать с камерой.", nameof(value));
            target = value.Clone();
        }
    }

    public Point3D Direction => (target - position).Normalized();

    public Point3D ViewDirection => -Direction;

    public double Distance => (target - position).Length;

    public double FieldOfViewDegrees
    {
        get => fieldOfViewDegrees;
        set
        {
            if (!double.IsFinite(value) || value <= 1 || value >= 179)
                throw new ArgumentOutOfRangeException(nameof(value),
                    "Поле зрения должно быть в диапазоне (1°; 179°).");
            fieldOfViewDegrees = value;
        }
    }

    public double NearPlane
    {
        get => nearPlane;
        set
        {
            if (!double.IsFinite(value) || value <= 0)
                throw new ArgumentOutOfRangeException(nameof(value), "Ближняя плоскость должна быть положительной.");
            if (value >= farPlane)
                throw new ArgumentOutOfRangeException(nameof(value),
                    "Ближняя плоскость должна быть меньше дальней.");
            nearPlane = value;
        }
    }

    public double FarPlane
    {
        get => farPlane;
        set
        {
            if (!double.IsFinite(value) || value <= nearPlane)
                throw new ArgumentOutOfRangeException(nameof(value),
                    "Дальняя плоскость должна быть больше ближней.");
            farPlane = value;
        }
    }

    public void SetPose(Point3D newPosition, Point3D viewDirection)
    {
        if (newPosition == null || !newPosition.IsFinite)
            throw new ArgumentException("Положение камеры должно быть конечным.", nameof(newPosition));
        if (viewDirection == null || !viewDirection.IsFinite || viewDirection.Length < Epsilon)
            throw new ArgumentException("Направление обзора не должно быть нулевым.", nameof(viewDirection));

        double distance = (target - newPosition).Length;
        if (distance < Epsilon)
            distance = 5.0;

        position = newPosition.Clone();
        target = newPosition + viewDirection.Normalized() * distance;
    }

    public void LookAt(Point3D newTarget)
    {
        Target = newTarget;
    }

    public void OrbitAround(Point3D pivot, double azimuthDegrees, double elevationDegrees, double distance)
    {
        if (pivot == null || !pivot.IsFinite)
            throw new ArgumentException("Центр вращения должен быть конечным.", nameof(pivot));
        if (!double.IsFinite(distance) || distance <= Epsilon)
            throw new ArgumentOutOfRangeException(nameof(distance), "Расстояние до объекта должно быть положительным.");

        position = OrbitPosition(pivot, azimuthDegrees, elevationDegrees, distance);
        target = pivot.Clone();
    }

    public void RotateAround(Point3D pivot, double deltaAzimuthDegrees, double deltaElevationDegrees = 0)
    {
        if (pivot == null || !pivot.IsFinite)
            throw new ArgumentException("Центр вращения должен быть конечным.", nameof(pivot));

        Point3D offset = position - pivot;
        double distance = offset.Length;
        if (distance < Epsilon)
            return;

        double elevation = Math.Asin(Math.Clamp(offset.Y / distance, -1, 1)) * 180.0 / Math.PI;
        double azimuth = Math.Atan2(offset.X, offset.Z) * 180.0 / Math.PI;

        OrbitAround(pivot,
            azimuth + deltaAzimuthDegrees,
            Math.Clamp(elevation + deltaElevationDegrees, -89.0, 89.0),
            distance);
    }

    public static Point3D OrbitPosition(
        Point3D pivot, double azimuthDegrees, double elevationDegrees, double distance)
    {
        if (pivot == null || !pivot.IsFinite)
            throw new ArgumentException("Центр вращения должен быть конечным.", nameof(pivot));
        if (!double.IsFinite(azimuthDegrees) || !double.IsFinite(elevationDegrees))
            throw new ArgumentOutOfRangeException(nameof(azimuthDegrees), "Углы должны быть конечными числами.");
        if (!double.IsFinite(distance) || distance <= Epsilon)
            throw new ArgumentOutOfRangeException(nameof(distance), "Расстояние до объекта должно быть положительным.");

        double azimuth = azimuthDegrees * Math.PI / 180.0;
        double elevation = Math.Clamp(elevationDegrees, -89.0, 89.0) * Math.PI / 180.0;
        double horizontal = distance * Math.Cos(elevation);

        return new Point3D(
            pivot.X + horizontal * Math.Sin(azimuth),
            pivot.Y + distance * Math.Sin(elevation),
            pivot.Z + horizontal * Math.Cos(azimuth));
    }

    public static Camera FromOrbit(
        Point3D target, double azimuthDegrees = 35, double elevationDegrees = 25,
        double distance = 5, double fieldOfViewDegrees = 55)
    {
        Point3D pivot = target ?? new Point3D(0, 0, 0);
        Point3D eye = OrbitPosition(pivot, azimuthDegrees, elevationDegrees, distance);
        return new Camera(eye, pivot, fieldOfViewDegrees);
    }

    public void GetBasis(out Point3D right, out Point3D up, out Point3D forward)
    {
        forward = Direction;

        Point3D worldUp = new Point3D(0, 1, 0);
        if (Math.Abs(Point3D.Dot(forward, worldUp)) > 0.999)
            worldUp = new Point3D(0, 0, 1);

        right = Point3D.Cross(forward, worldUp).Normalized();
        if (right.Length < Epsilon)
            right = new Point3D(1, 0, 0);

        up = Point3D.Cross(right, forward).Normalized();
    }

    public Matrix4 GetViewMatrix()
    {
        GetBasis(out Point3D right, out Point3D up, out Point3D forward);
        Point3D eye = position;

        var matrix = Matrix4.Identity();
        matrix[0, 0] = right.X;
        matrix[1, 0] = right.Y;
        matrix[2, 0] = right.Z;
        matrix[3, 0] = -Point3D.Dot(eye, right);

        matrix[0, 1] = up.X;
        matrix[1, 1] = up.Y;
        matrix[2, 1] = up.Z;
        matrix[3, 1] = -Point3D.Dot(eye, up);

        matrix[0, 2] = forward.X;
        matrix[1, 2] = forward.Y;
        matrix[2, 2] = forward.Z;
        matrix[3, 2] = -Point3D.Dot(eye, forward);

        return matrix;
    }

    public Matrix4 GetProjectionMatrix(double aspectRatio)
    {
        if (!double.IsFinite(aspectRatio) || aspectRatio <= 1e-6)
            throw new ArgumentOutOfRangeException(nameof(aspectRatio), "Соотношение сторон должно быть положительным.");

        double tanHalfFov = Math.Tan(fieldOfViewDegrees * Math.PI / 360.0);
        double depth = farPlane - nearPlane;

        var matrix = Matrix4.Identity();
        matrix[0, 0] = 1.0 / (tanHalfFov * aspectRatio);
        matrix[1, 1] = 1.0 / tanHalfFov;
        matrix[2, 2] = farPlane / depth;
        matrix[3, 2] = -farPlane * nearPlane / depth;

        matrix[2, 3] = 1.0;
        matrix[3, 3] = 0.0;
        return matrix;
    }

    public Matrix4 GetViewProjectionMatrix(double aspectRatio) =>
        GetViewMatrix() * GetProjectionMatrix(aspectRatio);

    public (double Azimuth, double Elevation) GetOrbitAngles(Point3D pivot)
    {
        Point3D offset = position - pivot;
        double distance = offset.Length;
        if (distance < Epsilon)
            return (0, 0);

        double azimuth = Math.Atan2(offset.X, offset.Z) * 180.0 / Math.PI;
        double elevation = Math.Asin(Math.Clamp(offset.Y / distance, -1, 1)) * 180.0 / Math.PI;
        return (azimuth, elevation);
    }

    public Point3D[] GetFrustumCorners(double depth, double aspectRatio)
    {
        if (!double.IsFinite(depth) || depth <= 0)
            return Array.Empty<Point3D>();
        if (!double.IsFinite(aspectRatio) || aspectRatio <= 0)
            aspectRatio = 1;

        GetBasis(out Point3D right, out Point3D up, out Point3D forward);
        double halfHeight = depth * Math.Tan(fieldOfViewDegrees * Math.PI / 360.0);
        double halfWidth = halfHeight * aspectRatio;
        Point3D center = position + forward * depth;

        return new[]
        {
            center - right * halfWidth - up * halfHeight,
            center + right * halfWidth - up * halfHeight,
            center + right * halfWidth + up * halfHeight,
            center - right * halfWidth + up * halfHeight,
        };
    }

    public override string ToString() =>
        $"Камера {position} → {target} ({fieldOfViewDegrees:0.#}°)";
}
