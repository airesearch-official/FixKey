using System.Net;
using System.Net.Http;
using System.Text.Json;
using FixKey.Core;
using FixKey.Providers;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace FixKey.Tests;

[TestClass]
public class ProviderTests
{
    private const string Text = "Fix teh spelling.";
    private static string Fixture(string file) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", file + ".json"));

    private sealed class Stub(string body, int status = 200) : HttpMessageHandler
    {
        internal int Calls;
        internal string? Url, Auth, Key, Payload;
        internal bool Hang, Offline;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Calls++;
            Assert.AreEqual(HttpMethod.Post, request.Method);
            Url = request.RequestUri!.AbsoluteUri;
            Auth = request.Headers.Authorization?.ToString();
            Key = request.Headers.TryGetValues("x-goog-api-key", out var keys) ? keys.Single() : null;
            Payload = await request.Content!.ReadAsStringAsync(token);
            if (Offline) throw new HttpRequestException("private diagnostic");
            if (Hang) await Task.Delay(Timeout.Infinite, token);
            return new HttpResponseMessage((HttpStatusCode)status) { Content = new StringContent(body) };
        }
    }

    [TestMethod]
    [DataRow("custom-flash", true)]
    [DataRow("gemini-3.5-flash-lite", false)]
    [DataRow("gemini-4-hydrogen", false)]
    public async Task StudioHeaderSystemSeparationAndThinking(string model, bool budget)
    {
        var stub = new Stub(Fixture("gemini"));
        using var http = new HttpClient(stub);
        var provider = new AiStudioProvider(model, "fixture-key", http, fast: budget);
        Assert.AreEqual("Fix the spelling.", await provider.RewriteAsync(Text, default));
        Assert.AreEqual($"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent", stub.Url);
        Assert.AreEqual("fixture-key", stub.Key);
        Assert.IsNull(stub.Auth);
        Assert.IsFalse(stub.Payload!.Contains("fixture-key"));
        using var doc = JsonDocument.Parse(stub.Payload);
        var root = doc.RootElement;
        Assert.AreEqual(Text, root.GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString());
        Assert.IsFalse(root.GetProperty("systemInstruction").ToString().Contains(Text));
        var config = root.GetProperty("generationConfig");
        Assert.AreEqual(0.1, config.GetProperty("temperature").GetDouble());
        Assert.AreEqual(budget, config.TryGetProperty("thinkingConfig", out var thinking));
        if (budget) Assert.AreEqual(0, thinking.GetProperty("thinkingBudget").GetInt32());
    }

    [TestMethod]
    [DataRow("global", "aiplatform.googleapis.com")]
    [DataRow("us-central1", "us-central1-aiplatform.googleapis.com")]
    [DataRow("asia-south1", "asia-south1-aiplatform.googleapis.com")]
    public async Task VertexUsesCorrectHostAndFreshAuthorization(string location, string host)
    {
        var stub = new Stub(Fixture("gemini"));
        using var http = new HttpClient(stub);
        int count = 0;
        IAiProvider provider = new VertexProvider("test-project", location, "flash", http: http,
            tokenSource: _ => Task.FromResult($"fixture-{++count}"));
        await provider.TestConnectionAsync(default);
        Assert.AreEqual(1, stub.Calls);
        Assert.AreEqual($"https://{host}/v1/projects/test-project/locations/{location}/publishers/google/models/flash:generateContent", stub.Url);
        Assert.AreEqual("Bearer fixture-1", stub.Auth);
        Assert.IsNull(stub.Key);
        Assert.AreEqual("Fix the spelling.", await provider.RewriteAsync(Text, default));
        Assert.AreEqual("Bearer fixture-2", stub.Auth);
        Assert.IsNull(http.DefaultRequestHeaders.Authorization);
    }

    [TestMethod]
    [DataRow("authorized_user", "https://oauth2.googleapis.com/token")]
    [DataRow("service_account", "https://untrusted.invalid/token")]
    public async Task RejectUntrustedGoogleCredentials(string type, string tokenUri)
    {
        string file = Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, JsonSerializer.Serialize(new { type, token_uri = tokenUri }));
            var stub = new Stub("");
            using var http = new HttpClient(stub);
            var provider = new VertexProvider("project", "global", "model", file, http);
            var ex = await Assert.ThrowsAsync<AiException>(() => provider.RewriteAsync(Text, default));
            Assert.AreEqual(AiError.Credentials, ex.Kind);
            Assert.AreEqual(0, stub.Calls);
            Assert.IsFalse(ex.ToString().Contains(file));
        }
        finally { File.Delete(file); }
    }

    [TestMethod]
    [DataRow("https://example.org/api/v1///", "https://example.org/api/v1/chat/completions", "test")]
    [DataRow("http://127.0.0.1:11434/v1/chat/completions/", "http://127.0.0.1:11434/v1/chat/completions", null)]
    [DataRow("http://localhost:11434/v1", "http://localhost:11434/v1/chat/completions", null)]
    public async Task ChatNormalizesOnceAndKeepsHeadersLocal(string url, string expected, string? key)
    {
        var stub = new Stub(Fixture("chat"));
        using var http = new HttpClient(stub);
        var provider = new OpenAiCompatibleProvider(url, "org/custom:model", key, http);
        Assert.AreEqual("Fix the spelling.", await provider.RewriteAsync(Text, default, RewriteAction.Custom, "Use short words."));
        Assert.AreEqual(expected, stub.Url);
        Assert.AreEqual(key == null ? null : "Bearer test", stub.Auth);
        Assert.IsNull(stub.Key);
        using var doc = JsonDocument.Parse(stub.Payload!);
        Assert.AreEqual("org/custom:model", doc.RootElement.GetProperty("model").GetString());
        var messages = doc.RootElement.GetProperty("messages");
        Assert.AreEqual("system", messages[0].GetProperty("role").GetString());
        Assert.IsTrue(messages[0].GetProperty("content").GetString()!.Contains("Use short words."));
        Assert.AreEqual("user", messages[1].GetProperty("role").GetString());
        Assert.AreEqual(Text, messages[1].GetProperty("content").GetString());
    }

    [TestMethod]
    [DataRow("http://example.org/v1")]
    [DataRow("http://localhost.example.org")]
    [DataRow("http://loopback/v1")]
    [DataRow("https://user:password@example.org")]
    [DataRow("https://example.org/v1?token=bad")]
    [DataRow("https://example.org/#fragment")]
    [DataRow("file:///tmp/api")]
    public void RejectUnsafeBaseUrl(string url) =>
        Assert.Throws<AiException>(() => new OpenAiCompatibleProvider(url, "model"));

    [TestMethod]
    [DataRow(302, "RequestRejected")]
    [DataRow(400, "RequestRejected")]
    [DataRow(401, "Unauthorized")]
    [DataRow(403, "Forbidden")]
    [DataRow(404, "NotFound")]
    [DataRow(429, "RateLimit")]
    [DataRow(500, "Server")]
    [DataRow(503, "Server")]
    [DataRow(504, "Timeout")]
    public async Task StatusMappedWithoutRetryOrBodyLeak(int status, string kind)
    {
        var stub = new Stub("private diagnostic", status);
        using var http = new HttpClient(stub);
        var provider = new AiStudioProvider("model", "fixture-key", http);
        var ex = await Assert.ThrowsAsync<AiException>(() => provider.RewriteAsync(Text, default));
        Assert.AreEqual(kind, ex.Kind.ToString());
        Assert.AreEqual(1, stub.Calls);
        Assert.IsFalse(ex.ToString().Contains("private diagnostic"));
        Assert.IsFalse(ex.ToString().Contains("fixture-key"));
    }

    [TestMethod]
    public async Task OfflineTimeoutAndUserCancellationAreDistinct()
    {
        var stub = new Stub("") { Offline = true };
        using var http = new HttpClient(stub);
        var provider = new AiStudioProvider("model", "fixture", http, TimeSpan.FromMilliseconds(150));
        var offline = await Assert.ThrowsAsync<AiException>(() => provider.RewriteAsync(Text, default));
        Assert.AreEqual(AiError.Offline, offline.Kind);
        stub.Offline = false;
        stub.Hang = true;
        var timeout = await Assert.ThrowsAsync<AiException>(() => provider.RewriteAsync(Text, default));
        Assert.AreEqual(AiError.Timeout, timeout.Kind);
        using var cancel = new CancellationTokenSource();
        var pending = provider.RewriteAsync(Text, cancel.Token);
        cancel.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() => pending);
        Assert.AreEqual(3, stub.Calls);
    }

    [TestMethod]
    [DataRow("gemini", "STOP", "MAX_TOKENS", "Truncated")]
    [DataRow("gemini", "STOP", "SAFETY", "Refused")]
    [DataRow("chat", "stop", "length", "Truncated")]
    [DataRow("chat", "stop", "content_filter", "Refused")]
    [DataRow("chat", "null", "\"cannot comply\"", "Refused")]
    [DataRow("chat", "Fix the spelling.", "", "InvalidResponse")]
    [DataRow("chat", "choices", "unexpected", "InvalidResponse")]
    public async Task InvalidCompletionIsNeverReturned(string file, string from, string to, string error)
    {
        using var http = new HttpClient(new Stub(Fixture(file).Replace(from, to)));
        IAiProvider provider = file == "gemini" ? new AiStudioProvider("model", "fixture", http)
            : new OpenAiCompatibleProvider("https://example.org/v1", "model", http: http);
        var ex = await Assert.ThrowsAsync<AiException>(() => provider.RewriteAsync(Text, default));
        Assert.AreEqual(error, ex.Kind.ToString());
    }

    [TestMethod]
    [DataRow("not json", "InvalidResponse")]
    [DataRow("{\"candidates\":[]}", "InvalidResponse")]
    [DataRow("{\"promptFeedback\":{\"blockReason\":\"SAFETY\"}}", "Refused")]
    public async Task RejectMalformedOrBlockedGemini(string body, string error)
    {
        using var http = new HttpClient(new Stub(body));
        var provider = new AiStudioProvider("model", "fixture", http);
        var ex = await Assert.ThrowsAsync<AiException>(() => provider.RewriteAsync(Text, default));
        Assert.AreEqual(error, ex.Kind.ToString());
    }

    [TestMethod]
    public void VertexProjectIsInferredUnlessOverridden()
    {
        string file = Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, JsonSerializer.Serialize(new { type = "service_account", project_id = "file-project" }));
            Assert.AreEqual("file-project", VertexCredentials.ResolveProject(null, file));
            Assert.AreEqual("file-project", VertexCredentials.ResolveProject(" ", file));
            Assert.AreEqual("override", VertexCredentials.ResolveProject("override", file));
            File.WriteAllText(file, "{}");
            Assert.Throws<AiException>(() => VertexCredentials.ResolveProject(null, file));
            Assert.Throws<AiException>(() => VertexCredentials.ResolveProject(null, null));
        }
        finally { File.Delete(file); }
    }

    [TestMethod]
    public void ProviderOptInAndUnsafeConfiguration()
    {
        Assert.IsNull(ProviderFactory.Create([], _ => null).Provider);
        Assert.IsInstanceOfType<MockProvider>(ProviderFactory.Create(["--mock"], _ => null).Provider);
        var env = new Dictionary<string, string> { ["FIXKEY_PROVIDER"] = "vertex", ["FIXKEY_VERTEX_PROJECT"] = "demo" };
        Assert.IsInstanceOfType<VertexProvider>(ProviderFactory.Create([], key => env.GetValueOrDefault(key)).Provider);
        env["FIXKEY_PROVIDER"] = "unknown";
        Assert.Throws<AiException>(() => ProviderFactory.Create([], key => env.GetValueOrDefault(key)));
        Assert.Throws<AiException>(() => new VertexProvider("project", "host.invalid/", "model"));
        Assert.Throws<AiException>(() => new AiStudioProvider("../other", "fixture"));
    }
}
