using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using FixKey.Core;
using FixKey.Providers;
using FixKey.Settings;
using FixKey.ViewModels;
using FixKey.Windows;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace FixKey.Tests;

[TestClass]
public class SettingsTests
{
    private readonly string folder = Directory.CreateTempSubdirectory("FixKey-test-").FullName;
    private const string Studio = "SYNTHETIC-STUDIO-SECRET";
    private const string Chat = "SYNTHETIC-CHAT-SECRET";

    [TestCleanup]
    public void Clean()
    {
        foreach (var file in Directory.GetFiles(folder)) File.Delete(file);
        Directory.Delete(folder);
    }

    private void AssertNoSecrets()
    {
        foreach (var file in Directory.GetFiles(folder))
        {
            var bytes = File.ReadAllBytes(file);
            foreach (var secret in new[] { Studio, Chat })
            {
                Assert.AreEqual(-1, bytes.AsSpan().IndexOf(Encoding.UTF8.GetBytes(secret)));
                Assert.AreEqual(-1, bytes.AsSpan().IndexOf(Encoding.Unicode.GetBytes(secret)));
            }
        }
    }

    [TestMethod]
    public void AtomicRoundTripUsesCurrentUserDpapiAndLeavesNoTemporaryFiles()
    {
        var store = new SettingsStore(folder);
        Assert.AreEqual("", store.Load().Provider);
        var original = new AppSettings { Provider = "aistudio", StudioKey = Studio, ChatKey = Chat };
        store.Save(original);
        AssertNoSecrets();
        var replacement = original with { Theme = "Dark", Timeout = 17 };
        store.Save(replacement);
        Assert.AreEqual(1, Directory.GetFiles(folder).Length);
        AssertNoSecrets();
        var read = store.Load();
        Assert.IsNull(store.Warning);
        Assert.AreEqual(Studio, read.StudioKey);
        Assert.AreEqual(Chat, read.ChatKey);
        Assert.AreEqual(17, read.Timeout);
        Assert.AreEqual("Dark", read.Theme);
        Assert.AreEqual(Shortcut.Menu, read.Menu);
        Assert.AreEqual(Shortcut.Instant, read.Instant);
        var json = JsonNode.Parse(File.ReadAllText(store.FilePath))!;
        Assert.AreEqual(1, (int)json["Version"]!);
        var encrypted = Convert.FromBase64String((string)json["StudioSecret"]!);
        Assert.AreEqual(Studio, Encoding.UTF8.GetString(ProtectedData.Unprotect(encrypted, null, DataProtectionScope.CurrentUser)));
        Assert.IsFalse(read.ToString().Contains(Studio));
        Assert.IsFalse(JsonSerializer.Serialize(read).Contains(Chat));
    }

    [TestMethod]
    public void DamagedFileIsQuarantinedEncryptedAndNoTextEntersDiagnostics()
    {
        var store = new SettingsStore(folder);
        File.WriteAllText(store.FilePath, "{broken" + Studio);
        Assert.AreEqual("", store.Load().Provider);
        Assert.IsNotNull(store.Warning);
        Assert.IsFalse(store.Warning.Contains(Studio));
        var backup = Directory.GetFiles(folder, "*.dpapi").Single();
        var contents = ProtectedData.Unprotect(File.ReadAllBytes(backup), null, DataProtectionScope.CurrentUser);
        Assert.AreEqual("{broken" + Studio, Encoding.UTF8.GetString(contents));
        store.Save(new AppSettings { ChatKey = Chat });
        AssertNoSecrets();
        Assert.IsFalse(App.Describe(new Exception(Studio)).Contains(Studio));
    }

    [TestMethod]
    public void DecryptionFailureKeepsOtherKeyAndPreferences()
    {
        var store = new SettingsStore(folder);
        store.Save(new AppSettings { StudioKey = Studio, ChatKey = Chat, Theme = "Light" });
        var doc = JsonNode.Parse(File.ReadAllText(store.FilePath))!;
        doc["StudioSecret"] = Convert.ToBase64String(new byte[48]);
        File.WriteAllText(store.FilePath, doc.ToJsonString());
        var result = store.Load();
        Assert.AreEqual("", result.StudioKey);
        Assert.AreEqual(Chat, result.ChatKey);
        Assert.AreEqual("Light", result.Theme);
        StringAssert.Contains(store.Warning!, "Re-enter");
        AssertNoSecrets();
    }

    [TestMethod]
    public void FutureVersionIsNeverOverwritten()
    {
        var store = new SettingsStore(folder);
        store.Save(new());
        var doc = JsonNode.Parse(File.ReadAllText(store.FilePath))!;
        doc["Version"] = 100;
        File.WriteAllText(store.FilePath, doc.ToJsonString());
        store.Load();
        Assert.Throws<SessionError>(() => store.Save(new()));
        Assert.AreEqual(doc.ToJsonString(), File.ReadAllText(store.FilePath));
    }

