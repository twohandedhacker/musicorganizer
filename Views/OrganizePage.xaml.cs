using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using MusicOrganizer.Core;
using Wpf.Ui.Controls;

namespace MusicOrganizer.Views;

public partial class OrganizePage : Page
{
    private static List<PlanItem>? _plan;       // kept across navigation
    private static string _planKey = "";
    private CancellationTokenSource? _cts;
    private AppSettings S => App.Settings;

    internal static readonly TrackInfo Sample = new()
    {
        Path = @"C:\Music\track01.mp3", Artist = "The Beatles", AlbumArtist = "The Beatles", Album = "Abbey Road",
        Title = "Come Together", Genre = "Rock", Composer = "Lennon-McCartney", Track = 1, Disc = 1, DiscCount = 1, Year = 1969,
    };

    public OrganizePage()
    {
        InitializeComponent();
        Loaded += (_, _) => Refresh();
    }

    private void Refresh()
    {
        bool hasSource = Directory.Exists(S.SourceFolder);
        SourceText.Text = hasSource ? S.SourceFolder : "Choose the folder that contains your music";
        DestText.Text = string.IsNullOrWhiteSpace(S.DestinationFolder)
            ? "The same folder (organize in place)" : S.DestinationFolder;
        SameButton.Visibility = string.IsNullOrWhiteSpace(S.DestinationFolder) ? Visibility.Collapsed : Visibility.Visible;
        ExampleText.Text = $"{(S.IsMove ? "Moves" : "Copies")} files like this:  " + PathBuilder.BuildRelative(Sample, S);
        UndoButton.IsEnabled = Organizer.CanUndo;
        PreviewButton.IsEnabled = OrganizeButton.IsEnabled = hasSource;

        // Show an earlier preview only if nothing changed since.
        if (_plan != null && _planKey != CurrentKey()) _plan = null;
        ShowPlan(_plan);
    }

    private string CurrentKey() => System.Text.Json.JsonSerializer.Serialize(S);

    private void ShowPlan(List<PlanItem>? plan)
    {
        PreviewList.ItemsSource = plan;
        EmptyState.Visibility = plan == null || plan.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (plan == null) { StatusText.Text = ""; return; }
        int skipped = plan.Count(p => p.IsSkipped);
        StatusText.Text = plan.Count == 0
            ? "No music files found in this folder."
            : $"{plan.Count - skipped:N0} files will be {(S.IsMove ? "moved" : "copied")}" +
              (skipped > 0 ? $", {skipped:N0} skipped" : "") + ".";
    }

    private static string? PickFolder(string title, string start)
    {
        var dlg = new OpenFolderDialog { Title = title, InitialDirectory = Directory.Exists(start) ? start : "" };
        return dlg.ShowDialog() == true ? dlg.FolderName : null;
    }

    private void BrowseSource_Click(object sender, RoutedEventArgs e)
    {
        if (PickFolder("Choose your music folder", S.SourceFolder) is { } f) { S.SourceFolder = f; S.Save(); Refresh(); }
    }

    private void BrowseDest_Click(object sender, RoutedEventArgs e)
    {
        if (PickFolder("Where should organized music go?", S.EffectiveDestination) is { } f)
        {
            S.DestinationFolder = string.Equals(f, S.SourceFolder, StringComparison.OrdinalIgnoreCase) ? "" : f;
            S.Save(); Refresh();
        }
    }

    private void SameDest_Click(object sender, RoutedEventArgs e) { S.DestinationFolder = ""; S.Save(); Refresh(); }

    private void SetBusy(bool busy)
    {
        PreviewButton.IsEnabled = OrganizeButton.IsEnabled = UndoButton.IsEnabled = !busy;
        CancelButton.Visibility = Bar.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        if (busy) { ResultBar.IsOpen = false; Bar.IsIndeterminate = true; }
        else Refresh();
    }

    private IProgress<Core.Progress> Reporter(string verb) => new System.Progress<Core.Progress>(p =>
    {
        Bar.IsIndeterminate = p.Total == 0;
        Bar.Maximum = Math.Max(1, p.Total);
        Bar.Value = p.Done;
        StatusText.Text = p.Total == 0 ? $"{verb}…" : $"{verb} {p.Done:N0} of {p.Total:N0}  ·  {p.Current}";
    });

    private async Task<bool> BuildPlanAsync()
    {
        if (S.Extensions.Count == 0) { ShowResult("No file types selected", "Turn on at least one file type in Settings.", InfoBarSeverity.Warning); return false; }
        _cts = new CancellationTokenSource();
        SetBusy(true);
        try
        {
            _plan = await Organizer.PlanAsync(S, Reporter("Reading tags"), _cts.Token);
            _planKey = CurrentKey();
            return true;
        }
        catch (OperationCanceledException) { _plan = null; return false; }
        catch (Exception ex) { _plan = null; ShowResult("Couldn't read the folder", ex.Message, InfoBarSeverity.Error); return false; }
        finally { SetBusy(false); }
    }

    private async void Preview_Click(object sender, RoutedEventArgs e) => await BuildPlanAsync();

    private async void Organize_Click(object sender, RoutedEventArgs e)
    {
        if ((_plan == null || _planKey != CurrentKey()) && !await BuildPlanAsync()) return;
        var plan = _plan!;
        if (plan.All(p => p.IsSkipped)) { ShowResult("Nothing to do", "Every file is already organized.", InfoBarSeverity.Informational); return; }

        _cts = new CancellationTokenSource();
        SetBusy(true);
        RunResult? r = null;
        try { r = await Organizer.RunAsync(plan, S, Reporter(S.IsMove ? "Moving" : "Copying"), _cts.Token); }
        catch (Exception ex) { ShowResult("Something went wrong", ex.Message, InfoBarSeverity.Error); }
        _plan = null;
        SetBusy(false);
        if (r == null) return;

        var msg = $"{r.Processed:N0} files {(S.IsMove ? "moved" : "copied")}, {r.Skipped:N0} skipped" +
                  (r.Failed > 0 ? $", {r.Failed:N0} failed: {string.Join("; ", r.Errors.Take(3))}" : ".");
        ShowResult(_cts.IsCancellationRequested ? "Stopped" : "Done!", msg,
            r.Failed > 0 ? InfoBarSeverity.Warning : InfoBarSeverity.Success);
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => _cts?.Cancel();

    private async void Undo_Click(object sender, RoutedEventArgs e)
    {
        SetBusy(true);
        CancelButton.Visibility = Visibility.Collapsed;
        try
        {
            var (ok, bad) = await Organizer.UndoAsync(Reporter("Undoing"));
            _plan = null;
            ShowResult("Undo complete", $"{ok:N0} files restored" + (bad > 0 ? $", {bad:N0} couldn't be restored." : "."),
                bad > 0 ? InfoBarSeverity.Warning : InfoBarSeverity.Success);
        }
        catch (Exception ex) { ShowResult("Undo failed", ex.Message, InfoBarSeverity.Error); }
        finally { SetBusy(false); }
    }

    private void ShowResult(string title, string message, InfoBarSeverity severity)
    {
        ResultBar.Title = title;
        ResultBar.Message = message;
        ResultBar.Severity = severity;
        ResultBar.IsOpen = true;
    }
}
