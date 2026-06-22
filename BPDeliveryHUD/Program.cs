using BPDeliveryHUD.Services;

namespace BPDeliveryHUD;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        using var mutex = new Mutex(true, "BPDeliveryHUD-SingleInstance", out var createdNew);
        if (!createdNew)
        {
            return;
        }

        ApplicationConfiguration.Initialize();

        if (args.Contains("--pick-position", StringComparer.OrdinalIgnoreCase))
        {
            Application.Run(new HudPositionPickerForm());
            return;
        }

        var settings = AppSettings.Load();
        Application.Run(new HudApplicationContext(settings));
    }
}

internal sealed class HudApplicationContext : ApplicationContext
{
    private readonly PioneerWatcher _watcher;
    private readonly DeliveryApiService _deliveryApiService;
    private readonly HudOverlayForm _hudForm;
    private readonly NotifyIcon _trayIcon;
    private AppSettings _settings;
    private DashboardShellForm? _dashboardForm;

    public HudApplicationContext(AppSettings settings)
    {
        _settings = settings;
        _deliveryApiService = new DeliveryApiService(settings);
        _watcher = new PioneerWatcher(settings);
        _hudForm = new HudOverlayForm(settings, _deliveryApiService);

        _hudForm.OpenDashboardRequested += (_, _) => OpenDashboard();
        _watcher.VisibilityChanged += (_, args) =>
        {
            _hudForm.ApplyVisibilityPolicy(args.ShouldShowHud);
        };

        _trayIcon = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Visible = true,
            Text = "BP Delivery HUD"
        };

        var menu = new ContextMenuStrip();
        menu.Items.Add("Open Dashboard", null, (_, _) => OpenDashboard());
        menu.Items.Add("Pick HUD Position...", null, (_, _) => PickHudPosition());
        menu.Items.Add("Refresh Deliveries", null, async (_, _) => await _hudForm.RefreshDataAsync());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => ExitApplication());
        _trayIcon.ContextMenuStrip = menu;
        _trayIcon.DoubleClick += (_, _) => OpenDashboard();

        _watcher.Start();
    }

    private void PickHudPosition()
    {
        using var picker = new HudPositionPickerForm();
        picker.ShowDialog();
        _settings = AppSettings.Load();
        _hudForm.UpdateSettings(_settings);
    }

    private void OpenDashboard()
    {
        if (_dashboardForm == null || _dashboardForm.IsDisposed)
        {
            _dashboardForm = new DashboardShellForm(_settings, _watcher);
            _dashboardForm.FormClosed += (_, _) =>
            {
                _dashboardForm = null;
                _hudForm.ApplyVisibilityPolicy(false);
            };
        }

        _hudForm.ApplyVisibilityPolicy(false);
        _watcher.IsDashboardOpen = true;
        _watcher.DashboardWindowHandle = _dashboardForm.Handle;
        _dashboardForm.Show();
        _dashboardForm.Activate();
    }

    private void ExitApplication()
    {
        _trayIcon.Visible = false;
        _watcher.Dispose();
        _deliveryApiService.Dispose();
        _hudForm.Close();
        _dashboardForm?.Close();
        ExitThread();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _trayIcon.Dispose();
            _watcher.Dispose();
            _deliveryApiService.Dispose();
            _hudForm.Dispose();
            _dashboardForm?.Dispose();
        }

        base.Dispose(disposing);
    }
}
