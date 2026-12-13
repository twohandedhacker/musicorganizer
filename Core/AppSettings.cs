using System.IO;
using System.Text.Json;

namespace MusicOrganizer.Core;

/// <summary>All user-configurable options. Persisted as JSON in %AppData%\MusicOrganizer.</summary>
public sealed class AppSettings
{
    public static readonly (string Name, string? Template)[] FolderPresets =
    {
        ("Artist › Album", @"{Artist}\{Album}"),
        ("Artist › Year - Album", @"{Artist}\{Year} - {Album}"),
        ("Album Artist › Album", @"{AlbumArtist}\{Album}"),
        ("Genre › Artist › Album", @"{Genre}\{Artist}\{Album}"),
        ("Year › Artist - Album", @"{Year}\{Artist} - {Album}"),
        ("Decade › Artist › Album", @"{Decade}\{Artist}\{Album}"),
        ("First letter › Artist › Album", @"{FirstLetter}\{Artist}\{Album}"),
        ("Artist only", @"{Artist}"),
        ("Custom…", null),
    };

    public static readonly (string Name, string? Template)[] FilePresets =
    {
        ("Keep original file name", ""),
        ("01 - Title", "{Track} - {Title}"),
        ("Artist - Title", "{Artist} - {Title}"),
        ("01 - Artist - Title", "{Track} - {Artist} - {Title}"),
        ("1-01 Title (disc-track)", "{Disc}-{Track} {Title}"),
        ("Custom…", null),
    };

    public static readonly string[] AllExtensions =
        { "mp3", "flac", "m4a", "aac", "ogg", "opus", "wma", "wav", "aiff", "ape", "wv" };

    public static readonly string[] Tokens =
        { "{Artist}", "{AlbumArtist}", "{Album}", "{Title}", "{Track}", "{Disc}", "{Year}",
          "{Decade}", "{Genre}", "{Composer}", "{FirstLetter}", "{Ext}" };

    // Folders
    public string SourceFolder { get; set; } = "";
    public string DestinationFolder { get; set; } = ""; // empty = same as source

    // Structure
    public int FolderPreset { get; set; } = 1;
    public string CustomFolderTemplate { get; set; } = @"{Genre}\{Artist}\{Year} - {Album}";
    public int FilePreset { get; set; } = 1;
    public string CustomFileTemplate { get; set; } = "{Track} - {Artist} - {Title}";

    // Behaviour
    public int Action { get; set; } = 1;   // 0 = Copy, 1 = Move
    public int Conflict { get; set; } = 1; // 0 Skip, 1 Add number, 2 Overwrite, 3 Keep larger
    public bool IncludeSubfolders { get; set; } = true;
    public bool PreferAlbumArtist { get; set; } = true;
    public bool GroupCompilations { get; set; } = true;
    public bool DiscSubfolders { get; set; } = false;
    public bool MoveTheToEnd { get; set; } = false;
    public bool PadTrackNumbers { get; set; } = true;
    public bool RemoveEmptyFolders { get; set; } = true;
    public bool IncludeCompanionFiles { get; set; } = true;

    // Fallback text for missing tags
    public string UnknownArtist { get; set; } = "Unknown Artist";
    public string UnknownAlbum { get; set; } = "Unknown Album";
    public string UnknownYear { get; set; } = "Unknown Year";
    public string UnknownGenre { get; set; } = "Unknown Genre";

    public List<string> Extensions { get; set; } = new(AllExtensions);
    public int Theme { get; set; } = 0; // 0 System, 1 Light, 2 Dark

    public bool IsMove => Action == 1;

    public string FolderTemplate =>
        FolderPresets[Math.Clamp(FolderPreset, 0, FolderPresets.Length - 1)].Template ?? CustomFolderTemplate;

    /// <summary>Empty string means "keep the original file name".</summary>
    public string FileTemplate =>
        FilePresets[Math.Clamp(FilePreset, 0, FilePresets.Length - 1)].Template ?? CustomFileTemplate;

    public string EffectiveDestination =>
        string.IsNullOrWhiteSpace(DestinationFolder) ? SourceFolder : DestinationFolder;

    public static string DataDir
    {
        get
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MusicOrganizer");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    private static string FilePath => Path.Combine(DataDir, "settings.json");
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
        }
        catch { /* corrupt settings: fall back to defaults */ }
        return new AppSettings();
    }

    public void Save()
    {
        try { File.WriteAllText(FilePath, JsonSerializer.Serialize(this, JsonOpts)); }
        catch { /* non-fatal */ }
    }
}
