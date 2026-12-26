using System.Security.Cryptography;
using System.Text;

namespace TypingToggle;

public class TokenStore(string path)
{
    public string? Load()
    {
        if (!File.Exists(path))
            return null;

        try
        {
            var data = ProtectedData.Unprotect(File.ReadAllBytes(path), null, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(data);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    public void Save(string token)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var data = ProtectedData.Protect(Encoding.UTF8.GetBytes(token), null, DataProtectionScope.CurrentUser);
        File.WriteAllBytes(path, data);
    }

    public void Delete()
    {
        if (File.Exists(path))
            File.Delete(path);
    }
}
