using System.IO;

namespace DonationRoulette;

public static class DataDirectoryLock
{
    public static FileStream Acquire(string directory)=>new(Path.Combine(directory,"instance.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
}
