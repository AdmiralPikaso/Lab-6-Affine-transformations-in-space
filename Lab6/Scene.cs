using System.Drawing;
using Lab6.Cameras;
using Lab6.Geometry;
using Lab6.Lab9.Texturing;
using Lab6.Rendering;
using Lab6.Transformations;

namespace Lab6;


public class Scene
{
    private Polyhedron original;
    private IProjection projection = new CabinetProjection();
    private bool showAxes = true;
    private bool dashHiddenEdges = true;
    private RenderMode renderMode = RenderMode.Wireframe;
    private Point3D viewDirection = new Point3D(0, 0, 1);
    private bool showNormals;
    private double faceNormalLength = 0.35;
    private Point3D lightPosition = new Point3D(2.5, 3.0, 4.0);
    private Color objectColor = Color.FromArgb(72, 128, 200);
    private bool showVertexNormals;
    private bool zBufferDemo;
    private bool showCameraGizmo = true;
    private double cameraAspectRatio = 16.0 / 9.0;
    private Bitmap texture = TextureGenerator.Create(TexturePattern.Checkerboard);
    private TextureFiltering textureFiltering = TextureFiltering.Bilinear;

    private bool animationEnabled;
    private CoordinateAxis animationAxis = CoordinateAxis.Y;
    private double animationSpeedDegrees = 30;
    private double animationAngle;
    private Polyhedron animationBase;

    public bool ZBufferDemo
    {
        get => zBufferDemo;
        set
        {
            zBufferDemo = value;
            OnChanged();
        }
    }

    public Camera SceneCamera { get; }

    public bool ShowCameraGizmo
    {
        get => showCameraGizmo;
        set
        {
            showCameraGizmo = value;
            OnChanged();
        }
    }

    public double CameraAspectRatio
    {
        get => cameraAspectRatio;
        set
        {
            if (double.IsFinite(value) && value > 1e-6)
                cameraAspectRatio = value;
        }
    }

    public Polyhedron Model { get; private set; }


    public IProjection Projection
    {
        get => projection;
        set
        {
            projection = value ?? throw new ArgumentNullException(nameof(value));

            viewDirection = ViewInfo.FromProjection(projection).Direction;
            OnChanged();
        }
    }


    public bool ShowAxes
    {
        get => showAxes;
        set
        {
            showAxes = value;
            OnChanged();
        }
    }


    public bool DashHiddenEdges
    {
        get => dashHiddenEdges;
        set
        {
            dashHiddenEdges = value;
            OnChanged();
        }
    }

    public RenderMode RenderMode
    {
        get => renderMode;
        set
        {
            renderMode = value;
            OnChanged();
        }
    }

    public bool BackfaceCulling
    {
        get => renderMode == RenderMode.BackFaceCulling;
        set => RenderMode = value ? RenderMode.BackFaceCulling : RenderMode.Wireframe;
    }

    public bool TexturingEnabled
    {
        get => renderMode == RenderMode.Textured;
        set => RenderMode = value ? RenderMode.Textured : RenderMode.Wireframe;
    }

