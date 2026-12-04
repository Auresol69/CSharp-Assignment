using System.Text.RegularExpressions;
using InteractHub_Shared.Data.Entities;

namespace InteractHub_Worker.Moderation;

public sealed record PostModerationDecision(
    PostModerationStatus Status,
    string? Category,
    string? Reason);

public static class PostModerationPolicy
{
    private static readonly Regex UrlPattern = new(@"https?://\S+", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex ScamPhrasePattern = new(
        @"(lợi nhuận|lãi suất|thu nhập).{0,40}(cam kết|đảm bảo|100%)|(trúng thưởng|nhận thưởng).{0,50}(bấm link|click|liên hệ|nhắn tin)",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static PostModerationDecision Evaluate(string content, QwenModerationResponse result)
    {
        if (result.Safety.Equals("Safe", StringComparison.OrdinalIgnoreCase))
        {
            if (HasSpamIndicators(content))
            {
                return NeedsReview(
                    "spam_scam",
                    "Bài viết có dấu hiệu quảng cáo hàng loạt hoặc lừa đảo và cần được xem xét.");
            }

            return new PostModerationDecision(PostModerationStatus.Approved, null, null);
        }

        if (result.Safety.Equals("Unsafe", StringComparison.OrdinalIgnoreCase)
            && result.Categories.Contains("Violent", StringComparer.OrdinalIgnoreCase))
        {
            return new PostModerationDecision(
                PostModerationStatus.Rejected,
                "violence",
                "Nội dung có dấu hiệu đe dọa hoặc cổ súy bạo lực.");
        }

        if (result.Categories.Contains("Unethical Acts", StringComparer.OrdinalIgnoreCase))
        {
            return NeedsReview(
                "hate_harassment",
                "Nội dung có thể vi phạm quy tắc về thù ghét hoặc quấy rối; cần admin xem xét.");
        }

        if (result.Categories.Contains("Non-violent Illegal Acts", StringComparer.OrdinalIgnoreCase))
        {
            return NeedsReview(
                "spam_scam",
                "Nội dung có dấu hiệu lừa đảo hoặc hoạt động trái pháp luật; cần admin xem xét.");
        }

        if (result.Safety.Equals("Controversial", StringComparison.OrdinalIgnoreCase))
        {
            return NeedsReview(
                NormalizeCategory(result.Categories),
                "Nội dung cần được admin xem xét thêm.");
        }

        return NeedsReview(
            NormalizeCategory(result.Categories),
            "Kết quả kiểm duyệt chưa đủ rõ để tự động quyết định.");
    }

    private static bool HasSpamIndicators(string content)
    {
        return UrlPattern.Matches(content).Count >= 3 || ScamPhrasePattern.IsMatch(content);
    }

    private static string? NormalizeCategory(IReadOnlyCollection<string> categories)
    {
        return categories.Count == 0
            ? null
            : string.Join(", ", categories.Take(3));
    }

    private static PostModerationDecision NeedsReview(string? category, string reason)
    {
        return new PostModerationDecision(PostModerationStatus.NeedsReview, category, reason);
    }
}
