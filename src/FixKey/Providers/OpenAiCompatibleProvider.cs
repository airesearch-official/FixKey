using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using FixKey.Core;

namespace FixKey.Providers;

internal sealed class OpenAiCompatibleProvider(string baseUrl, string model, string? apiKey = null,
    HttpClient? http = null, TimeSpan? timeout = null)
    : HttpProvider(ChatEndpoint(baseUrl), model, http, timeout)
{
    internal static readonly IReadOnlyDictionary<string, string> Presets = new Dictionary<string, string>
    {
        ["OpenAI"] = "https://api.openai.com/v1",
        ["OpenRouter"] = "https://openrouter.ai/api/v1",
        ["Groq"] = "https://api.groq.com/openai/v1",
        ["Ollama"] = "http://localhost:11434/v1"
    };

    private static Uri ChatEndpoint(string baseUrl)
    {
        const string suffix = "/chat/completions";
        string raw = baseUrl.Trim();
        if (raw.Contains('\\') || !Uri.TryCreate(raw, UriKind.Absolute, out var uri) ||
            uri.Scheme is not ("http" or "https") || uri.UserInfo.Length + uri.Query.Length + uri.Fragment.Length != 0)
            throw new AiException(AiError.Configuration);
        // Uri canonicalizes the alias "loopback" to localhost. Require an explicit host for HTTP.
        if (uri.Scheme == "http" && uri.HostNameType == UriHostNameType.Dns &&
            !Regex.IsMatch(raw, @"\Ahttp://localhost(?=[:/]|\z)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            throw new AiException(AiError.Configuration);
        string path = uri.AbsoluteUri.TrimEnd('/');
        return new Uri(path.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) ? path : path + suffix);
    }

    protected override Task<HttpRequestMessage> CreateAsync(Prompt prompt, CancellationToken token)
    {
        var request = Post(new
        {
            model = Model,
            messages = new[] { new { role = "system", content = prompt.System }, new { role = "user", content = prompt.User } }
        });
        if (!string.IsNullOrWhiteSpace(apiKey))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        return Task.FromResult(request);
    }

    protected override string Read(JsonElement root)
    {
        var choice = root.GetProperty("choices")[0];
        switch (choice.GetProperty("finish_reason").GetString())
        {
            case "stop": break;
            case "length": throw new AiException(AiError.Truncated);
            case "content_filter": throw new AiException(AiError.Refused);
            default: throw new AiException(AiError.InvalidResponse);
        }
        var message = choice.GetProperty("message");
        if (message.TryGetProperty("refusal", out var refusal) && refusal.ValueKind != JsonValueKind.Null &&
            !string.IsNullOrWhiteSpace(refusal.GetString())) throw new AiException(AiError.Refused);
        return message.GetProperty("content").GetString() ?? throw new AiException(AiError.InvalidResponse);
    }
}