    [TestMethod]
    public void KeyReplacementAndClearingAreExplicitAndEndpointBound()
    {
        var saved = new AppSettings { Provider = "openai", ChatModel = "model", StudioKey = Studio, ChatKey = Chat };
        var vm = new SettingsViewModel(saved);
        Assert.AreEqual(Chat, vm.Build("", "").ChatKey);
        Assert.AreEqual("different", vm.Build("", "different").ChatKey);
        vm.EndpointIndex = 3;
        Assert.Throws<SessionError>(() => vm.Build("", ""));
        vm.ClearChat = true;
        Assert.AreEqual("", vm.Build("", "").ChatKey);
        vm.ClearStudio = true;
        Assert.AreEqual("", vm.Build("", "").StudioKey);
        Assert.AreEqual(Chat, saved.ChatKey);
        Assert.AreEqual("https://api.openai.com/v1", saved.BaseUrl);
    }

    [TestMethod]
    public void VertexPickerExtractsProjectAndKeepsFileOutOfSettings()
    {
        var vm = new SettingsViewModel(new AppSettings { Provider = "vertex" });
        string file = Path.Combine(folder, "sample.json");
        File.WriteAllText(file, JsonSerializer.Serialize(new { type = "service_account", project_id = "source-project", private_key = Studio }));
        vm.Browse(file);
        Assert.AreEqual("source-project", vm.Project);
        vm.Project = "override-project";
        vm.Draft.Adc = true;
        var store = new SettingsStore(folder);
        store.Save(vm.Build("", ""));
        var saved = store.Load();
        Assert.AreEqual("override-project", saved.Project);
        Assert.AreEqual(file, saved.CredentialsPath);
        Assert.IsFalse(File.ReadAllText(store.FilePath).Contains(Studio));
        Assert.IsTrue(saved.Adc);
        Assert.Throws<AiException>(() => VertexCredentials.ValidateFile(file));
    }

    [TestMethod]
    public void ConflictingSecondRegistrationRollsBackFirstAndAllowsSwapping()
    {
        Dictionary<int, Shortcut> os = [];
        var blocked = new Shortcut(3, 0x4B);
        using var bindings = new ShortcutBindings((id, chord) => chord != blocked && os.TryAdd(id, chord),
            id => os.Remove(id));
        bindings.Apply(Shortcut.Menu, Shortcut.Instant, () => { });
        var original = os.ToArray();
        int commits = 0;
        Assert.Throws<SessionError>(() => bindings.Apply(new(1, 0x41), blocked, () => commits++));
        Assert.AreEqual(0, commits);
        CollectionAssert.AreEqual(original, os.ToArray());
        Assert.Throws<IOException>(() => bindings.Apply(new(1, 0x41), Shortcut.Instant, () => throw new IOException()));
        CollectionAssert.AreEqual(original, os.ToArray());
        Assert.IsTrue(bindings.TryResolve(original[0].Key, out var direct) && !direct);
        bindings.Apply(Shortcut.Instant, Shortcut.Menu, () => commits++);
        Assert.IsTrue(bindings.TryResolve(original[0].Key, out direct) && direct);
        Assert.AreEqual(1, commits);
        Assert.AreEqual(2, os.Count);
    }

    [TestMethod]
    public void PortableStartupRefreshOnlyWritesWhenEnabledAndPathChanged()
    {
        string? entry = "old";
        int writes = 0;
        var service = new StartupService(() => entry, value => { entry = value; writes++; }, @"D:\Portable Apps\FixKey.exe");
        service.RefreshPath(false);
        Assert.AreEqual(0, writes);
        service.RefreshPath(true);
        Assert.AreEqual("\"D:\\Portable Apps\\FixKey.exe\"", entry);
        service.RefreshPath(true);
        Assert.AreEqual(1, writes);
    }

    [TestMethod]
    public void ResumeReacquiresLostRegistrationWithoutDisablingOtherShortcutOnConflict()
    {
        Dictionary<int, Shortcut> os = [];
        bool conflict = false;
        var alerts = new List<string>();
        using var bindings = new ShortcutBindings((id, chord) =>
            !(conflict && chord == Shortcut.Menu) && os.TryAdd(id, chord), id => os.Remove(id));
        bindings.Apply(Shortcut.Menu, Shortcut.Instant, () => { });
        var stale = os.Keys.ToArray();
        os.Clear();
        conflict = true;
        bindings.Renew(Shortcut.Menu, Shortcut.Instant, alerts.Add);
        Assert.AreEqual(1, alerts.Count);
        Assert.IsTrue(bindings.TryResolve(os.Single().Key, out bool instant) && instant);
        foreach (var id in stale) Assert.IsFalse(bindings.TryResolve(id, out _));
        conflict = false;
        bindings.Renew(Shortcut.Menu, Shortcut.Instant, alerts.Add);
        Assert.AreEqual(2, os.Count);
        Assert.AreEqual(1, alerts.Count);
    }

