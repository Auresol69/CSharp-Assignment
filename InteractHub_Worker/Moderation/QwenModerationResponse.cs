namespace InteractHub_Worker.Moderation;

public sealed class QwenModerationResponse
{
    public string Safety { get; set; } = string.Empty;
    public List<string> Categories { get; set; } = [];
}
