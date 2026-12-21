namespace MapifyBackend.Media;

public class MediaOptions
{
    public string Root { get; set; } = Path.Combine(AppContext.BaseDirectory, "media");
    public long MaxFileBytes { get; set; } = 10 * 1024 * 1024;
    public int MaxWidth { get; set; } = 8192;
    public int MaxHeight { get; set; } = 8192;
    public int LayoutCanvasWidth { get; set; } = 1280;
    public int LayoutCanvasHeight { get; set; } = 840;
}
