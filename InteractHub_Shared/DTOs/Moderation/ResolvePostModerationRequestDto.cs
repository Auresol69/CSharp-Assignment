namespace InteractHub_Shared.DTOs.Moderation;

public sealed class ResolvePostModerationRequestDto
{
    public string Decision { get; set; } = string.Empty;
    public string? Reason { get; set; }
}
