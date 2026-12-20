using System.IO;
using System.Text.Json;
using System.Security.Cryptography;

namespace FixKey.Settings;

internal sealed class SettingsStore(string folder)
{
    internal static string DefaultFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FixKey");
    internal string FilePath => Path.Combine(folder, "settings.json");
    private sealed record Document(int Version, AppSettings Settings, string StudioSecret, string ChatSecret);
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, RespectNullableAnnotations = true };
    internal string? Warning { get; private set; }
    private bool blocked;

    internal AppSettings Load()
    {
        Warning = null;
        blocked = false;
        if (!File.Exists(FilePath)) return new();
        try
        {
            byte[] bytes = File.ReadAllBytes(FilePath);
            try
            {
                var doc = JsonSerializer.Deserialize<Document>(bytes, Json) ?? throw new JsonException();
                if (doc.Version > 1)
                {
                    blocked = true;
                    Warning = "These settings need a newer FixKey version. Update FixKey before saving.";
                    return new();
                }
                if (doc.Version != 1 || doc.Settings == null || doc.StudioSecret == null || doc.ChatSecret == null)
                    throw new JsonException();
                doc.Settings.Validate();
                doc.Settings.StudioKey = Decode(doc.StudioSecret);
                doc.Settings.ChatKey = Decode(doc.ChatSecret);
                return doc.Settings;
            }
            catch (Exception ex) when (ex is JsonException or Core.SessionError)
            {
                // A damaged or manually edited file could contain raw secrets.
                File.WriteAllBytes(Path.Combine(folder, $"corrupt-{Guid.NewGuid():N}.dpapi"), SecretStore.Protect(bytes));
                File.Delete(FilePath);
                Warning = "Damaged settings were backed up securely. Set up your provider again.";
            }
        }
        catch (Exception)
        {
            blocked = true;
            Warning = "Cannot read or back up settings. Check folder permissions and restart FixKey.";
        }
        return new();
    }

    private string Decode(string secret)
    {
        try { return SecretStore.Open(secret); }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            Warning = "A saved key could not be decrypted. Re-enter it before using that provider.";
            return "";
        }
    }

    internal void Save(AppSettings settings)
    {
        if (blocked) throw new Core.SessionError(Warning!);
        settings.Validate();
        var doc = new Document(1, settings, SecretStore.Seal(settings.StudioKey), SecretStore.Seal(settings.ChatKey));
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(doc, Json);
        Directory.CreateDirectory(folder);
        string temp = Path.Combine(folder, $".{Guid.NewGuid():N}.tmp");
        try
        {
            using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                file.Write(bytes);
                file.Flush(true);
            }
            if (File.Exists(FilePath)) File.Replace(temp, FilePath, null);
            else File.Move(temp, FilePath);
            Warning = null;
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
