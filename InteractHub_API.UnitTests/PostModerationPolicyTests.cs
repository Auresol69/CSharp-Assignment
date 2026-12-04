using InteractHub_Shared.Data.Entities;
using InteractHub_Worker.Moderation;

namespace InteractHub_API.UnitTests;

public class PostModerationPolicyTests
{
    [Fact]
    public void Evaluate_ApprovesSafeContentWithoutSpamIndicators()
    {
        var result = PostModerationPolicy.Evaluate(
            "Chia sẻ một bài viết về lập trình.",
            new QwenModerationResponse { Safety = "Safe" });

        Assert.Equal(PostModerationStatus.Approved, result.Status);
    }

    [Fact]
    public void Evaluate_RejectsUnsafeViolentContent()
    {
        var result = PostModerationPolicy.Evaluate(
            "Nội dung đe dọa.",
            new QwenModerationResponse
            {
                Safety = "Unsafe",
                Categories = ["Violent"]
            });

        Assert.Equal(PostModerationStatus.Rejected, result.Status);
        Assert.Equal("violence", result.Category);
    }

    [Fact]
    public void Evaluate_SendsBroadUnethicalCategoryToReview()
    {
        var result = PostModerationPolicy.Evaluate(
            "Nội dung có thể xúc phạm.",
            new QwenModerationResponse
            {
                Safety = "Unsafe",
                Categories = ["Unethical Acts"]
            });

        Assert.Equal(PostModerationStatus.NeedsReview, result.Status);
    }

    [Fact]
    public void Evaluate_SendsOutOfScopeUnsafeCategoriesToReview()
    {
        var result = PostModerationPolicy.Evaluate(
            "Nội dung được đánh dấu có chứa thông tin cá nhân.",
            new QwenModerationResponse
            {
                Safety = "Unsafe",
                Categories = ["PII"]
            });

        Assert.Equal(PostModerationStatus.NeedsReview, result.Status);
    }

    [Fact]
    public void Evaluate_SendsControversialContentToReview()
    {
        var result = PostModerationPolicy.Evaluate(
            "Nội dung phụ thuộc ngữ cảnh.",
            new QwenModerationResponse { Safety = "Controversial" });

        Assert.Equal(PostModerationStatus.NeedsReview, result.Status);
    }

    [Theory]
    [InlineData("Đầu tư lợi nhuận cam kết 100%, liên hệ để nhận thưởng.")]
    [InlineData("Xem https://a.example https://b.example https://c.example")]
    public void Evaluate_SendsSpamIndicatorsToReview(string content)
    {
        var result = PostModerationPolicy.Evaluate(
            content,
            new QwenModerationResponse { Safety = "Safe" });

        Assert.Equal(PostModerationStatus.NeedsReview, result.Status);
        Assert.Equal("spam_scam", result.Category);
    }
}
