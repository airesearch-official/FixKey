using FixKey.Core;
using FixKey.Settings;

namespace FixKey.Providers;

internal sealed record RuntimeProvider(string Name, IAiProvider? Provider, string? Model = null)
{
    internal static RuntimeProvider Missing => new("Not configured", null);
    internal string Summary => string.IsNullOrEmpty(Model) ? Name : $"{Name} • {Model}";
}

internal static class ProviderFactory
{
    internal static RuntimeProvider Create(string[] args, Func<string, string?> read, AppSettings? saved = null)
    {
        var s = saved ?? new AppSettings();
        string? Setting(string name) => read("FIXKEY_" + name)?.Trim() is { Length: > 0 } value ? value : null;
        string provider = Setting("PROVIDER")?.ToLowerInvariant() ?? s.Provider;
        if (args.Contains("--mock") || provider == "mock")
        {
            var arg = args.FirstOrDefault(a => a.StartsWith("--delay-ms="));
            int delay = int.TryParse(arg?[11..], out int ms) ? Math.Clamp(ms, 0, 60000) : 100;
            return new("Test Mock Mode", new MockProvider(delay, args.Contains("--fail")));
        }
        if (provider == "") return RuntimeProvider.Missing;

        int seconds = s.Timeout;
        if (Setting("TIMEOUT_SECONDS") is string raw &&
            (!int.TryParse(raw, out seconds) || seconds is < 5 or > 60))
            throw new SessionError("Set a request timeout from 5 to 60 seconds.");
        var timeout = TimeSpan.FromSeconds(seconds);
        string? model = Setting("MODEL");
        bool fast = Setting("THINKING_BUDGET") == "0";
        switch (provider)
        {
            case "aistudio":
                model ??= s.StudioModel;
                string studioKey = Setting("API_KEY") ?? s.StudioKey;
                if (string.IsNullOrWhiteSpace(studioKey)) throw new SessionError("Enter your Google AI Studio API key.");
                return new("Google AI Studio", new AiStudioProvider(model, studioKey, timeout: timeout, fast: fast), model);
            case "vertex":
                model ??= s.VertexModel;
                string? path = Setting("VERTEX_CREDENTIALS") ?? (s.Adc ? null : s.CredentialsPath);
                string? project = Setting("VERTEX_PROJECT") ?? (path == s.CredentialsPath || path == null ? s.Project : null);
                return new("Vertex AI", new VertexProvider(project, Setting("VERTEX_LOCATION") ?? s.Location,
                    model, path, timeout: timeout, fast: fast), model);
            case "openai":
                model ??= s.ChatModel;
                string url = Setting("BASE_URL") ?? s.BaseUrl;
                // Credentials are bound to their saved endpoint, even for session overrides.
                string? key = Setting("API_KEY") ?? (SameEndpoint(url, s.BaseUrl) ? s.ChatKey : null);
                return new("OpenAI-compatible", new OpenAiCompatibleProvider(url, model, key, timeout: timeout), model);
            default: throw new AiException(AiError.Configuration);
        }
    }

    internal static bool SameEndpoint(string left, string right) =>
        left.Trim().TrimEnd('/') == right.Trim().TrimEnd('/');
}
