namespace Lab6.Rendering;

public enum RenderMode
{
    Wireframe,
    BackFaceCulling,
    Lighting,
    ZBuffer,
    Gouraud,
    PhongToon,
    Camera,
}

public static class RenderModeNames
{
    public static string DisplayName(this RenderMode mode) => mode switch
    {
        RenderMode.Wireframe => "Каркас",
        RenderMode.BackFaceCulling => "Отсечение нелицевых граней",
        RenderMode.Lighting => "Освещение (плоское)",
        RenderMode.ZBuffer => "Z-буфер",
        RenderMode.Gouraud => "Гуро — Ламберт",
        RenderMode.PhongToon => "Фонг — туншейдинг",
        RenderMode.Camera => "Камера (перспектива)",
        _ => throw new ArgumentOutOfRangeException(nameof(mode)),
    };
}
