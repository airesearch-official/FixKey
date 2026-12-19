using FixKey.Core;

namespace FixKey.Providers;

internal static class ProviderFactory
{
    internal static (string Name, IAiProvider Provider) Create(string[] args, Func<string, string?> read)
    {
        string? Setting(string name) => read("FIXKEY_" + name)?.Trim() is { Length: > 0 } value ? value : null;
        string? provider = Setting("PROVIDER")?.ToLowerInvariant();
        if (provider is null or "mock")
        {
            var arg = args.FirstOrDefault(a => a.StartsWith("--delay-ms="));
            int delay = int.TryParse(arg?[11..], out int ms) ? Math.Clamp(ms, 0, 60000) : 100;
            return ("Test Mock Mode", new MockProvider(delay, args.Contains("--fail")));
        }

        var timeout = TimeSpan.FromSeconds(30);
        if (Setting("TIMEOUT_SECONDS") is string raw)
        {
            if (!int.TryParse(raw, out int seconds) || seconds is < 1 or > 600)
                throw new AiException(AiError.Configuration);
            timeout = TimeSpan.FromSeconds(seconds);
        }
        string? model = Setting("MODEL");
        bool fast = Setting("THINKING_BUDGET") == "0";
        return provider switch
        {
            "aistudio" => ("Google AI Studio", new AiStudioProvider(model ?? GeminiClient.Presets[0],
                Setting("API_KEY") ?? throw new AiException(AiError.Credentials), timeout: timeout, fast: fast)),
            "vertex" => ("Vertex AI", new VertexProvider(Setting("VERTEX_PROJECT"),
                Setting("VERTEX_LOCATION") ?? "global", model ?? GeminiClient.Presets[0], Setting("VERTEX_CREDENTIALS"),
                timeout: timeout, fast: fast)),
            "openai" => ("OpenAI-compatible", new OpenAiCompatibleProvider(Setting("BASE_URL") ??
                OpenAiCompatibleProvider.Presets["OpenAI"], model ?? throw new AiException(AiError.Configuration),
                Setting("API_KEY"), timeout: timeout)),
            _ => throw new AiException(AiError.Configuration)
        };
    }
}
