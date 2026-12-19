using System.Text.RegularExpressions;
using FixKey.Core;

namespace FixKey.Providers;

internal sealed partial class MockProvider(int delayMs = 100, bool fail = false) : IAiProvider
{
    [GeneratedRegex(@"\b(teh|recieve|grammer)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Typos();

    public async Task<string> RewriteAsync(string text, CancellationToken token,
        RewriteAction action = RewriteAction.Grammar, string? instruction = null)
    {
        await Task.Delay(delayMs, token);
        if (fail) throw new SessionError("Simulated failure. Your selection was left alone.");
        return Typos().Replace(text, match =>
        {
            string word = match.Value;
            string corrected = word.ToLowerInvariant() switch
            {
                "teh" => "the",
                "recieve" => "receive",
                _ => "grammar"
            };
            if (word.All(char.IsUpper)) return corrected.ToUpperInvariant();
            return char.IsUpper(word[0]) ? char.ToUpperInvariant(corrected[0]) + corrected[1..] : corrected;
        });
    }
}
