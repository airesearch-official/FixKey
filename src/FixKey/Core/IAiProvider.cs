namespace FixKey.Core;

internal enum RewriteAction { Grammar = 1, Natural, Professional, Shorten, Custom }

internal interface IAiProvider
{
    Task<string> RewriteAsync(string text, CancellationToken token,
        RewriteAction action = RewriteAction.Grammar, string? instruction = null);

    async Task TestConnectionAsync(CancellationToken token)
    {
        await RewriteAsync("Fix teh spelling.", token);
    }
}

internal enum AiError
{
    Configuration, Credentials, Unauthorized, Forbidden, NotFound, RateLimit, Server,
    Offline, Timeout, Refused, Truncated, InvalidResponse, RequestRejected
}

// Never propagate provider bodies, request URLs, credentials or source text to the tray or logs.
internal sealed class AiException(AiError kind) : Exception(kind switch
{
    AiError.Configuration => "Check provider, model, project, base URL and timeout settings.",
    AiError.Credentials => "Check your API key, service account file or Application Default Credentials.",
    AiError.Unauthorized => "Authentication failed. Check the key or sign in again.",
    AiError.Forbidden => "Access denied. Check API access, billing and model permissions.",
    AiError.NotFound => "Model or endpoint not found. Check model ID, URL and region.",
    AiError.RateLimit => "Rate or quota limit reached. Check quota or try later.",
    AiError.Server => "Provider unavailable. Try again later.",
    AiError.Offline => "Cannot reach the provider. Check your connection and server address.",
    AiError.Timeout => "Request timed out. Check connectivity or increase the timeout.",
    AiError.Refused => "The model declined the edit. Try a different selection.",
    AiError.Truncated => "Incomplete response. Try a shorter selection.",
    AiError.InvalidResponse => "The model did not return usable replacement text.",
    _ => "The provider rejected the request. Check the model and endpoint settings."
})
{
    internal AiError Kind { get; } = kind;
}
