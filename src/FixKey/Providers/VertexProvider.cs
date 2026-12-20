using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using FixKey.Core;
using Google.Apis.Auth.OAuth2;

namespace FixKey.Providers;

internal sealed class VertexProvider : HttpProvider
{
    private readonly Func<CancellationToken, Task<string>> getToken;
    private readonly bool fast;

    internal VertexProvider(string? project, string location, string model, string? credentialPath = null,
        HttpClient? http = null, TimeSpan? timeout = null, bool fast = false,
        Func<CancellationToken, Task<string>>? tokenSource = null)
        : base(Route(VertexCredentials.ResolveProject(project, credentialPath), location, model), model, http, timeout)
    {
        this.fast = fast;
        getToken = tokenSource ?? new VertexCredentials(credentialPath).GetTokenAsync;
    }

    private static Uri Route(string project, string location, string model)
    {
        if (!Regex.IsMatch(location, @"\A[a-z][a-z0-9-]{0,62}\z"))
            throw new AiException(AiError.Configuration);
        string prefix = location == "global" ? "" : location + "-";
        return new Uri($"https://{prefix}aiplatform.googleapis.com/v1/projects/{GeminiClient.Segment(project)}" +
            $"/locations/{location}/publishers/google/models/{GeminiClient.Segment(model)}:generateContent");
    }

    protected override async Task<HttpRequestMessage> CreateAsync(Prompt prompt, CancellationToken token)
    {
        string accessToken = await getToken(token).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(accessToken)) throw new AiException(AiError.Credentials);
        var request = Post(GeminiClient.Payload(prompt, fast));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return request;
    }

    protected override string Read(JsonElement root) => GeminiClient.Read(root);
}

internal sealed class VertexCredentials(string? path)
{
    private const string Scope = "https://www.googleapis.com/auth/cloud-platform";
    private readonly SemaphoreSlim gate = new(1);
    private ITokenAccess? scoped;

    internal static void ValidateFile(string file)
    {
        try
        {
            using var stream = File.OpenRead(file);
            if (stream.Length > 1024 * 1024) throw new AiException(AiError.Credentials);
            using var json = JsonDocument.Parse(stream);
            Validate(json.RootElement);
            stream.Position = 0;
            _ = CredentialFactory.FromStream<ServiceAccountCredential>(stream);
        }
        catch (Exception) { throw new AiException(AiError.Credentials); }
    }

    private static void Validate(JsonElement root)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (root.EnumerateObject().Any(p => !names.Add(p.Name)) ||
            root.GetProperty("type").GetString() != "service_account" ||
            root.GetProperty("token_uri").GetString() != "https://oauth2.googleapis.com/token")
            throw new AiException(AiError.Credentials);
    }

    internal static string ResolveProject(string? project, string? file)
    {
        if (!string.IsNullOrWhiteSpace(project)) return project.Trim();
        if (string.IsNullOrWhiteSpace(file)) throw new AiException(AiError.Configuration);
        try
        {
            using var stream = File.OpenRead(file);
            if (stream.Length > 1024 * 1024) throw new AiException(AiError.Credentials);
            using var json = JsonDocument.Parse(stream);
            var root = json.RootElement;
            if (root.GetProperty("type").GetString() != "service_account" ||
                root.GetProperty("project_id").GetString()?.Trim() is not { Length: > 0 } id)
                throw new AiException(AiError.Credentials);
            return id;
        }
        catch (Exception) { throw new AiException(AiError.Credentials); }
    }

    internal async Task<string> GetTokenAsync(CancellationToken token)
    {
        await gate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            // Retain Google's credential instance so its own token cache and refresh logic are reused.
            scoped ??= (await LoadAsync(token).ConfigureAwait(false)).CreateScoped(Scope);
            return await scoped.GetAccessTokenForRequestAsync(null, token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) { throw; }
        catch (HttpRequestException) { throw; }
        catch (Exception) { throw new AiException(AiError.Credentials); }
        finally { gate.Release(); }
    }

    private async Task<GoogleCredential> LoadAsync(CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(path))
            return await GoogleCredential.GetApplicationDefaultAsync(token).ConfigureAwait(false);

        // Validate and parse the same file handle. Never persist a copy of the key.
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, true);
        if (stream.Length > 1024 * 1024) throw new AiException(AiError.Credentials);
        using (var json = await JsonDocument.ParseAsync(stream, cancellationToken: token).ConfigureAwait(false))
        {
            Validate(json.RootElement);
        }
        stream.Position = 0;
        var account = await CredentialFactory.FromStreamAsync<ServiceAccountCredential>(stream, token).ConfigureAwait(false);
        return account.ToGoogleCredential();
    }
}