    public Bitmap Texture
    {
        get => texture;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            var copy = new Bitmap(value);
            Bitmap previous = texture;
            texture = copy;
            previous?.Dispose();
            OnChanged();
        }
    }

    public TextureFiltering TextureFiltering
    {
        get => textureFiltering;
        set
        {
            if (textureFiltering == value)
                return;
            textureFiltering = value;
            OnChanged();
        }
    }

    public Point3D ViewDirection
    {
        get => viewDirection;
        set
        {
            if (value == null || !value.IsFinite || value.Length < 1e-9)
                throw new ArgumentException("Вектор обзора должен быть ненулевым.", nameof(value));
            viewDirection = value.Normalized();
            OnChanged();
        }
    }

    public bool ShowNormals
    {
        get => showNormals;
        set
        {
            showNormals = value;
            OnChanged();
        }
    }

    public bool ShowFaceNormals
    {
        get => showNormals;
        set => ShowNormals = value;
    }

    public double FaceNormalLength
    {
        get => faceNormalLength;
        set
        {
            if (!double.IsFinite(value) || value <= 0)
                throw new ArgumentOutOfRangeException(nameof(value), "Длина нормали должна быть положительной.");
            faceNormalLength = Math.Clamp(value, 0.02, 5.0);
            OnChanged();
        }
    }

    public bool AnimationEnabled
    {
        get => animationEnabled;
        set
        {
            if (animationEnabled == value)
                return;

            animationEnabled = value;
            if (value)
            {
                animationBase = Model.Clone();
                animationAngle = 0;
            }
            OnChanged();
        }
    }

    public CoordinateAxis AnimationAxis
    {
        get => animationAxis;
        set
        {
            animationAxis = value;
            animationBase = Model.Clone();
            animationAngle = 0;
            OnChanged();
        }
    }

    public double AnimationSpeedDegrees
    {
        get => animationSpeedDegrees;
        set
        {
            if (!double.IsFinite(value))
                throw new ArgumentOutOfRangeException(nameof(value), "Скорость должна быть конечным числом.");
            animationSpeedDegrees = value;
            OnChanged();
        }
    }

    public double AnimationAngle => animationAngle;

    public void AdvanceAnimation(double seconds)
    {
        if (!animationEnabled || !double.IsFinite(seconds) || seconds <= 0)
            return;

        animationBase ??= Model.Clone();
        animationAngle = (animationAngle + animationSpeedDegrees * seconds) % 360.0;

        Point3D center = animationBase.Center();
        Matrix4 rotation = AffineTransformations.Translation(-center.X, -center.Y, -center.Z)
                         * AffineTransformations.Rotation(animationAxis, animationAngle)
                         * AffineTransformations.Translation(center.X, center.Y, center.Z);

        for (int i = 0; i < Model.Vertices.Count; i++)
            Model.Vertices[i] = rotation.Transform(animationBase.Vertices[i].Clone());

        OnChanged();
    }

    public void ResetAnimation()
    {
        animationAngle = 0;
        if (animationBase != null)
            Model = animationBase.Clone();
        OnChanged();
    }

    public Point3D LightPosition
    {
        get => lightPosition;
        set
        {
            if (value == null || !value.IsFinite)
                throw new ArgumentException("Координаты источника света должны быть конечными числами.", nameof(value));
            lightPosition = value.Clone();
            OnChanged();
        }
    }

    public Color ObjectColor
    {
        get => objectColor;
        set
        {
            if (objectColor == value)
                return;
            objectColor = value;
            OnChanged();
        }
    }

    public bool ShowVertexNormals
    {
        get => showVertexNormals;
        set
        {
            showVertexNormals = value;
            OnChanged();
        }
    }


    public event EventHandler Changed;

    public Scene()
    {
        SceneCamera = Camera.FromOrbit(
            new Point3D(0, 0, 0), azimuthDegrees: 35, elevationDegrees: 25, distance: 5.0);
        viewDirection = ViewInfo.FromProjection(projection).Direction;
        SetModel(PolyhedronFactory.Create(PolyhedronKind.Tetrahedron));
    }


    public void SetModel(Polyhedron polyhedron)
    {
        ArgumentNullException.ThrowIfNull(polyhedron);
        TextureMapper.EnsureTextureCoordinates(polyhedron);
        original = polyhedron.Clone();
        Model = polyhedron;
        animationBase = null;
        animationAngle = 0;
        OnChanged();
    }


    public void Reset()
    {
        Model = original.Clone();
        animationBase = null;
        animationAngle = 0;
        OnChanged();
    }


    public void Apply(Matrix4 matrix)
    {
        Model.Apply(matrix);
        animationBase = null;
        animationAngle = 0;
        OnChanged();
    }

    public void ResetCamera(double azimuthDegrees = 35, double elevationDegrees = 25)
    {
        Point3D center = Model.Center();
        double radius = Model.Vertices.Count == 0
            ? 1.0
            : Model.Vertices.Max(vertex => (vertex - center).Length);
        double distance = Math.Max(2.5, radius * 3.2);

        SceneCamera.Position = Camera.OrbitPosition(center, azimuthDegrees, elevationDegrees, distance);
        SceneCamera.Target = center;
        OnChanged();
    }


    public void Refresh() => OnChanged();

    protected virtual void OnChanged() => Changed?.Invoke(this, EventArgs.Empty);
}
