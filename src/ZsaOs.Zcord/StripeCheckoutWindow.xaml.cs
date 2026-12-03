using System.IO;
using System.Windows;
using Microsoft.Web.WebView2.Core;

namespace ZsaOs.Zcord;

public partial class StripeCheckoutWindow : Window
{
    private readonly string _checkoutUrl;
    private bool _closed;

    public StripeCheckoutWindow(string checkoutUrl)
    {
        _checkoutUrl = checkoutUrl;
        InitializeComponent();
        ZsaOs.Indeks.WindowMotion.Attach(this);
        Loaded += async (_, _) => await InitCheckoutWebViewAsync();
        Closed += (_, _) =>
        {
            _closed = true;
            CheckoutWebView.Dispose();
        };
    }

    private async Task InitCheckoutWebViewAsync()
    {
        try
        {
            var userDataDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ZCORD",
                "WebView2-Checkout");
            Directory.CreateDirectory(userDataDir);

            var env = await CoreWebView2Environment.CreateAsync(null, userDataDir);
            if (_closed) return;

            await CheckoutWebView.EnsureCoreWebView2Async(env);
            if (_closed) return;

            var core = CheckoutWebView.CoreWebView2;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.IsZoomControlEnabled = false;

            core.NavigationStarting += (_, args) =>
            {
                if (!IsAllowedCheckoutUri(args.Uri))
                {
                    args.Cancel = true;
                    return;
                }

                UpdateHostBadge(args.Uri);
            };

            core.NewWindowRequested += (_, args) =>
            {
                args.Handled = true;
                if (IsAllowedCheckoutUri(args.Uri))
                {
                    core.Navigate(args.Uri);
                }
            };

            core.NavigationCompleted += (_, args) =>
            {
                if (_closed) return;

                if (args.IsSuccess)
                {
                    LoadingOverlay.Visibility = Visibility.Collapsed;
                    ErrorOverlay.Visibility = Visibility.Collapsed;
                    UpdateHostBadge(core.Source);
                }
                else if (args.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled)
                {
                    LoadingOverlay.Visibility = Visibility.Collapsed;
                    ErrorOverlay.Visibility = Visibility.Visible;
                    TxtErrorDetails.Text = $"Nie udało się wczytać bramki płatności ({args.WebErrorStatus}). Sprawdź połączenie z internetem.";
                }
            };

            UpdateHostBadge(_checkoutUrl);
            core.Navigate(_checkoutUrl);
        }
        catch (Exception ex) when (!_closed)
        {
            LoadingOverlay.Visibility = Visibility.Collapsed;
            ErrorOverlay.Visibility = Visibility.Visible;
            TxtErrorDetails.Text = $"Zainstaluj Microsoft Edge WebView2 Runtime.\nSzczegóły: {ex.Message}";
        }
        catch (Exception) when (_closed)
        {
        }
    }

    private static bool IsAllowedCheckoutUri(string? address) =>
        Uri.TryCreate(address, UriKind.Absolute, out var uri) &&
        uri.Scheme == Uri.UriSchemeHttps &&
        !string.IsNullOrWhiteSpace(uri.Host);

    private void UpdateHostBadge(string? address)
    {
        if (Uri.TryCreate(address, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps)
        {
            TxtSecureHost.Text = $"https://{uri.Host}";
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
}
