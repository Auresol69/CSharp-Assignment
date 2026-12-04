using InteractHub_Shared.Data.Entities;
using InteractHub_Shared.DTOs.Posts;
using InteractHub_Shared.DTOs.Moderation;

namespace InteractHub_API.Services;

public interface IPostService
{
    Task<List<Post>> GetPostsAsync(DateTime? lastTimestamp, int limit);

    Task<Post> GetPostByIdAsync(string postId, string requesterId, bool isAdmin);

    Task<PostModerationStatusDto> GetModerationStatusAsync(string postId, string userId);

    Task<Post> CreatePostAsync(string userId, CreatePostRequestDto request);

    Task DeletePostAsync(string postId);

    Task<Post> RepostAsync(string userId, string parentPostId, string? content);
}

