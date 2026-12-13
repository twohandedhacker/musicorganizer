using System.IO;

namespace MusicOrganizer.Core;

/// <summary>The metadata we care about for one audio file.</summary>
public sealed class TrackInfo
{
    public string Path { get; init; } = "";
    public string Artist { get; set; } = "";
    public string AlbumArtist { get; set; } = "";
    public string Album { get; set; } = "";
    public string Title { get; set; } = "";
    public string Genre { get; set; } = "";
    public string Composer { get; set; } = "";
    public uint Track { get; set; }
    public uint Disc { get; set; }
    public uint DiscCount { get; set; }
    public uint Year { get; set; }

    /// <summary>Reads tags with TagLib#. Falls back to parsing "Artist - Title" from the file name.</summary>
    public static TrackInfo Read(string path)
    {
        var info = new TrackInfo { Path = path };
        using (var file = TagLib.File.Create(path))
        {
            var t = file.Tag;
            info.Artist = Clean(t.FirstPerformer);
            info.AlbumArtist = Clean(t.FirstAlbumArtist);
            info.Album = Clean(t.Album);
            info.Title = Clean(t.Title);
            info.Genre = Clean(t.FirstGenre);
            info.Composer = Clean(t.FirstComposer);
            info.Track = t.Track;
            info.Disc = t.Disc;
            info.DiscCount = t.DiscCount;
            info.Year = t.Year;
        }

        var name = System.IO.Path.GetFileNameWithoutExtension(path);
        if (info.Artist.Length == 0 || info.Title.Length == 0)
        {
            var dash = name.IndexOf(" - ", StringComparison.Ordinal);
            if (dash > 0)
            {
                var left = name[..dash].Trim();
                // Skip a leading track number like "01 - Title"
                if (!left.All(char.IsDigit) && info.Artist.Length == 0) info.Artist = left;
                if (info.Title.Length == 0) info.Title = name[(dash + 3)..].Trim();
            }
        }
        if (info.Title.Length == 0) info.Title = name;
        return info;
    }

    private static string Clean(string? s) => (s ?? "").Replace('\0', ' ').Trim();
}
