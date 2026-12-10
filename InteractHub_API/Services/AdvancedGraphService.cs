using Neo4j.Driver;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using InteractHub_Shared.DTOs.Posts;

public interface IAdvancedGraphService
{
    Task<List<RecommendedPostDto>> GetPersonalizedRecommendationsAsync(string userId, int page, int pageSize);

    Task<List<string>> GetPostIdsByHashtagAsync(string tagName, int page, int pageSize);

    /// <summary>
    /// Tạo hoặc cập nhật node User trong Neo4j (idempotent qua MERGE).
    /// </summary>
    Task SyncUserNodeAsync(string userId);

    /// <summary>
    /// Tạo hoặc cập nhật node Post + relationship [:POSTED] từ User → Post (idempotent).
    /// </summary>
    Task SyncPostNodeAsync(string postId, string userId);

    /// <summary>
    /// Tạo các node Hashtag và relationship [:TAGGED] từ Post → Hashtag (idempotent).
    /// Nhận danh sách tên hashtag đã được chuẩn hóa (lowercase, không dấu #).
    /// </summary>
    Task SyncHashtagsForPostAsync(string postId, IEnumerable<string> hashtags);

    /// <summary>
    /// Tạo relationship [:LIKED] từ User → Post (idempotent).
    /// Được gọi sau khi user Like một bài viết thành công.
    /// </summary>
    Task SyncLikeRelationshipAsync(string userId, string postId);
}

public class AdvancedGraphService : IAdvancedGraphService
{
    private readonly IDriver _driver;
    private readonly ILogger<AdvancedGraphService> _logger;

    public AdvancedGraphService(IConfiguration config, ILogger<AdvancedGraphService> logger)
    {
        _logger = logger;
        // Khởi tạo Driver - Nên đăng ký Driver dưới dạng Singleton trong Dependency Injection
        // Uri và User từ appsettings.json, Password từ environment variable (docker-compose)
        string uri = config["Neo4j:Uri"] ?? "bolt://localhost:7687";
        string user = config["Neo4j:User"] ?? "neo4j";
        string password = Environment.GetEnvironmentVariable("Neo4j__Password")
            ?? config["Neo4j:Password"]
            ?? "InteractHub123";
        
        _driver = GraphDatabase.Driver(
            uri, 
            AuthTokens.Basic(user, password)
        );
    }

