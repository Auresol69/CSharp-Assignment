using InteractHub_Shared.DTOs.Moderation;

namespace InteractHub_API.Services;

public interface IPostModerationAdminService
{
    Task<IReadOnlyList<PostModerationQueueItemDto>> GetQueueAsync();

    Task ResolveAsync(string postId, string adminUserId, ResolvePostModerationRequestDto request);
}
