namespace Lab6.Rendering;

public enum RenderMode
{
    Wireframe,
    BackFaceCulling,
}

public static class RenderModeNames
{
    public static string DisplayName(this RenderMode mode) => mode switch
    {
        RenderMode.Wireframe => "Каркас",
        RenderMode.BackFaceCulling => "Отсечение нелицевых граней",
        _ => throw new ArgumentOutOfRangeException(nameof(mode)),
    };
}
