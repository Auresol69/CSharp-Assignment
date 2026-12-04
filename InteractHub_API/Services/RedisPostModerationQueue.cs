using StackExchange.Redis;

namespace InteractHub_API.Services;

public sealed class RedisPostModerationQueue : IPostModerationQueue
{
    private readonly IDatabase _database;
    private readonly string _streamKey;

    public RedisPostModerationQueue(IConnectionMultiplexer redis, IConfiguration configuration)
    {
        _database = redis.GetDatabase();
        _streamKey = configuration["RedisStreams:Moderation:StreamKey"]
            ?? "interacthub:posts:moderation:stream";
    }

    public async Task EnqueueAsync(string postId)
    {
        await _database.StreamAddAsync(
            _streamKey,
            new NameValueEntry[] { new("postId", postId) });
    }
}