    public async Task<List<RecommendedPostDto>> GetPersonalizedRecommendationsAsync(string userId, int page, int pageSize)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return new List<RecommendedPostDto>();
        }

        int safePage = Math.Max(1, page);
        int safePageSize = Math.Clamp(pageSize, 1, 50);
        int skip = (safePage - 1) * safePageSize;
        int limit = safePageSize;

        // Local Retriever: xuất phát từ (:User {id: $userId}) -> [:POSTED|:LIKED] -> (:Post) -> [:TAGGED] -> (:Hashtag) <- [:TAGGED] - (recommendedPost:Post)
        const string cypherQuery = @"
            MATCH (u:User {id: $userId})-[:POSTED|:LIKED]->(seedPost:Post)-[:TAGGED]->(h:Hashtag)
            MATCH (h)<-[:TAGGED]-(recommendedPost:Post)
            
            // Điều kiện loại trừ: Không lấy bài viết của chính mình hoặc bài đã LIKE
            WHERE NOT (u)-[:POSTED]->(recommendedPost) 
              AND NOT (u)-[:LIKED]->(recommendedPost)
              AND recommendedPost.id <> seedPost.id
            
            // Gom nhóm tính toán Score và gom các tên Hashtag chung vào một mảng
            WITH recommendedPost, 
                 COUNT(DISTINCT h) AS commonTagsCount, 
                 COLLECT(DISTINCT h.name) AS sharedTags
            
            RETURN recommendedPost.id AS PostId, 
                   commonTagsCount AS SharedTagsCount, 
                   sharedTags AS SharedTags,
                   ToFloat(commonTagsCount) * 1.5 AS RecommendationScore
            ORDER BY commonTagsCount DESC, coalesce(recommendedPost.createdAt, '') DESC, recommendedPost.id DESC
            SKIP $skip LIMIT $limit";

        var parameters = new Dictionary<string, object>
        {
            { "userId", userId },
            { "skip", skip },
            { "limit", limit }
        };

        var recommendedPosts = new List<RecommendedPostDto>();

        await using var session = _driver.AsyncSession(o => o.WithDatabase("neo4j"));

        try
        {
            await session.ExecuteReadAsync(async tx =>
            {
                var resultCursor = await tx.RunAsync(cypherQuery, parameters);

                while (await resultCursor.FetchAsync())
                {
                    var record = resultCursor.Current;

                    string postId = record["PostId"].As<string>();
                    int sharedTagsCount = record["SharedTagsCount"].As<int>();
                    double score = record["RecommendationScore"].As<double>();
                    
                    var sharedTagsList = record["SharedTags"].As<List<object>>()
                        .Select(x => x?.ToString())
                        .Where(x => !string.IsNullOrEmpty(x))
                        .Cast<string>()
                        .ToList();

                    recommendedPosts.Add(new RecommendedPostDto(postId, sharedTagsCount, sharedTagsList, score));
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Neo4j local retriever failed for user {UserId}; falling back to SQL DB.", userId);
            return new List<RecommendedPostDto>();
        }

        return recommendedPosts;
    }

    public async Task<List<string>> GetPostIdsByHashtagAsync(string tagName, int page, int pageSize)
    {
        var normalizedTag = tagName?.Trim().TrimStart('#').ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(normalizedTag))
        {
            return new List<string>();
        }

        int safePage = Math.Max(1, page);
        int safePageSize = Math.Clamp(pageSize, 1, 50);
        int skip = (safePage - 1) * safePageSize;
        int limit = safePageSize;

        const string cypherQuery = @"
            MATCH (:Hashtag {name: $tagName})<-[:TAGGED]-(p:Post)
            RETURN DISTINCT p.id AS PostId, coalesce(p.createdAt, '') AS CreatedAt
            ORDER BY CreatedAt DESC, PostId DESC
            SKIP $skip LIMIT $limit";

        var postIds = new List<string>();

        await using var session = _driver.AsyncSession(o => o.WithDatabase("neo4j"));

        try
        {
            await session.ExecuteReadAsync(async tx =>
            {
                var resultCursor = await tx.RunAsync(cypherQuery, new
                {
                    tagName = normalizedTag,
                    skip,
                    limit
                });

                while (await resultCursor.FetchAsync())
                {
                    var postId = resultCursor.Current["PostId"].As<string>();
                    if (!string.IsNullOrWhiteSpace(postId))
                    {
                        postIds.Add(postId);
                    }
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Neo4j hashtag retriever failed for tag #{Tag}; falling back to SQL DB.", normalizedTag);
            return new List<string>();
        }

        return postIds;
    }

    // ──────────────────────────────────────────────────────────────
    // Graph Sync Methods — Khởi tạo node/relationship từ SQL → Neo4j
    // ──────────────────────────────────────────────────────────────

    /// <inheritdoc />
    public async Task SyncUserNodeAsync(string userId)
    {
        // MERGE đảm bảo idempotent: không tạo trùng node nếu đã tồn tại
        const string cypher = """
            MERGE (u:User {id: $userId})
            """;

        await using var session = _driver.AsyncSession(o => o.WithDatabase("neo4j"));
        try
        {
            await session.ExecuteWriteAsync(async tx =>
            {
                var cursor = await tx.RunAsync(cypher, new { userId });
                await cursor.ConsumeAsync();
            });
        }
        catch (Exception ex)
        {
            throw new Exception($"Lỗi khi sync node User '{userId}' vào Neo4j", ex);
        }
    }

    /// <inheritdoc />
    public async Task SyncPostNodeAsync(string postId, string userId)
    {
        // MERGE node Post, MERGE node User (đảm bảo tồn tại), rồi MERGE relationship [:POSTED]
        const string cypher = """
            MERGE (p:Post {id: $postId})
            ON CREATE SET p.createdAt = $createdAt
            MERGE (u:User {id: $userId})
            MERGE (u)-[:POSTED]->(p)
            """;

        await using var session = _driver.AsyncSession(o => o.WithDatabase("neo4j"));
        try
        {
            var createdAt = DateTime.UtcNow.ToString("O");
            await session.ExecuteWriteAsync(async tx =>
            {
                var cursor = await tx.RunAsync(cypher, new { postId, userId, createdAt });
                await cursor.ConsumeAsync();
            });
        }
        catch (Exception ex)
        {
            throw new Exception($"Lỗi khi sync node Post '{postId}' vào Neo4j", ex);
        }
    }

    /// <inheritdoc />
    public async Task SyncHashtagsForPostAsync(string postId, IEnumerable<string> hashtags)
    {
        var hashtagList = hashtags?.ToList();
        if (hashtagList == null || hashtagList.Count == 0)
        {
            return;
        }

        // Dùng UNWIND để xử lý một batch nhiều hashtag trong một lần round-trip
        const string cypher = """
            MATCH (p:Post {id: $postId})
            UNWIND $hashtags AS tagName
            MERGE (h:Hashtag {name: tagName})
            MERGE (p)-[:TAGGED]->(h)
            """;

        await using var session = _driver.AsyncSession(o => o.WithDatabase("neo4j"));
        try
        {
            await session.ExecuteWriteAsync(async tx =>
            {
                var cursor = await tx.RunAsync(cypher, new { postId, hashtags = hashtagList });
                await cursor.ConsumeAsync();
            });
        }
        catch (Exception ex)
        {
            throw new Exception($"Lỗi khi sync hashtags cho Post '{postId}' vào Neo4j", ex);
        }
    }

    /// <inheritdoc />
    public async Task SyncLikeRelationshipAsync(string userId, string postId)
    {
        // MERGE node User và Post (đảm bảo tồn tại), rồi MERGE relationship [:LIKED]
        const string cypher = """
            MERGE (u:User {id: $userId})
            MERGE (p:Post {id: $postId})
            MERGE (u)-[:LIKED]->(p)
            """;

        await using var session = _driver.AsyncSession(o => o.WithDatabase("neo4j"));
        try
        {
            await session.ExecuteWriteAsync(async tx =>
            {
                var cursor = await tx.RunAsync(cypher, new { userId, postId });
                await cursor.ConsumeAsync();
            });
        }
        catch (Exception ex)
        {
            throw new Exception($"Lỗi khi sync relationship LIKED ({userId} → {postId}) vào Neo4j", ex);
        }
    }
}