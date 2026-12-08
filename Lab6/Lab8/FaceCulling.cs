using Lab6.Advanced;
using Lab6.Geometry;
using Lab6.Rendering;
using Lab6.Transformations;

namespace Lab6.Lab8;

/// <summary>
/// Отсечение нелицевых граней. Нормаль грани вычисляется методом Ньюэла
/// и направлена наружу благодаря порядку обхода вершин (у корректно
/// ориентированной модели). Ориентация по центру тела не используется,
/// потому что она неверна для невыпуклых тел (например, тора).
/// </summary>
public static class FaceCulling
{
    private const double Epsilon = 1e-9;

    /// <summary>
    /// Проверка для параллельной проекции: viewDirection — вектор от объекта
    /// к наблюдателю. Грань видна, если её внешняя нормаль смотрит на наблюдателя.
    /// </summary>
    public static bool IsFrontFacing(
        Face face, IList<Point3D> vertices, Point3D objectCenter, Point3D viewDirection)
    {
        ArgumentNullException.ThrowIfNull(face);
        ArgumentNullException.ThrowIfNull(vertices);
        ArgumentNullException.ThrowIfNull(viewDirection);

        Point3D normal = face.NormalOutward(vertices, objectCenter);
        return Point3D.Dot(normal, viewDirection.Normalized()) > Epsilon;
    }

    /// <summary>
    /// Проверка для перспективной проекции: смотрим из точки eye на центр грани.
    /// </summary>
    public static bool IsFrontFacingFromPoint(
        Face face, IList<Point3D> vertices, Point3D objectCenter, Point3D eye)
    {
        ArgumentNullException.ThrowIfNull(face);
        ArgumentNullException.ThrowIfNull(vertices);
        ArgumentNullException.ThrowIfNull(eye);

        Point3D normal = face.NormalOutward(vertices, objectCenter);
        Point3D toEye = (eye - face.Center(vertices)).Normalized();
        return Point3D.Dot(normal, toEye) > Epsilon;
    }

    public static int CountFrontFaces(
        Polyhedron polyhedron, Point3D viewDirection)
    {
        ArgumentNullException.ThrowIfNull(polyhedron);
        Point3D center = polyhedron.Center();
        return polyhedron.Faces.Count(face =>
            IsFrontFacing(face, polyhedron.Vertices, center, viewDirection));
    }
}
