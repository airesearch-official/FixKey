using System.IO;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using FixKey.Core;

namespace FixKey.Providers;

internal abstract class HttpProvider : IAiProvider
{
    private static readonly HttpClient Shared = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5)
    }) { Timeout = Timeout.InfiniteTimeSpan };

    private readonly HttpClient client;
    private readonly TimeSpan timeout;
    protected readonly Uri Endpoint;
    protected readonly string Model;

    protected HttpProvider(Uri endpoint, string model, HttpClient? http, TimeSpan? limit)
    {
        if (string.IsNullOrWhiteSpace(model) || !endpoint.IsAbsoluteUri ||
            (endpoint.Scheme != "https" && !(endpoint.Scheme == "http" && IsLocal(endpoint))) ||
            endpoint.UserInfo.Length + endpoint.Query.Length + endpoint.Fragment.Length != 0)
            throw new AiException(AiError.Configuration);
        Endpoint = endpoint;
        Model = model;
        client = http ?? Shared;
        timeout = limit ?? TimeSpan.FromSeconds(20);
        if (timeout <= TimeSpan.Zero || timeout.TotalSeconds > 600) throw new AiException(AiError.Configuration);
    }

    private static bool IsLocal(Uri uri) =>
        uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
        (uri.HostNameType is UriHostNameType.IPv4 or UriHostNameType.IPv6 && uri.IsLoopback);

    protected abstract Task<HttpRequestMessage> CreateAsync(Prompt prompt, CancellationToken token);
    protected abstract string Read(JsonElement root);

    protected HttpRequestMessage Post(object payload) =>
        new(HttpMethod.Post, Endpoint) { Content = JsonContent.Create(payload) };

    internal static AiError MapStatus(int status) => status switch
    {
        401 => AiError.Unauthorized,
        403 => AiError.Forbidden,
        404 => AiError.NotFound,
        408 or 504 => AiError.Timeout,
        429 => AiError.RateLimit,
        >= 500 => AiError.Server,
        _ => AiError.RequestRejected
    };

    public async Task<string> RewriteAsync(string text, CancellationToken token,
        RewriteAction action = RewriteAction.Grammar, string? instruction = null)
    {
        token.ThrowIfCancellationRequested();
        var prompt = PromptBuilder.Build(text, action, instruction);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(timeout);
        var ct = deadline.Token;
        try
        {
            using var request = await CreateAsync(prompt, ct).ConfigureAwait(false);
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct)
                .ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) throw new AiException(MapStatus((int)response.StatusCode));
            const int maxBytes = 4 * 1024 * 1024;
            if (response.Content.Headers.ContentLength > maxBytes) throw new AiException(AiError.Truncated);
            await response.Content.LoadIntoBufferAsync(maxBytes, ct).ConfigureAwait(false);
            using var json = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false));
            var result = ResponseValidator.Validate(text, Read(json.RootElement));
            ct.ThrowIfCancellationRequested();
            return result;
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { throw new AiException(AiError.Timeout); }
        catch (HttpRequestException ex) when (ex.HttpRequestError == HttpRequestError.ConfigurationLimitExceeded)
        { throw new AiException(AiError.Truncated); }
        catch (Exception ex) when (ex is HttpRequestException or IOException) { throw new AiException(AiError.Offline); }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException or IndexOutOfRangeException)
        { throw new AiException(AiError.InvalidResponse); }
        catch (FormatException) { throw new AiException(AiError.Configuration); }
    }
}
