namespace Lab6.Rendering;

public enum RenderMode
{
    Wireframe,
    BackFaceCulling,
    Lighting,
}

public static class RenderModeNames
{
    public static string DisplayName(this RenderMode mode) => mode switch
    {
        RenderMode.Wireframe => "Каркас",
        RenderMode.BackFaceCulling => "Отсечение нелицевых граней",
        RenderMode.Lighting => "Освещение (плоское)",
        _ => throw new ArgumentOutOfRangeException(nameof(mode)),
    };
}
