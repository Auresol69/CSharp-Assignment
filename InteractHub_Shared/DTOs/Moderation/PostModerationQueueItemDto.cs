namespace InteractHub_Shared.DTOs.Moderation;

public sealed class PostModerationQueueItemDto
{
    public string PostId { get; set; } = string.Empty;
    public string? Content { get; set; }
    public string? AuthorId { get; set; }
    public string? AuthorName { get; set; }
    public string? AuthorAvatarUrl { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? Category { get; set; }
    public string? Reason { get; set; }
    public DateTime CreatedAt { get; set; }
    public int ModerationAttempts { get; set; }
}
