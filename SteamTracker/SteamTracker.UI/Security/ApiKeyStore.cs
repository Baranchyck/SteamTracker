using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace SteamTracker.UI.Security;

/// <summary>
/// Ключ Steam API, який користувач ввів у застосунку. Файл зашифровано DPAPI:
/// прочитати його може лише той самий користувач Windows на цьому ж комп'ютері.
/// </summary>
public sealed class ApiKeyStore
{
    private readonly string _path;

    public ApiKeyStore(string path)
    {
        _path = path;
    }

    public static string GetDefaultPath() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SteamTracker", "steam-api-key.bin");

    /// <summary>null — ключ ще не зберігали або файл неможливо прочитати; тоді його просто введуть знову.</summary>
    public string? Load()
    {
        try
        {
            return Encoding.UTF8.GetString(
                ProtectedData.Unprotect(File.ReadAllBytes(_path), null, DataProtectionScope.CurrentUser));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException)
        {
            return null;
        }
    }

    public void Save(string apiKey)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        File.WriteAllBytes(_path,
            ProtectedData.Protect(Encoding.UTF8.GetBytes(apiKey), null, DataProtectionScope.CurrentUser));
    }
}
