using System.Windows;
using System.Windows.Input;

namespace ZsaOs.Shell.Windows;

public partial class EmergencyMenuWindow : Window
{
    private readonly Action _onExitZsa;
    private readonly Action _onLaunchUninstaller;

    public EmergencyMenuWindow(Action onExitZsa, Action onLaunchUninstaller)
    {
        InitializeComponent();
        _onExitZsa = onExitZsa;
        _onLaunchUninstaller = onLaunchUninstaller;

        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                Close();
            }
        };
    }

    private void OnExitZsaClick(object sender, RoutedEventArgs e)
    {
        Close();
        _onExitZsa();
    }

    private void OnLaunchUninstallerClick(object sender, RoutedEventArgs e)
    {
        Close();
        _onLaunchUninstaller();
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
