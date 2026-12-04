namespace InteractHub_API.Services;

public interface IPostModerationQueue
{
    Task EnqueueAsync(string postId);
}
