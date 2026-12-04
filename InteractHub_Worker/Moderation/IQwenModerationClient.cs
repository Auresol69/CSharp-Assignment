namespace InteractHub_Worker.Moderation;

public interface IQwenModerationClient
{
    Task<QwenModerationResponse> ModerateAsync(string content, CancellationToken cancellationToken);
}