    [TestMethod]
    public void StartupOnlyUpdatesItsOwnValueAndRollsBackOnPersistenceFailure()
    {
        var registry = new Dictionary<string, string> { ["Other"] = "untouched" };
        var service = new StartupService(() => registry.GetValueOrDefault("FixKey"), value =>
        {
            if (value == null) registry.Remove("FixKey");
            else registry["FixKey"] = value;
        }, @"C:\Portable Apps\FixKey.exe");
        service.Apply(true, () => { });
        Assert.AreEqual("\"C:\\Portable Apps\\FixKey.exe\"", registry["FixKey"]);
        Assert.Throws<IOException>(() => service.Apply(false, () => throw new IOException()));
        Assert.IsTrue(registry.ContainsKey("FixKey"));
        service.Apply(false, () => { });
        Assert.IsFalse(registry.ContainsKey("FixKey"));
        Assert.AreEqual("untouched", registry["Other"]);
    }

    [TestMethod]
    public void PresetEditorPersistsOrderAndMenuUsesNewInstructions()
    {
        var store = new SettingsStore(folder);
        var vm = new SettingsViewModel(new AppSettings { Provider = "aistudio", StudioKey = Studio });
        vm.Add();
        Assert.Throws<SessionError>(() => vm.Build("", ""));
        vm.Selected!.Name = "Friendly";
        vm.Selected.Instruction = "Use a warm tone.";
        vm.Move(-1);
        vm.Move(-1);
        store.Save(vm.Build("", ""));
        var next = store.Load();
        Assert.AreEqual(3, next.Presets.Length);
        var menu = new ActionMenuViewModel(next.Presets);
        menu.Choose(4);
        Assert.AreEqual("Use a warm tone.", menu.Choose(5)!.Instruction);
        vm.Selected.Name = vm.Presets[1].Name;
        Assert.Throws<SessionError>(() => vm.Build("", ""));
        vm.Remove();
        Assert.AreEqual(2, vm.Presets.Count);
    }

    [TestMethod]
    [DataRow(4)]
    [DataRow(61)]
    public void InvalidValuesLeaveLastFileIntact(int seconds)
    {
        var store = new SettingsStore(folder);
        var valid = new AppSettings();
        store.Save(valid);
        Assert.Throws<SessionError>(() => store.Save(valid with { Timeout = seconds }));
        Assert.Throws<SessionError>(() => store.Save(valid with { Menu = valid.Instant }));
        Assert.Throws<SessionError>(() => store.Save(valid with { Menu = new(0, 65) }));
        Assert.Throws<SessionError>(() => store.Save(valid with { Menu = new(1, 0) }));
        Assert.AreEqual(20, store.Load().Timeout);
        Assert.IsNull(store.Warning);
    }

    [TestMethod]
    public async Task ProbeUsesUnsavedValuesAndNeverPersistsThem()
    {
        var saved = new AppSettings { Provider = "vertex", StudioKey = Studio };
        AppSettings? tested = null;
        var vm = new SettingsViewModel(saved, next =>
        {
            tested = next;
            return new MockProvider(0);
        });
        vm.ProviderIndex = 0;
        vm.Draft.StudioModel = "custom-model";
        vm.Seconds = "14";
        var status = await vm.ProbeAsync("replacement", "", default);
        StringAssert.Contains(status, "Connection OK");
        StringAssert.Contains(status, "ms");
        Assert.IsNotNull(tested);
        Assert.AreEqual("replacement", tested.StudioKey);
        Assert.AreEqual("custom-model", tested.StudioModel);
        Assert.AreEqual("aistudio", tested.Provider);
        Assert.AreEqual(14, tested.Timeout);
        Assert.AreEqual("vertex", saved.Provider);
        Assert.AreEqual(Studio, saved.StudioKey);
        Assert.IsFalse(status.Contains("replacement"));
        Assert.AreEqual(0, Directory.GetFiles(folder).Length);
    }

    [TestMethod]
    public void BlankStudioKeyKeepsSavedKeyAndExplicitClearPausesEditing()
    {
        var vm = new SettingsViewModel(new AppSettings { Provider = "aistudio", StudioKey = Studio });
        Assert.AreEqual(Studio, vm.Build("", "").StudioKey);
        vm.ClearStudio = true;
        var next = vm.Build("", "");
        Assert.AreEqual("", next.StudioKey);
        Assert.AreEqual("", next.Provider);
    }

    [TestMethod]
    public void ExplicitMockAndSessionSettingsNeverMutateSavedConfiguration()
    {
        var saved = new AppSettings { Provider = "aistudio", StudioKey = Studio };
        var env = new Dictionary<string,string> { ["FIXKEY_MODEL"] = "session-model" };
        var runtime = ProviderFactory.Create([], key => env.GetValueOrDefault(key), saved);
        Assert.AreEqual("session-model", runtime.Model);
        Assert.AreEqual("gemini-3.5-flash-lite", saved.StudioModel);
        Assert.IsInstanceOfType<MockProvider>(ProviderFactory.Create(["--mock"], key => env.GetValueOrDefault(key), saved).Provider);
        Assert.IsInstanceOfType<AiStudioProvider>(ProviderFactory.Create([], _ => null, saved).Provider);
    }
}
