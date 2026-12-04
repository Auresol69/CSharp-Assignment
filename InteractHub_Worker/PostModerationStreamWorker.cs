using InteractHub_Shared.Data;
using InteractHub_Shared.Data.Entities;
using InteractHub_Worker.Moderation;
using Microsoft.EntityFrameworkCore;
using StackExchange.Redis;

namespace InteractHub_Worker;

public sealed class PostModerationStreamWorker(
    IServiceScopeFactory scopeFactory,
    IConnectionMultiplexer redis,
    IQwenModerationClient moderationClient,
    IConfiguration configuration,
    ILogger<PostModerationStreamWorker> logger) : BackgroundService
{
    private const int MaximumAttempts = 3;
    private readonly string _streamKey = configuration["RedisStreams:Moderation:StreamKey"]
        ?? "interacthub:posts:moderation:stream";
    private readonly string _groupName = configuration["RedisStreams:Moderation:GroupName"]
        ?? "interacthub-post-moderation-workers";
    private readonly string _consumerName = configuration["RedisStreams:Moderation:ConsumerName"]
        ?? "interacthub-post-moderation-worker";
    private readonly int _batchSize = configuration.GetValue("RedisStreams:Moderation:BatchSize", 10);
    private readonly int _idleDelayMs = configuration.GetValue("RedisStreams:Moderation:IdleDelayMs", 1000);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation(
            "Post moderation worker starting. Stream={Stream} Group={Group} Consumer={Consumer}",
            _streamKey,
            _groupName,
            _consumerName);

        await EnsureConsumerGroupAsync();

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var database = redis.GetDatabase();
                var entries = await database.StreamReadGroupAsync(
                    _streamKey,
                    _groupName,
                    _consumerName,
                    "0",
                    _batchSize);

                if (entries.Length == 0)
                {
                    entries = await database.StreamReadGroupAsync(
                        _streamKey,
                        _groupName,
                        _consumerName,
                        ">",
                        _batchSize);
                }

                if (entries.Length == 0)
                {
                    await Task.Delay(_idleDelayMs, stoppingToken);
                    continue;
                }

                foreach (var entry in entries)
                {
                    await ProcessEntryAsync(entry, stoppingToken);
                    await database.StreamAcknowledgeAsync(_streamKey, _groupName, entry.Id);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Post moderation stream processing failed; pending entries will be retried.");
                await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
            }
        }

        logger.LogInformation("Post moderation worker stopped.");
    }

    private async Task EnsureConsumerGroupAsync()
    {
        try
        {
            await redis.GetDatabase().StreamCreateConsumerGroupAsync(
                _streamKey,
                _groupName,
                "0-0",
                createStream: true);
        }
        catch (RedisServerException ex) when (ex.Message.Contains("BUSYGROUP", StringComparison.OrdinalIgnoreCase))
        {
            logger.LogDebug("Moderation consumer group {Group} already exists.", _groupName);
        }
    }

    private async Task ProcessEntryAsync(StreamEntry entry, CancellationToken cancellationToken)
    {
        var postId = GetField(entry, "postId");
        if (string.IsNullOrWhiteSpace(postId))
        {
            logger.LogWarning("Skipping moderation stream entry {EntryId} without a postId.", entry.Id);
            return;
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var post = await dbContext.Posts.FirstOrDefaultAsync(p => p.IdPost == postId, cancellationToken);
        if (post is null || post.ModerationStatus != PostModerationStatus.Pending)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(post.Content)
            && await dbContext.PostMedias.AnyAsync(media => media.PostId == postId, cancellationToken))
        {
            post.ModerationStatus = PostModerationStatus.NeedsReview;
            post.ModerationCategory = "image_not_moderated";
            post.ModerationReason = "Bài viết không có văn bản để kiểm duyệt; ảnh cần được admin xem xét.";
            post.ModeratedAt = DateTime.UtcNow;
            await dbContext.SaveChangesAsync(cancellationToken);
            return;
        }

        for (var attempt = 1; attempt <= MaximumAttempts; attempt++)
        {
            try
            {
                var result = await moderationClient.ModerateAsync(post.Content ?? string.Empty, cancellationToken);
                if (string.IsNullOrWhiteSpace(result.Safety)
                    || result.Categories is null)
                {
                    throw new InvalidOperationException("Moderation service response is incomplete.");
                }

                var decision = PostModerationPolicy.Evaluate(post.Content ?? string.Empty, result);
                post.ModerationStatus = decision.Status;
                post.ModerationCategory = decision.Category;
                post.ModerationReason = decision.Reason;
                post.ModeratedAt = DateTime.UtcNow;
                post.ModerationAttempts++;
                await dbContext.SaveChangesAsync(cancellationToken);

                logger.LogInformation(
                    "Post {PostId} moderation completed with status {Status}.",
                    post.IdPost,
                    post.ModerationStatus);
                return;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                post.ModerationAttempts++;
                if (attempt == MaximumAttempts)
                {
                    post.ModerationStatus = PostModerationStatus.NeedsReview;
                    post.ModerationCategory = "service_unavailable";
                    post.ModerationReason = "Không thể tự động kiểm duyệt; bài viết đang chờ admin xem xét.";
                    post.ModeratedAt = DateTime.UtcNow;
                    await dbContext.SaveChangesAsync(cancellationToken);
                    logger.LogError(ex, "Moderation failed after retries for post {PostId}.", post.IdPost);
                    return;
                }

                await dbContext.SaveChangesAsync(cancellationToken);
                logger.LogWarning(
                    ex,
                    "Moderation attempt {Attempt} failed for post {PostId}; retrying.",
                    attempt,
                    post.IdPost);
                await Task.Delay(TimeSpan.FromSeconds(attempt), cancellationToken);
            }
        }
    }

    private static string? GetField(StreamEntry entry, string fieldName)
    {
        foreach (var value in entry.Values)
        {
            if (value.Name == fieldName)
            {
                return value.Value;
            }
        }

        return null;
    }
}
