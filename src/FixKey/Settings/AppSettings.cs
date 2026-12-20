using System.Text.Json.Serialization;
using System.Windows.Input;
using FixKey.Core;
using FixKey.Providers;

namespace FixKey.Settings;

internal readonly record struct Shortcut(uint Modifiers, int KeyCode)
{
    internal static Shortcut Menu => new(1, 0x51);
    internal static Shortcut Instant => new(3, 0x46);
    internal bool Valid => Modifiers is > 0 and < 16 && KeyCode is >= 0x20 and <= 0xFE
        and not (0x5B or 0x5C or >= 0xA0 and <= 0xA5) && KeyInterop.KeyFromVirtualKey(KeyCode) != Key.None;

    public override string ToString() =>
        ((Modifiers & 2) != 0 ? "Ctrl+" : "") + ((Modifiers & 1) != 0 ? "Alt+" : "") +
        ((Modifiers & 4) != 0 ? "Shift+" : "") + ((Modifiers & 8) != 0 ? "Win+" : "") +
        (KeyCode is >= 48 and <= 57 ? ((char)KeyCode).ToString() : KeyInterop.KeyFromVirtualKey(KeyCode).ToString());
}

internal sealed record Preset(string Name, string Instruction)
{
    internal static Preset[] Starters() =>
    [
        new("Translate to Natural English", "Translate into fluent, natural English. Keep the original meaning and tone."),
        new("Rewrite as Concise Bullet Points", "Rewrite as concise bullet points, one per line. Keep the core facts and order.")
    ];
}

internal sealed record AppSettings
{
    public string Provider { get; set; } = "";
    public string StudioModel { get; set; } = GeminiClient.Presets[0];
    [JsonIgnore] public string StudioKey { get; set; } = "";
    public string VertexModel { get; set; } = GeminiClient.Presets[0];
    public string Project { get; set; } = "";
    public string Location { get; set; } = "global";
    public bool Adc { get; set; }
    public string CredentialsPath { get; set; } = "";
    public string BaseUrl { get; set; } = OpenAiCompatibleProvider.Presets["OpenAI"];
    public string ChatModel { get; set; } = "";
    [JsonIgnore] public string ChatKey { get; set; } = "";
    public Shortcut Menu { get; set; } = Shortcut.Menu;
    public Shortcut Instant { get; set; } = Shortcut.Instant;
    public Preset[] Presets { get; set; } = Preset.Starters();
    public string Theme { get; set; } = "System";
    public bool Startup { get; set; }
    public int Timeout { get; set; } = 20;
    public override string ToString() => "FixKey settings";

    internal void Validate()
    {
        if (Provider is not ("" or "aistudio" or "vertex" or "openai") ||
            Theme is not ("System" or "Light" or "Dark") ||
            new[] { StudioModel, VertexModel, Project, Location, CredentialsPath, BaseUrl, ChatModel }.Any(s => s == null))
            throw new SessionError("Invalid settings. Check the provider and theme.");
        if (Timeout is < 5 or > 60) throw new SessionError("Enter a timeout from 5 to 60 seconds.");
        if (!Menu.Valid || !Instant.Valid) throw new SessionError("Use a modifier and a key for each shortcut.");
        if (Menu == Instant) throw new SessionError("Choose different shortcuts for the menu and Instant Fix.");
        if (new[] { Menu, Instant }.Any(s => s.Modifiers == 2 && s.KeyCode is 0x43 or 0x56 or 0x5A))
            throw new SessionError("Choose a different shortcut. FixKey needs Ctrl+C, Ctrl+V and Ctrl+Z for editing.");
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (Presets == null || Presets.Any(p => p == null || string.IsNullOrWhiteSpace(p.Name) ||
            string.IsNullOrWhiteSpace(p.Instruction) || !names.Add(p.Name.Trim())))
            throw new SessionError("Give every preset a unique name and a non-empty instruction.");
    }
}
