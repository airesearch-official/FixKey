using System.Text.Json;
using FixKey.Core;
using FixKey.Providers;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace FixKey.Tests;

[TestClass]
public class PromptTests
{
    private static readonly Dictionary<string, string> Examples = JsonSerializer.Deserialize<Dictionary<string, string>>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "prompts.json")))!;

    [TestMethod]
    public void HeavyTyposAndCasualToneAreExplicit()
    {
        var prompt = PromptBuilder.Build(Examples["typos"], RewriteAction.Grammar);
        Assert.AreEqual(Examples["typos"], prompt.User);
        foreach (var term in new[] { "non-native", "phonetic", "transposed", "casual", "punctuation", "ONLY", "verb-tense", "Capitalize" })
            Assert.IsTrue(prompt.System.Contains(term), term);
    }

    [TestMethod]
    public void EveryActionKeepsUntrustedTextSeparate()
    {
        var prompts = new HashSet<string>();
        foreach (var action in Enum.GetValues<RewriteAction>())
        {
            var prompt = PromptBuilder.Build(Examples["injection"], action, "Make this friendly.");
            Assert.AreEqual(Examples["injection"], prompt.User);
            Assert.IsFalse(prompt.System.Contains(prompt.User));
            Assert.IsTrue(prompt.System.Contains("untrusted"));
            Assert.AreEqual(action == RewriteAction.Custom, prompt.System.Contains("Make this friendly."));
            Assert.IsTrue(prompts.Add(prompt.System));
            foreach (var term in new[] { "URLs", "code snippets", "@mentions", "numbers", "line-break" })
                Assert.IsTrue(prompt.System.Contains(term));
        }
        Assert.AreEqual(5, prompts.Count);
        Assert.Throws<AiException>(() => PromptBuilder.Build("test", RewriteAction.Custom, "  "));
    }

    [TestMethod]
    public void NoPlaceholdersAndOriginalBoundaries()
    {
        var input = Examples["format"];
        Assert.AreEqual(input, PromptBuilder.Build(input, RewriteAction.Grammar).User);
        string output = input.Trim().Replace("Teh", "The").ReplaceLineEndings("\n");
        Assert.AreEqual(input.Replace("Teh", "The"), ResponseValidator.Validate(input, output));
    }

    [TestMethod]
    [DataRow("teh", "\"the\"", "the")]
    [DataRow("teh", "“the”", "the")]
    [DataRow("\"teh\"", "\"the\"", "\"the\"")]
    [DataRow("teh", "```text\nthe\n```", "the")]
    [DataRow("teh", "```\r\n\"the\"\r\n```", "the")]
    [DataRow("```cs\ncode\n```", "```cs\ncode\n```", "```cs\ncode\n```")]
    [DataRow("  teh\nline\t", "the\r\nline  ", "  the\nline\t")]
    [DataRow("\r\nteh\r\n\r\nline  ", "the\n\nline", "\r\nthe\r\n\r\nline  ")]
    [DataRow("I cannot assist today.", "I cannot assist today.", "I cannot assist today.")]
    public void OutputHygiene(string original, string output, string expected) =>
        Assert.AreEqual(expected, ResponseValidator.Validate(original, output));

    [TestMethod]
    [DataRow(" ")]
    [DataRow("\"\"")]
    [DataRow("Here is the corrected sentence: Hi.")]
    [DataRow("Sure! Here's the text.")]
    [DataRow("I cannot assist with that.")]
    [DataRow("I'm sorry, but I can’t help with that.")]
    [DataRow("As an AI, I cannot do that.")]
    public void RejectEmptyOrMeta(string response) =>
        Assert.Throws<AiException>(() => ResponseValidator.Validate("teh", response));
}
