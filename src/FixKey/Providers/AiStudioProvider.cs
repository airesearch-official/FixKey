using System.Net.Http;
using System.Text.Json;
using FixKey.Core;

namespace FixKey.Providers;

internal sealed class AiStudioProvider(string model, string apiKey, HttpClient? http = null,
    TimeSpan? timeout = null, bool fast = false)
    : HttpProvider(new Uri($"https://generativelanguage.googleapis.com/v1beta/models/{GeminiClient.Segment(model)}:generateContent"),
        model, http, timeout)
{
    protected override Task<HttpRequestMessage> CreateAsync(Prompt prompt, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(apiKey)) throw new AiException(AiError.Credentials);
        var request = Post(GeminiClient.Payload(prompt, fast));
        request.Headers.Add("x-goog-api-key", apiKey);
        return Task.FromResult(request);
    }

    protected override string Read(JsonElement root) => GeminiClient.Read(root);
}
