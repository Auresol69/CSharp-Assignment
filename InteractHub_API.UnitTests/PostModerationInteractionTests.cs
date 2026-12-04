using InteractHub_API.Services;
using InteractHub_Shared.Data;
using InteractHub_Shared.Data.Entities;
using InteractHub_Shared.DTOs.Interactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using StackExchange.Redis;

namespace InteractHub_API.UnitTests;

public class PostModerationInteractionTests
{
    [Fact]
    public async Task CreateCommentAsync_RejectsPendingPost()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var dbContext = new AppDbContext(options);
        dbContext.Posts.Add(new Post
        {
            IdPost = "pending",
            ModerationStatus = PostModerationStatus.Pending
        });
        await dbContext.SaveChangesAsync();

        var service = new CommentService(dbContext);

        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => service.CreateCommentAsync("user", "pending", "comment"));
        Assert.Empty(dbContext.Comments);
    }

    [Fact]
    public async Task LikeAsync_RejectsPendingPost()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var dbContext = new AppDbContext(options);
        dbContext.Posts.Add(new Post
        {
            IdPost = "pending",
            ModerationStatus = PostModerationStatus.Pending
        });
        await dbContext.SaveChangesAsync();

        var service = new InteractionService(
            dbContext,
            Mock.Of<IConnectionMultiplexer>(),
            Mock.Of<ILogger<InteractionService>>(),
            Mock.Of<IAdvancedGraphService>());

        var response = await service.LikeAsync(new LikeRequest
        {
            IdTaiKhoan = "user",
            IdPost = "pending"
        });

        Assert.False(response.isSuccess);
        Assert.Empty(dbContext.Likes);
    }
}
