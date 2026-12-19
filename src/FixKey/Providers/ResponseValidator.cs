using System.Text.RegularExpressions;
using FixKey.Core;

namespace FixKey.Providers;

internal static partial class ResponseValidator
{
    [GeneratedRegex("""
        \A(?:
            here(?:['’]s|\ is)\ (?:your\ |the\ )?(?:corrected|revised|rewritten|edited|fixed)\b
          | (?:corrected|revised|rewritten|edited|fixed)\ (?:text|sentence|version)\s*:
          | as\ an\ ai\b
          | (?:(?:i(?:['’]m|\ am)\ )?sorry[,.\s]+(?:but\ )?)?
            i\ (?:cannot|can['’]t|am\ unable\ to)\ (?:assist|comply|help\ with\ (?:this|that)|fulfill\ this\ request)\b
          | sure[,!]\s*here\b
        )
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex Chatter();

    private static bool Quoted(string s) => s.Length >= 2 &&
        (s[0], s[^1]) is ('"', '"') or ('\u0027', '\u0027') or ('“', '”') or ('‘', '’');

    internal static string Validate(string original, string? response)
    {
        var source = original.Trim();
        var value = response?.Trim() ?? "";
        if (source.Length == 0) throw new AiException(AiError.InvalidResponse);
        for (int i = 0; i < 2; ++i)
        {
            if (!Quoted(source) && Quoted(value))
                value = value[1..^1].Trim();
            else if (!source.StartsWith("```") && value.StartsWith("```") && value.EndsWith("```") &&
                     value.Length >= 6)
            {
                var inner = value[3..^3];
                int line = inner.IndexOfAny(['\r', '\n']);
                value = (line < 0 ? inner : inner[line..]).Trim();
            }
            else break;
        }
        if (value.Length == 0 || value.Contains('\0')) throw new AiException(AiError.InvalidResponse);
        if (Chatter().IsMatch(value) && !Chatter().IsMatch(source)) throw new AiException(AiError.Refused);

        int first = original.Length - original.TrimStart().Length;
        int end = first + source.Length;
        int lineBreak = original.IndexOfAny(['\r', '\n']);
        string newline = lineBreak < 0 ? Environment.NewLine : original[lineBreak] == '\n' ? "\n"
            : original.AsSpan(lineBreak).StartsWith("\r\n") ? "\r\n" : "\r";
        return original[..first] + value.ReplaceLineEndings(newline) + original[end..];
    }
}
