using System.IO;
namespace DonationRoulette;

public static class PortableMusic
{
    public static Candidate Resolve(Candidate song,string directory)
    {
        var packaged=Path.Combine(directory,"Music",Path.GetFileName(song.Reference));
        // Package-owned tracks follow the updated package, including old queued snapshots.
        if(File.Exists(packaged)&&(song.Id.StartsWith("bikini22000:",StringComparison.Ordinal)||!File.Exists(song.Reference)))
            return song with{Reference=packaged};
        return song;
    }
    public static string DirectoryPath=>Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,".."));
}
