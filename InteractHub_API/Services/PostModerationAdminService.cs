using InteractHub_Shared.Data;
using InteractHub_Shared.Data.Entities;
using InteractHub_Shared.DTOs.Moderation;
using Microsoft.EntityFrameworkCore;

namespace InteractHub_API.Services;

public sealed class PostModerationAdminService(AppDbContext dbContext) : IPostModerationAdminService
{
    public async Task<IReadOnlyList<PostModerationQueueItemDto>> GetQueueAsync()
    {
        var posts = await dbContext.Posts
            .AsNoTracking()
            .Where(post => post.ModerationStatus == PostModerationStatus.NeedsReview)
            .Include(post => post.TaiKhoan)
            .OrderBy(post => post.CreatedAt)
            .Take(100)
            .ToListAsync();

        return posts.Select(post => new PostModerationQueueItemDto
            {
                PostId = post.IdPost,
                Content = post.Content,
                AuthorId = post.IdTaiKhoan,
                AuthorName = post.TaiKhoan == null ? null : post.TaiKhoan.TenTaiKhoan,
                AuthorAvatarUrl = post.TaiKhoan == null ? null : post.TaiKhoan.AvatarUrl,
                Status = post.ModerationStatus.ToString(),
                Category = post.ModerationCategory,
                Reason = post.ModerationReason,
                CreatedAt = post.CreatedAt,
                ModerationAttempts = post.ModerationAttempts
            })
            .ToList();
    }

    public async Task ResolveAsync(
        string postId,
        string adminUserId,
        ResolvePostModerationRequestDto request)
    {
        if (string.IsNullOrWhiteSpace(postId))
        {
            throw new ArgumentException("PostId không hợp lệ.", nameof(postId));
        }

        if (string.IsNullOrWhiteSpace(adminUserId))
        {
            throw new UnauthorizedAccessException("Không xác định được admin hiện tại.");
        }

        if (!Enum.TryParse<PostModerationStatus>(request.Decision, true, out var decision)
            || decision is not (PostModerationStatus.Approved or PostModerationStatus.Rejected))
        {
            throw new ArgumentException("Decision phải là Approved hoặc Rejected.", nameof(request));
        }

        var post = await dbContext.Posts.FirstOrDefaultAsync(item => item.IdPost == postId)
            ?? throw new KeyNotFoundException($"Không tìm thấy post '{postId}'.");

        if (post.ModerationStatus != PostModerationStatus.NeedsReview)
        {
            throw new InvalidOperationException("Bài viết này không còn chờ admin xem xét.");
        }

        post.ModerationStatus = decision;
        post.ModeratedByUserId = adminUserId;
        post.ModeratedAt = DateTime.UtcNow;
        post.ModerationReason = string.IsNullOrWhiteSpace(request.Reason)
            ? decision == PostModerationStatus.Approved
                ? "Đã được admin duyệt."
                : "Đã bị admin từ chối."
            : request.Reason.Trim();

        await dbContext.SaveChangesAsync();
    }
}
