using Lab6.Geometry;

namespace Lab6.Rendering;

public interface IViewProjection : IProjection
{
    Point3D ViewDirection { get; }

    Point3D EyePosition { get; }

    bool IsPerspective { get; }
}