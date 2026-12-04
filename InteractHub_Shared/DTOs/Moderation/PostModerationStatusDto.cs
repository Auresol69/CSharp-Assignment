namespace InteractHub_Shared.DTOs.Moderation;

public sealed class PostModerationStatusDto
{
    public string PostId { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? Category { get; set; }
    public string? Reason { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
