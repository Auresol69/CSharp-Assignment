using System.Net.Http.Json;

namespace InteractHub_Worker.Moderation;

public sealed class QwenModerationClient(HttpClient httpClient) : IQwenModerationClient
{
    public async Task<QwenModerationResponse> ModerateAsync(
        string content,
        CancellationToken cancellationToken)
    {
        using var response = await httpClient.PostAsJsonAsync(
            "moderate",
            new { content },
            cancellationToken);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<QwenModerationResponse>(
                   cancellationToken: cancellationToken)
               ?? throw new InvalidOperationException("Moderation service returned an empty response.");
    }
}
