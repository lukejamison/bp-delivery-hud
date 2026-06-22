namespace BPDeliveryHUD;

public sealed class PioneerWatcher : IDisposable
{
    private readonly System.Windows.Forms.Timer _timer;
    private readonly AppSettings _settings;
    private IntPtr _pioneerHwnd;
    private bool _lastShouldShowHud;

    public PioneerWatcher(AppSettings settings)
    {
        _settings = settings;
        _timer = new System.Windows.Forms.Timer { Interval = settings.ForegroundPollMilliseconds };
        _timer.Tick += (_, _) => EvaluateForeground();
    }

    public IntPtr PioneerWindowHandle => _pioneerHwnd;

    public IntPtr DashboardWindowHandle { get; set; }

    public bool IsDashboardOpen { get; set; }

    public event EventHandler<PioneerVisibilityChangedEventArgs>? VisibilityChanged;

    public void Start()
    {
        _timer.Start();

        // Proactively find pioneer on a background thread so it doesn't slow app startup.
        if (_pioneerHwnd == IntPtr.Zero)
        {
            Task.Run(() =>
            {
                var hwnd = PioneerWindowHelper.FindPioneerWindowHandle(_settings.PioneerProcessNames);
                if (hwnd != IntPtr.Zero)
                {
                    _pioneerHwnd = hwnd;
                }
            });
        }
    }

    public void Stop() => _timer.Stop();

    private void EvaluateForeground()
    {
        var foreground = NativeMethods.GetForegroundWindow();

        var isPioneer = PioneerWindowHelper.IsPioneerForeground(
            foreground,
            _settings.PioneerProcessNames,
            _settings.PioneerTitleFragments);

        if (isPioneer)
        {
            _pioneerHwnd = foreground;
        }

        var isDashboardForeground = IsDashboardOpen &&
                                    DashboardWindowHandle != IntPtr.Zero &&
                                    foreground == DashboardWindowHandle;

        var shouldShowHud = isPioneer && !isDashboardForeground;

        if (shouldShowHud != _lastShouldShowHud)
        {
            _lastShouldShowHud = shouldShowHud;
            VisibilityChanged?.Invoke(this, new PioneerVisibilityChangedEventArgs(shouldShowHud, _pioneerHwnd));
        }
    }

    public void Dispose() => _timer.Dispose();
}

public sealed class PioneerVisibilityChangedEventArgs : EventArgs
{
    public PioneerVisibilityChangedEventArgs(bool shouldShowHud, IntPtr pioneerWindowHandle)
    {
        ShouldShowHud = shouldShowHud;
        PioneerWindowHandle = pioneerWindowHandle;
    }

    public bool ShouldShowHud { get; }
    public IntPtr PioneerWindowHandle { get; }
}
