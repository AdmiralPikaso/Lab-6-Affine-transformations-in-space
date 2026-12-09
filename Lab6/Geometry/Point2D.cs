namespace Lab6.Geometry;

public readonly struct Point2D : IEquatable<Point2D>
{
    public Point2D(double x, double y)
    {
        X = x;
        Y = y;
    }

    public double X { get; }

    public double Y { get; }

    public bool IsFinite => double.IsFinite(X) && double.IsFinite(Y);

    public static Point2D operator +(Point2D a, Point2D b) =>
        new(a.X + b.X, a.Y + b.Y);

    public static Point2D operator -(Point2D a, Point2D b) =>
        new(a.X - b.X, a.Y - b.Y);

    public static Point2D operator *(Point2D a, double k) =>
        new(a.X * k, a.Y * k);

    public static Point2D operator *(double k, Point2D a) => a * k;

    public static Point2D Lerp(Point2D a, Point2D b, double t) =>
        new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);

    public bool Equals(Point2D other) => X.Equals(other.X) && Y.Equals(other.Y);

    public override bool Equals(object obj) => obj is Point2D other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(X, Y);

    public override string ToString() =>
        FormattableString.Invariant($"({X:0.####}; {Y:0.####})");
}