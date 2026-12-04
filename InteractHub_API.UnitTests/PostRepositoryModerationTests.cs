using InteractHub_API.Data.Repositories;
using InteractHub_Shared.Data;
using InteractHub_Shared.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Moq;
using StackExchange.Redis;

namespace InteractHub_API.UnitTests;

public class PostRepositoryModerationTests
{
    [Fact]
    public async Task GetPostsAsync_ReturnsApprovedPostsOnly()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var dbContext = new AppDbContext(options);
        dbContext.Posts.AddRange(
            new Post { IdPost = "approved", ModerationStatus = PostModerationStatus.Approved },
            new Post { IdPost = "pending", ModerationStatus = PostModerationStatus.Pending },
            new Post { IdPost = "needs-review", ModerationStatus = PostModerationStatus.NeedsReview });
        await dbContext.SaveChangesAsync();

        var database = new Mock<IDatabase>();
        database.Setup(db => db.SetMembersAsync("blacklisted_posts", It.IsAny<CommandFlags>()))
            .ReturnsAsync(Array.Empty<RedisValue>());
        var redis = new Mock<IConnectionMultiplexer>();
        redis.Setup(connection => connection.GetDatabase(It.IsAny<int>(), It.IsAny<object>()))
            .Returns(database.Object);

        var repository = new PostRepository(dbContext, redis.Object);
        var posts = await repository.GetPostsAsync(null, 10);

        Assert.Single(posts);
        Assert.Equal("approved", posts[0].IdPost);
    }
}
