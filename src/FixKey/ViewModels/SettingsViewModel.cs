using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using FixKey.Core;
using FixKey.Providers;
using FixKey.Settings;
using FixKey.Themes;
using Shortcut = FixKey.Settings.Shortcut;

namespace FixKey.ViewModels;

internal sealed class EditablePreset(Preset preset) : ObservableObject
{
    public string Name { get => field; set => SetProperty(ref field, value); } = preset.Name;
    public string Instruction { get => field; set => SetProperty(ref field, value); } = preset.Instruction;
}

internal sealed class SettingsViewModel : ObservableObject
{
    private AppSettings original;
    private const string Saved = "✓ Settings saved";
    private readonly Func<AppSettings, IAiProvider> testProvider;
    private static readonly string[] Ids = ["aistudio", "vertex", "openai", ""];
    public string[] Providers { get; } = ["Google AI Studio", "Google Vertex AI", "OpenAI-Compatible", "Not configured"];
    public string[] Models => GeminiClient.Presets;
    public string[] Locations { get; } = ["global", "us-central1", "asia-south1", "europe-west4"];
    public string[] Themes { get; } = ["System", "Dark", "Light"];
    public string[] Endpoints { get; } = ["OpenAI", "OpenRouter", "Groq", "Local Ollama", "Custom"];
    public AppSettings Draft { get; }
    public string Seconds { get; set; }
    public ObservableCollection<EditablePreset> Presets { get; }
    public EditablePreset? Selected { get => field; set => SetProperty(ref field, value); }
    public string Message { get => field; set => SetProperty(ref field, value); } = "";
    public bool Error { get => field; set => SetProperty(ref field, value); }
    public bool ClearStudio { get; set; }
    public bool ClearChat { get; set; }
    public bool HasStudio => original.StudioKey.Length > 0;
    public bool HasChat => original.ChatKey.Length > 0;
    public string MenuText => Draft.Menu.ToString();
    public string InstantText => Draft.Instant.ToString();
    public string Project { get => Draft.Project; set { Draft.Project = value; OnPropertyChanged(); } }
    public string FilePath => Draft.CredentialsPath;
    public bool UseAdc
    {
        get => Draft.Adc;
        set { Draft.Adc = value; OnPropertyChanged(); }
    }
    public string Url { get => Draft.BaseUrl; set { Draft.BaseUrl = value; OnPropertyChanged(); } }
    public string Theme
    {
        get => Draft.Theme;
        set
        {
            if (value == null || Draft.Theme == value) return;
            Draft.Theme = value;
            ThemeService.Select(value);
            OnPropertyChanged();
        }
    }

    public int ProviderIndex
    {
        get => Array.IndexOf(Ids, Draft.Provider);
        set
        {
            if (value < 0 || value >= Ids.Length) return;
            Draft.Provider = Ids[value];
            OnPropertyChanged();
            Message = "";
        }
    }

    public int EndpointIndex
    {
        get => field;
        set
        {
            if (!SetProperty(ref field, value) || value < 0 || value >= Endpoints.Length - 1) return;
            Url = OpenAiCompatibleProvider.Presets[value == 3 ? "Ollama" : Endpoints[value]];
        }
    }

    internal SettingsViewModel(AppSettings saved, Func<AppSettings, IAiProvider>? testProvider = null)
    {
        this.testProvider = testProvider ?? (settings => ProviderFactory.Create([], _ => null, settings).Provider!);
        original = saved;
        Draft = saved with { Provider = saved.Provider == "" ? "aistudio" : saved.Provider };
        Seconds = saved.Timeout.ToString();
        Presets = new(saved.Presets.Select(p => new EditablePreset(p)));
        Selected = Presets.FirstOrDefault();
        int index = Array.IndexOf(OpenAiCompatibleProvider.Presets.Values.ToArray(), saved.BaseUrl);
        EndpointIndex = index == -1 ? 4 : index;
    }

    internal void Browse(string file)
    {
        string id = VertexCredentials.ResolveProject(null, file);
        Draft.CredentialsPath = file;
        UseAdc = false;
        Project = id;
        OnPropertyChanged(nameof(FilePath));
    }

    internal void SetShortcut(bool instant, Shortcut value)
    {
        if (!value.Valid) throw new SessionError("Press Alt, Ctrl, Shift or Win together with a key.");
        if (instant) Draft.Instant = value;
        else Draft.Menu = value;
        OnPropertyChanged(instant ? nameof(InstantText) : nameof(MenuText));
    }

