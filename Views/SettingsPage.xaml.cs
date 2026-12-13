using System.Windows;
using System.Windows.Controls;
using MusicOrganizer.Core;

namespace MusicOrganizer.Views;

public partial class SettingsPage : Page
{
    private bool _ready;
    private AppSettings S => App.Settings;

    public SettingsPage()
    {
        InitializeComponent();
        FolderCombo.ItemsSource = AppSettings.FolderPresets.Select(p => p.Name).ToList();
        FileCombo.ItemsSource = AppSettings.FilePresets.Select(p => p.Name).ToList();

        foreach (var token in AppSettings.Tokens)
        {
            var chip = new Wpf.Ui.Controls.Button { Content = token, Margin = new Thickness(0, 0, 6, 6), Padding = new Thickness(8, 3, 8, 4), FontSize = 12 };
            chip.Click += (_, _) => InsertToken(token);
            TokenPanel.Children.Add(chip);
        }
        Bind();
    }

    private void Bind()
    {
        _ready = false;
        DataContext = null;
        DataContext = S;
        ExtPanel.Children.Clear();
        foreach (var ext in AppSettings.AllExtensions)
        {
            var box = new CheckBox
            {
                Content = "." + ext, MinWidth = 90, Margin = new Thickness(0, 0, 8, 0),
                IsChecked = S.Extensions.Contains(ext, StringComparer.OrdinalIgnoreCase),
            };
            box.Checked += (_, _) => { if (!S.Extensions.Contains(ext)) S.Extensions.Add(ext); };
            box.Unchecked += (_, _) => S.Extensions.RemoveAll(x => x.Equals(ext, StringComparison.OrdinalIgnoreCase));
            ExtPanel.Children.Add(box);
        }
        _ready = true;
        Update();
    }

    private void InsertToken(string token)
    {
        int at = CustomFolderBox.CaretIndex;
        CustomFolderBox.Text = CustomFolderBox.Text.Insert(at, token);
        CustomFolderBox.CaretIndex = at + token.Length;
        CustomFolderBox.Focus();
    }

    private void AnyChanged(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;
        // Let bindings push their values into the settings object first.
        Dispatcher.BeginInvoke(() =>
        {
            Update();
            S.Save();
            if (e.OriginalSource == ThemeCombo) App.ApplyTheme(Window.GetWindow(this));
        });
    }

    private void Update()
    {
        bool customFolder = AppSettings.FolderPresets[S.FolderPreset].Template == null;
        bool customFile = AppSettings.FilePresets[S.FilePreset].Template == null;
        CustomFolderPanel.Visibility = customFolder ? Visibility.Visible : Visibility.Collapsed;
        CustomFilePanel.Visibility = customFile ? Visibility.Visible : Visibility.Collapsed;
        ExampleText.Text = PathBuilder.BuildRelative(OrganizePage.Sample, S);
    }

    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        var defaults = new AppSettings();
        foreach (var p in typeof(AppSettings).GetProperties().Where(p => p.CanWrite))
            if (p.Name is not (nameof(AppSettings.SourceFolder) or nameof(AppSettings.DestinationFolder)))
                p.SetValue(S, p.GetValue(defaults));
        S.Save();
        Bind();
        App.ApplyTheme(Window.GetWindow(this));
    }
}
