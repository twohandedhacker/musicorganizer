using System.IO;
using System.Text.RegularExpressions;

namespace MusicOrganizer.Core;

/// <summary>Turns a track + settings into a relative destination path like "Artist\Album\01 - Title.mp3".</summary>
public static class PathBuilder
{
    private static readonly Regex TokenRx = new(@"\{(\w+)\}", RegexOptions.Compiled);
    private static readonly HashSet<char> Invalid = new(Path.GetInvalidFileNameChars().Concat("<>:\"/\\|?*"));
    private static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };
    private const int MaxPart = 100;

    public static string BuildRelative(TrackInfo t, AppSettings s)
    {
        var parts = s.FolderTemplate
            .Split('\\', '/')
            .Select(p => Sanitize(Expand(p, t, s, inFolder: true)))
            .Where(p => p.Length > 0)
            .ToList();

        if (s.DiscSubfolders && (t.DiscCount > 1 || t.Disc > 1))
            parts.Add($"Disc {Math.Max(1u, t.Disc)}");

        var ext = Path.GetExtension(t.Path);
        var fileTpl = s.FileTemplate;
        var name = fileTpl.Length == 0
            ? Path.GetFileNameWithoutExtension(t.Path)
            : Sanitize(Expand(fileTpl.Replace('\\', ' ').Replace('/', ' '), t, s, inFolder: false));
        if (name.Length == 0) name = Sanitize(Path.GetFileNameWithoutExtension(t.Path));

        parts.Add(name + ext.ToLowerInvariant());
        return Path.Combine(parts.ToArray());
    }

    public static string Expand(string template, TrackInfo t, AppSettings s, bool inFolder) =>
        TokenRx.Replace(template, m => Token(m.Groups[1].Value, t, s, inFolder));

    private static string Token(string token, TrackInfo t, AppSettings s, bool inFolder)
    {
        string artist = inFolder && s.PreferAlbumArtist && t.AlbumArtist.Length > 0 ? t.AlbumArtist : t.Artist;
        switch (token.ToLowerInvariant())
        {
            case "artist": return Or(The(artist, s), s.UnknownArtist);
            case "albumartist": return Or(The(Or(t.AlbumArtist, t.Artist), s), s.UnknownArtist);
            case "album": return Or(t.Album, s.UnknownAlbum);
            case "title": return t.Title;
            case "genre": return Or(t.Genre, s.UnknownGenre);
            case "composer": return Or(t.Composer, s.UnknownArtist);
            case "year": return t.Year > 0 ? t.Year.ToString() : s.UnknownYear;
            case "decade": return t.Year > 0 ? $"{t.Year / 10 * 10}s" : s.UnknownYear;
            case "track": return t.Track == 0 ? "" : s.PadTrackNumbers ? t.Track.ToString("00") : t.Track.ToString();
            case "disc": return Math.Max(1u, t.Disc).ToString();
            case "ext": return Path.GetExtension(t.Path).TrimStart('.').ToLowerInvariant();
            case "firstletter":
                var a = StripThe(Or(artist, s.UnknownArtist));
                return a.Length > 0 && char.IsLetter(a[0]) ? char.ToUpperInvariant(a[0]).ToString() : "#";
            default: return "{" + token + "}";
        }
    }

    private static string Or(string a, string b) => string.IsNullOrWhiteSpace(a) ? b : a;

    private static string The(string name, AppSettings s) =>
        s.MoveTheToEnd && name.StartsWith("The ", StringComparison.OrdinalIgnoreCase) && name.Length > 4
            ? $"{name[4..]}, {name[..3]}"
            : name;

    private static string StripThe(string name) =>
        name.StartsWith("The ", StringComparison.OrdinalIgnoreCase) && name.Length > 4 ? name[4..] : name;

    /// <summary>Makes a single path segment safe for Windows.</summary>
    public static string Sanitize(string part)
    {
        var chars = part.Select(c => c == ':' ? '-' : Invalid.Contains(c) || char.IsControl(c) ? '_' : c).ToArray();
        var s = Regex.Replace(new string(chars), @"\s+", " ").Trim();
        // Clean up dangling separators left by empty tokens, e.g. " - Title" or "01 -"
        s = Regex.Replace(s, @"^(\s*-\s*)+|(\s*-\s*)+$", "").Trim();
        if (s.Length > MaxPart) s = s[..MaxPart].Trim();
        s = s.TrimEnd('.', ' ');
        if (Reserved.Contains(s)) s = "_" + s;
        return s;
    }
}