    internal void Reset()
    {
        SetShortcut(false, Shortcut.Menu);
        SetShortcut(true, Shortcut.Instant);
    }

    internal void Add()
    {
        var item = new EditablePreset(new("", ""));
        Presets.Add(item);
        Selected = item;
    }

    internal void Remove()
    {
        if (Selected == null) return;
        int i = Presets.IndexOf(Selected);
        Presets.RemoveAt(i);
        Selected = Presets.Count == 0 ? null : Presets[Math.Min(i, Presets.Count - 1)];
    }

    internal void Move(int delta)
    {
        if (Selected == null) return;
        int i = Presets.IndexOf(Selected);
        if (i + delta >= 0 && i + delta < Presets.Count) Presets.Move(i, i + delta);
    }

    internal AppSettings Build(string studio, string chat, bool testing = false)
    {
        if (!int.TryParse(Seconds, out int timeout) || timeout is < 5 or > 60)
            throw new SessionError("In General, enter a timeout from 5 to 60 seconds.");
        var next = Draft with
        {
            StudioKey = ClearStudio ? "" : string.IsNullOrWhiteSpace(studio) ? original.StudioKey : studio.Trim(),
            ChatKey = ClearChat ? "" : string.IsNullOrWhiteSpace(chat) ? original.ChatKey : chat.Trim(),
            Presets = Presets.Select(p => new Preset(p.Name.Trim(), p.Instruction.Trim())).ToArray(),
            Timeout = timeout,
            BaseUrl = Draft.BaseUrl.Trim(),
            Project = Draft.Project.Trim(),
            Location = Draft.Location.Trim(),
            VertexModel = Draft.VertexModel.Trim(),
            StudioModel = Draft.StudioModel.Trim(),
            ChatModel = Draft.ChatModel.Trim()
        };
        if (!testing)
        {
            if (next.Provider == "aistudio" && ClearStudio) next.Provider = "";
            next.Validate();
        }
        if (next.Provider == "openai" || !testing)
        {
            if (HasChat && !ClearChat && string.IsNullOrWhiteSpace(chat) && !ProviderFactory.SameEndpoint(original.BaseUrl, next.BaseUrl))
                throw new SessionError("The server changed. Replace or clear the saved OpenAI-compatible key.");
            try { _ = new OpenAiCompatibleProvider(next.BaseUrl, "validation"); }
            catch (AiException) { throw new SessionError("Enter an HTTPS base URL or a local HTTP address without credentials or a query."); }
        }
        if (next.Provider == "vertex")
        {
            if (!next.Adc)
            {
                if (next.CredentialsPath.Length == 0) throw new SessionError("Browse for a service account JSON file or select ADC.");
                next.Project = VertexCredentials.ResolveProject(next.Project, next.CredentialsPath);
                VertexCredentials.ValidateFile(next.CredentialsPath);
            }
            if (next.Project.Length == 0) throw new SessionError("Enter your Google Cloud project ID.");
        }
        if (testing && next.Provider.Length == 0) throw new SessionError("Choose a provider first.");
        if (!testing) _ = ProviderFactory.Create([], _ => null, next);
        return next;
    }

    internal async Task<string> ProbeAsync(string studio, string chat, CancellationToken token)
    {
        var settings = Build(studio, chat, true);
        var provider = testProvider(settings);
        var clock = Stopwatch.StartNew();
        await provider.TestConnectionAsync(token);
        return $"Connection OK  ·  {clock.ElapsedMilliseconds} ms";
    }

    internal void AcceptSaved(AppSettings saved)
    {
        original = saved;
        Draft.Provider = saved.Provider;
        ClearStudio = ClearChat = false;
        OnPropertyChanged(nameof(ProviderIndex));
        OnPropertyChanged(nameof(ClearStudio));
        OnPropertyChanged(nameof(ClearChat));
        OnPropertyChanged(nameof(HasStudio));
        OnPropertyChanged(nameof(HasChat));
        Report(Saved);
    }

    internal void ClearConfirmation()
    {
        if (Message == Saved) Message = "";
    }

    internal void Report(string text, bool error = false)
    {
        Error = error;
        Message = text;
    }
}
