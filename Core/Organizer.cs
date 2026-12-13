using System.IO;
using System.Text.Json;

namespace MusicOrganizer.Core;

/// <summary>One planned file operation shown in the preview.</summary>
public sealed class PlanItem
{
    public string Source { get; init; } = "";
    public string Target { get; set; } = "";
    public string? Skip { get; set; }          // reason, or null if the file will be processed
    public string Display { get; set; } = "";   // target relative to destination
    public string From { get; set; } = "";      // source relative to source folder
    public bool IsSkipped => Skip != null;
}

public sealed record Progress(int Done, int Total, string Current);
public sealed record RunResult(int Processed, int Skipped, int Failed, List<string> Errors);
public sealed record UndoEntry(string Source, string Target, bool Moved, string Root);

public static class Organizer
{
    private static readonly string[] CompanionExt = { ".jpg", ".jpeg", ".png", ".cue", ".log", ".nfo" };
    private static readonly StringComparison Ci = StringComparison.OrdinalIgnoreCase;
    private static string UndoPath => Path.Combine(AppSettings.DataDir, "last-run.json");

    /// <summary>Scans the source folder, reads tags and works out where every file should go.</summary>
    public static Task<List<PlanItem>> PlanAsync(AppSettings s, IProgress<Progress>? progress, CancellationToken ct) =>
        Task.Run(() =>
        {
            var src = Path.GetFullPath(s.SourceFolder);
            var dest = Path.GetFullPath(s.EffectiveDestination);
            var exts = new HashSet<string>(s.Extensions.Select(e => "." + e.TrimStart('.')), StringComparer.OrdinalIgnoreCase);
            var opt = new EnumerationOptions { RecurseSubdirectories = s.IncludeSubfolders, IgnoreInaccessible = true };
            var files = Directory.EnumerateFiles(src, "*", opt).Where(f => exts.Contains(Path.GetExtension(f))).ToList();

            var tracks = new List<TrackInfo>();
            var items = new List<PlanItem>();
            for (int i = 0; i < files.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                progress?.Report(new Progress(i, files.Count, Path.GetFileName(files[i])));
                try { tracks.Add(TrackInfo.Read(files[i])); }
                catch (Exception ex) { items.Add(new PlanItem { Source = files[i], Skip = "Can't read tags: " + ex.Message }); }
            }

            if (s.GroupCompilations) MarkCompilations(tracks);

            foreach (var t in tracks)
                items.Add(new PlanItem { Source = t.Path, Target = Path.Combine(dest, PathBuilder.BuildRelative(t, s)) });

            if (s.IncludeCompanionFiles) items.AddRange(Companions(items, exts));

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var it in items)
            {
                it.From = Path.GetRelativePath(src, it.Source);
                if (it.Skip != null) { it.Display = it.From; continue; }
                it.Display = Path.GetRelativePath(dest, it.Target);
                if (string.Equals(it.Source, it.Target, StringComparison.Ordinal)) it.Skip = "Already in place";
                else if (it.Target.Length >= 260) it.Skip = "Destination path is too long";
                else if (!seen.Add(it.Target) && s.Conflict != 1) it.Skip = "Another file has the same destination";
            }
            progress?.Report(new Progress(files.Count, files.Count, ""));
            return items.OrderBy(i => i.IsSkipped).ThenBy(i => i.Display, StringComparer.OrdinalIgnoreCase).ToList();
        }, ct);

    /// <summary>Albums with several different artists and no album artist get "Various Artists".</summary>
    private static void MarkCompilations(List<TrackInfo> tracks)
    {
        var groups = tracks.Where(t => t.Album.Length > 0 && t.AlbumArtist.Length == 0)
            .GroupBy(t => (Path.GetDirectoryName(t.Path), t.Album.ToLowerInvariant()));
        foreach (var g in groups)
            if (g.Select(t => t.Artist.ToLowerInvariant()).Distinct().Count() > 2)
                foreach (var t in g) t.AlbumArtist = "Various Artists";
    }

    /// <summary>Lyrics with the same name follow their track; covers/cue files follow the folder's album.</summary>
    private static IEnumerable<PlanItem> Companions(List<PlanItem> items, HashSet<string> audioExts)
    {
        var result = new List<PlanItem>();
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var byDir = items.Where(i => i.Skip == null).GroupBy(i => Path.GetDirectoryName(i.Source)!);
        foreach (var g in byDir)
        {
            foreach (var it in g)
            {
                var lrc = Path.ChangeExtension(it.Source, ".lrc");
                if (File.Exists(lrc) && used.Add(lrc)) result.Add(new PlanItem { Source = lrc, Target = Path.ChangeExtension(it.Target, ".lrc") });
            }
            var targetDirs = g.Select(i => Path.GetDirectoryName(i.Target)!).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (targetDirs.Count != 1) continue; // folder is split across albums – leave extras where they are
            foreach (var f in Directory.EnumerateFiles(g.Key))
                if (CompanionExt.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase) && !audioExts.Contains(Path.GetExtension(f)))
                    result.Add(new PlanItem { Source = f, Target = Path.Combine(targetDirs[0], Path.GetFileName(f)) });
        }
        return result;
    }

    /// <summary>Copies or moves every non-skipped item. Writes an undo log.</summary>
    public static Task<RunResult> RunAsync(List<PlanItem> plan, AppSettings s, IProgress<Progress>? progress, CancellationToken ct) =>
        Task.Run(() =>
        {
            var todo = plan.Where(p => !p.IsSkipped).ToList();
            var dest = Path.GetFullPath(s.EffectiveDestination);
            var undo = new List<UndoEntry>();
            var errors = new List<string>();
            int done = 0, skipped = plan.Count - todo.Count, failed = 0;
            try
            {
                for (int i = 0; i < todo.Count; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    var it = todo[i];
                    progress?.Report(new Progress(i, todo.Count, it.Display));
                    try
                    {
                        if (!File.Exists(it.Source)) { skipped++; continue; }
                        var target = ResolveConflict(it.Source, it.Target, s.Conflict, out bool overwrite);
                        if (target == null) { skipped++; continue; }
                        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                        if (s.IsMove) File.Move(it.Source, target, overwrite);
                        else File.Copy(it.Source, target, overwrite);
                        undo.Add(new UndoEntry(it.Source, target, s.IsMove, dest));
                        done++;
                    }
                    catch (Exception ex)
                    {
                        failed++;
                        errors.Add($"{it.From}: {ex.Message}");
                    }
                }
            }
            finally
            {
                File.WriteAllText(UndoPath, JsonSerializer.Serialize(undo));
                if (s.IsMove && s.RemoveEmptyFolders) RemoveEmptyDirs(s.SourceFolder);
            }
            progress?.Report(new Progress(todo.Count, todo.Count, ""));
            return new RunResult(done, skipped, failed, errors);
        }, CancellationToken.None);

    /// <summary>Returns the path to write to, or null to skip this file.</summary>
    private static string? ResolveConflict(string source, string target, int mode, out bool overwrite)
    {
        overwrite = false;
        // A case-only rename on Windows reports the target as existing – it's the same file.
        if (string.Equals(source, target, Ci) || !File.Exists(target)) return target;
        switch (mode)
        {
            case 0: return null;
            case 2: overwrite = true; return target;
            case 3:
                if (new FileInfo(source).Length <= new FileInfo(target).Length) return null;
                overwrite = true; return target;
            default:
                var dir = Path.GetDirectoryName(target)!;
                var name = Path.GetFileNameWithoutExtension(target);
                var ext = Path.GetExtension(target);
                for (int n = 1; ; n++)
                {
                    var candidate = Path.Combine(dir, $"{name} ({n}){ext}");
                    if (!File.Exists(candidate)) return candidate;
                }
        }
    }

    public static bool CanUndo => File.Exists(UndoPath) && new FileInfo(UndoPath).Length > 2;

    /// <summary>Reverses the last run: moves files back, or deletes copies.</summary>
    public static Task<(int Restored, int Failed)> UndoAsync(IProgress<Progress>? progress) =>
        Task.Run(() =>
        {
            if (!File.Exists(UndoPath)) return (0, 0);
            var entries = JsonSerializer.Deserialize<List<UndoEntry>>(File.ReadAllText(UndoPath)) ?? new();
            int ok = 0, bad = 0;
            var touched = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                var e = entries[i];
                progress?.Report(new Progress(entries.Count - i, entries.Count, Path.GetFileName(e.Target)));
                try
                {
                    if (e.Moved)
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(e.Source)!);
                        File.Move(e.Target, e.Source, false);
                    }
                    else File.Delete(e.Target);
                    touched[Path.GetDirectoryName(e.Target)!] = e.Root;
                    ok++;
                }
                catch { bad++; }
            }
            foreach (var (d, root) in touched) DeleteUpwardsIfEmpty(d, root);
            File.Delete(UndoPath);
            return (ok, bad);
        });

    private static void RemoveEmptyDirs(string root)
    {
        foreach (var dir in Directory.EnumerateDirectories(root))
        {
            try
            {
                RemoveEmptyDirs(dir);
                if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
            }
            catch { /* in use or no access – leave it */ }
        }
    }

    private static void DeleteUpwardsIfEmpty(string? dir, string root)
    {
        try
        {
            while (dir != null && !string.Equals(dir.TrimEnd('\\', '/'), root.TrimEnd('\\', '/'), Ci) && dir.StartsWith(root, Ci)
                   && Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any())
            {
                Directory.Delete(dir);
                dir = Path.GetDirectoryName(dir);
            }
        }
        catch { /* ignore */ }
    }
}
