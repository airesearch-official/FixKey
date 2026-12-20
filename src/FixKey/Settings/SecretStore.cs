using System.Security.Cryptography;
using System.Text;

namespace FixKey.Settings;

internal static class SecretStore
{
    internal static string Seal(string value)
    {
        if (value.Length == 0) return "";
        byte[] bytes = Encoding.UTF8.GetBytes(value);
        try { return Convert.ToBase64String(Protect(bytes)); }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }

    internal static byte[] Protect(byte[] data) =>
        ProtectedData.Protect(data, null, DataProtectionScope.CurrentUser);

    internal static string Open(string value)
    {
        if (value.Length == 0) return "";
        var bytes = ProtectedData.Unprotect(Convert.FromBase64String(value), null, DataProtectionScope.CurrentUser);
        try { return Encoding.UTF8.GetString(bytes); }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }
}
