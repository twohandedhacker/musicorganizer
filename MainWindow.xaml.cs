using System.Windows;
using MusicOrganizer.Views;
using Wpf.Ui.Controls;

namespace MusicOrganizer;

public partial class MainWindow : FluentWindow
{
    public MainWindow()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            App.ApplyTheme(this);
            Nav.Navigate(typeof(OrganizePage));
        };
        Closing += (_, _) => App.Settings.Save();
    }
}
