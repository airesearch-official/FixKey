using System.Text;
using System.Text.Json;
using FixKey.Core;

namespace FixKey.Providers;

internal static class GeminiClient
{
    internal static readonly string[] Presets = ["gemini-3.5-flash-lite", "gemini-4-hydrogen"];

    internal static string Segment(string id)
    {
        if (string.IsNullOrWhiteSpace(id) || id is "." or ".." ||
            id.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('.' or '_' or '-' or ':')))
            throw new AiException(AiError.Configuration);
        return Uri.EscapeDataString(id);
    }

    internal static object Payload(Prompt prompt, bool fast)
    {
        var config = new Dictionary<string, object> { ["temperature"] = 0.1 };
        // Only send a budget when explicitly requested for a compatible deployment.
        if (fast) config["thinkingConfig"] = new { thinkingBudget = 0 };
        return new
        {
            systemInstruction = new { parts = new[] { new { text = prompt.System } } },
            contents = new[] { new { role = "user", parts = new[] { new { text = prompt.User } } } },
            generationConfig = config
        };
    }

    internal static string Read(JsonElement root)
    {
        if (root.TryGetProperty("promptFeedback", out var feedback) && feedback.TryGetProperty("blockReason", out _))
            throw new AiException(AiError.Refused);
        var candidate = root.GetProperty("candidates")[0];
        switch (candidate.GetProperty("finishReason").GetString())
        {
            case "STOP": break;
            case "MAX_TOKENS": throw new AiException(AiError.Truncated);
            default: throw new AiException(AiError.Refused);
        }
        var result = new StringBuilder();
        foreach (var part in candidate.GetProperty("content").GetProperty("parts").EnumerateArray())
        {
            if (part.TryGetProperty("thought", out var thought) && thought.ValueKind == JsonValueKind.True) continue;
            result.Append(part.GetProperty("text").GetString());
        }
        return result.ToString();
    }
}
