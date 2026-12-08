using Lab6.Geometry;
using Lab6.Rendering;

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

  
    public Polyhedron Model { get; private set; }

    
    public IProjection Projection
    {
        get => projection;
        set
        {
            projection = value ?? throw new ArgumentNullException(nameof(value));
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

    /// <summary>Способ отрисовки: каркас или отсечение нелицевых граней.</summary>
    public RenderMode RenderMode
    {
        get => renderMode;
        set
        {
            renderMode = value;
            OnChanged();
        }
    }

    /// <summary>
    /// Вектор обзора для параллельного отсечения: направлен от объекта
    /// к наблюдателю. Хранится нормализованным.
    /// </summary>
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

    
    public event EventHandler Changed;

    public Scene()
    {
        SetModel(PolyhedronFactory.Create(PolyhedronKind.Tetrahedron));
    }

    
    public void SetModel(Polyhedron polyhedron)
    {
        ArgumentNullException.ThrowIfNull(polyhedron);
        original = polyhedron.Clone();
        Model = polyhedron;
        OnChanged();
    }


    public void Reset()
    {
        Model = original.Clone();
        OnChanged();
    }

    
    public void Apply(Matrix4 matrix)
    {
        Model.Apply(matrix);
        OnChanged();
    }

   
    public void Refresh() => OnChanged();

    protected virtual void OnChanged() => Changed?.Invoke(this, EventArgs.Empty);
}
