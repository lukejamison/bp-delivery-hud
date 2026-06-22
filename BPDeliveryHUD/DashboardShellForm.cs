using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace BPDeliveryHUD;

public sealed class DashboardShellForm : Form
{
    private readonly AppSettings _settings;
    private readonly PioneerWatcher _watcher;
    private readonly WebView2 _webView;
    private BridgeObject? _bridgeObject;

    // Matches HUD cement palette
    private static readonly Color ToolbarBg     = Color.FromArgb(236, 232, 227);
    private static readonly Color ToolbarBorder  = Color.FromArgb(200, 196, 191);
    private static readonly Color AccentOrange   = Color.FromArgb(224, 106, 12);
    private static readonly Color TextDark       = Color.FromArgb(30, 28, 24);

    public DashboardShellForm(AppSettings settings, PioneerWatcher watcher)
    {
        _settings = settings;
        _watcher = watcher;

        Text = "BP Delivery Dashboard";
        StartPosition = FormStartPosition.CenterScreen;
        Width = 1280;
        Height = 860;
        MinimumSize = new Size(960, 640);
        BackColor = Color.White;

        // ── Toolbar ──────────────────────────────────────────────────────────
        var toolbar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 50,
            BackColor = ToolbarBg,
            Padding = new Padding(10, 0, 10, 0)
        };

        // Thin orange accent line along the bottom of the toolbar
        var accent = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 3,
            BackColor = AccentOrange
        };
        toolbar.Controls.Add(accent);

        // Back button (left)
        var backButton = new Button
        {
            Text = "← Back to PioneerRx",
            FlatStyle = FlatStyle.Flat,
            BackColor = AccentOrange,
            ForeColor = Color.White,
            Font = new Font("Segoe UI Semibold", 9F, FontStyle.Bold),
            Cursor = Cursors.Hand,
            Height = 32,
            Width = 160,
            Location = new Point(10, 9)
        };
        backButton.FlatAppearance.BorderSize = 0;
        backButton.Click += (_, _) => FocusPioneerRx();
        toolbar.Controls.Add(backButton);

        // Title (center-ish)
        var title = new Label
        {
            Text = "BP Delivery Dashboard",
            AutoSize = true,
            ForeColor = TextDark,
            Font = new Font("Segoe UI Semibold", 11F, FontStyle.Bold),
            Location = new Point(180, 14)
        };
        toolbar.Controls.Add(title);

        // Refresh button (right)
        var refreshButton = new Button
        {
            Text = "↻  Refresh",
            FlatStyle = FlatStyle.Flat,
            BackColor = ToolbarBg,
            ForeColor = TextDark,
            Font = new Font("Segoe UI", 9F, FontStyle.Regular),
            Cursor = Cursors.Hand,
            Height = 32,
            Width = 90,
            Anchor = AnchorStyles.Top | AnchorStyles.Right
        };
        refreshButton.FlatAppearance.BorderColor = ToolbarBorder;
        refreshButton.FlatAppearance.BorderSize = 1;
        refreshButton.Click += (_, _) => _webView.Reload();
        toolbar.Controls.Add(refreshButton);

        // Anchor refresh to right edge
        toolbar.Resize += (_, _) =>
        {
            refreshButton.Location = new Point(toolbar.ClientSize.Width - refreshButton.Width - 10, 9);
        };

        // ── WebView ───────────────────────────────────────────────────────────
        _webView = new WebView2 { Dock = DockStyle.Fill };

        Controls.Add(_webView);
        Controls.Add(toolbar);

        Load += async (_, _) => await InitializeWebViewAsync();
        FormClosed += (_, _) =>
        {
            _watcher.IsDashboardOpen = false;
            _watcher.DashboardWindowHandle = IntPtr.Zero;
        };
        Shown += (_, _) =>
        {
            _watcher.IsDashboardOpen = true;
            _watcher.DashboardWindowHandle = Handle;
        };
    }

    private async Task InitializeWebViewAsync()
    {
        // Persistent user data folder — saves cookies/sessions so login persists across restarts.
        var userDataFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "BPDeliveryHUD", "WebView2");

        var env = await CoreWebView2Environment.CreateAsync(
            browserExecutableFolder: null,
            userDataFolder: userDataFolder);

        await _webView.EnsureCoreWebView2Async(env);

        _bridgeObject = new BridgeObject(() => _watcher.PioneerWindowHandle);
        _webView.CoreWebView2.AddHostObjectToScript("bridge", _bridgeObject);

        _webView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = true;
        _webView.CoreWebView2.Settings.AreDevToolsEnabled = false;
        _webView.CoreWebView2.Settings.IsStatusBarEnabled = false;

        // Auto-fill login form if credentials are configured and we land on a login page.
        if (!string.IsNullOrWhiteSpace(_settings.DashboardUsername) &&
            !string.IsNullOrWhiteSpace(_settings.DashboardPassword))
        {
            _webView.CoreWebView2.NavigationCompleted += OnNavigationCompletedAutoLogin;
        }

        _webView.Source = new Uri(_settings.DashboardUrl);
    }

    private async void OnNavigationCompletedAutoLogin(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        if (!e.IsSuccess)
        {
            return;
        }

        // Only attempt auto-fill when a password field is present on the page.
        var hasPassword = await _webView.CoreWebView2.ExecuteScriptAsync(
            "document.querySelector('input[type=\"password\"]') !== null ? 'yes' : 'no'");

        if (hasPassword != "\"yes\"")
        {
            return;
        }

        var user = _settings.DashboardUsername.Replace("'", "\\'");
        var pass = _settings.DashboardPassword.Replace("'", "\\'");

        await _webView.CoreWebView2.ExecuteScriptAsync($@"
            (function() {{
                var u = document.querySelector(
                    'input[type=""email""], input[type=""text""][name*=""user""], ' +
                    'input[type=""text""][id*=""user""], input[type=""text""][id*=""email""], ' +
                    'input[type=""email""][id*=""email""]');
                var p = document.querySelector('input[type=""password""]');
                if (u) {{ u.value = '{user}'; u.dispatchEvent(new Event('input', {{bubbles:true}})); }}
                if (p) {{ p.value = '{pass}'; p.dispatchEvent(new Event('input', {{bubbles:true}})); }}
                var btn = document.querySelector(
                    'button[type=""submit""], input[type=""submit""], button:not([type])');
                if (u && p && btn) {{ btn.click(); }}
            }})();
        ");
    }

    private void FocusPioneerRx()
    {
        var hwnd = _watcher.PioneerWindowHandle;
        if (hwnd == IntPtr.Zero)
        {
            hwnd = PioneerWindowHelper.FindPioneerWindowHandle(_settings.PioneerProcessNames);
        }

        if (hwnd != IntPtr.Zero)
        {
            NativeMethods.SetForegroundWindow(hwnd);
        }
    }
}
