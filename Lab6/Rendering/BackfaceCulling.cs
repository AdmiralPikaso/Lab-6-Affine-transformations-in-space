using Lab6.Geometry;

namespace Lab6.Rendering;

public static class BackfaceCulling
{
    public static Point3D FaceNormal(Face face, IList<Point3D> vertices)
    {
        ArgumentNullException.ThrowIfNull(face);
        ArgumentNullException.ThrowIfNull(vertices);
        return face.CrossNormal(vertices);
    }

    public static bool IsFrontFacing(Point3D normal, Point3D faceCenter, ViewInfo view)
    {
        ArgumentNullException.ThrowIfNull(normal);
        ArgumentNullException.ThrowIfNull(faceCenter);

        if (normal.Length < 1e-12)
            return true;

        Point3D toViewer = view.IsPerspective
            ? view.Eye - faceCenter
            : view.Direction;

        if (toViewer.Length < 1e-12)
            return true;

        return Point3D.Dot(normal, toViewer) > 1e-9;
    }
}
