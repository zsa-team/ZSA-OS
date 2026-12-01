using System.IO;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using ZsaOs.Indeks;

namespace ZsaOs.Ztv;

public partial class MainWindow : Window
{
    private const string PlayerUrl = "https://ztv.local/tv/index.html?player=1";
    private bool _closed;

    public MainWindow()
    {
        InitializeComponent();
        WindowMotion.Attach(this);
        Loaded += StartPlayer;
        Closed += (_, _) => { _closed = true; Player.Dispose(); };
    }

    private async void StartPlayer(object sender, RoutedEventArgs args)
    {
        Loaded -= StartPlayer;
        try
        {
            var profile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ZTV", "WebView2");
            var environment = await CoreWebView2Environment.CreateAsync(null, profile);
            if (_closed) return;
            await Player.EnsureCoreWebView2Async(environment);
            if (_closed) return;
            var browser = Player.CoreWebView2;
            browser.SetVirtualHostNameToFolderMapping("ztv.local", Path.Combine(AppContext.BaseDirectory, "wwwroot"), CoreWebView2HostResourceAccessKind.Deny);
            browser.Settings.IsStatusBarEnabled = false;
            browser.Settings.AreDefaultContextMenusEnabled = false;
            browser.Settings.IsWebMessageEnabled = false;
            browser.NavigationStarting += (_, navigation) => navigation.Cancel = navigation.Uri != PlayerUrl;
            browser.NewWindowRequested += (_, window) => window.Handled = true;
            browser.NavigationCompleted += (_, result) =>
            {
                if (result.IsSuccess) Status.Visibility = Visibility.Collapsed;
                else Message.Text = $"Nie udało się wczytać studia ({result.WebErrorStatus}).";
            };
            browser.Navigate(PlayerUrl);
        }
        catch (Exception ex) when (!_closed)
        {
            Message.Text = $"Nie można otworzyć studia. Sprawdź instalację Microsoft Edge WebView2 Runtime.\n{ex.Message}";
        }
        catch (Exception) when (_closed) { }
    }

    private void Minimize_Click(object sender, RoutedEventArgs args) => WindowState = WindowState.Minimized;
    private void Maximize_Click(object sender, RoutedEventArgs args) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void Close_Click(object sender, RoutedEventArgs args) => Close();
}
