using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace DonationRoulette;

public sealed class LocalSecrets
{
    public string Screen {get;}
    public string Bridge {get;}
    public LocalSecrets(string root)
    {
        Screen=Load(Path.Combine(root,"screen.secret"));Bridge=Load(Path.Combine(root,"bridge.secret"));
    }
    private static string Load(string path)
    {
        if(File.Exists(path))return Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser));
        var secret=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var encrypted=ProtectedData.Protect(Encoding.UTF8.GetBytes(secret),null,DataProtectionScope.CurrentUser);
        using var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);file.Write(encrypted);file.Flush(true);return secret;
    }
    public static bool Matches(string provided,string expected)=>CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(provided),Encoding.UTF8.GetBytes(expected));
}
