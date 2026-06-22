using BPDeliveryHUD.Models;
using BPDeliveryHUD.Services;

namespace BPDeliveryHUD;

// Cement / light-gray palette with PioneerRx orange accent
// Compact bg:  #D2CEC9  warm light gray
// Expanded bg: #C4C0BB  slightly darker cement
// Text:        #1E1C18  near black
// Muted:       #5E5A55  medium gray
// Orange:      #E06A0C  PioneerRx orange

public sealed class HudOverlayForm : Form
{
    private static readonly Color BgCompact   = Color.FromArgb(210, 206, 201);
    private static readonly Color BgExpanded  = Color.FromArgb(196, 192, 187);
    private static readonly Color TextMain    = Color.FromArgb(30, 28, 24);
    private static readonly Color TextMuted   = Color.FromArgb(94, 90, 85);
    private static readonly Color AccentOrange = Color.FromArgb(224, 106, 12);

    private AppSettings _settings;
    private readonly Label _compactLabel;
    private readonly Panel _expandedPanel;
    private readonly ListBox _deliveryList;
    private readonly Button _openDashboardButton;
    private readonly Label _statusLabel;
    private readonly System.Windows.Forms.Timer _refreshTimer;
    private readonly System.Windows.Forms.Timer _collapseTimer;
    private readonly DeliveryApiService _deliveryApiService;

    private Rectangle _lockedBounds;
    private bool _expanded;
    private DeliverySummary _summary = new();

    public event EventHandler? OpenDashboardRequested;

    public HudOverlayForm(AppSettings settings, DeliveryApiService deliveryApiService)
    {
        _settings = settings;
        _deliveryApiService = deliveryApiService;

        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        BackColor = BgCompact;
        ForeColor = TextMain;
        Font = new Font("Segoe UI", 9.25F, FontStyle.Regular, GraphicsUnit.Point);
        Padding = new Padding(7, 0, 7, 0);
        DoubleBuffered = true;

        // --- Compact label: fills the entire form in compact mode ---
        _compactLabel = new Label
        {
            AutoSize = false,
            Dock = DockStyle.Fill,
            ForeColor = TextMain,
            TextAlign = ContentAlignment.MiddleLeft,
            Text = "Loading...",
            Font = new Font("Segoe UI", 9.25F, FontStyle.Regular, GraphicsUnit.Point),
            BackColor = BgCompact
        };

        // --- Expanded panel: fills the entire form in expanded mode ---
        _expandedPanel = new Panel
        {
            Dock = DockStyle.Fill,
            Visible = false,
            BackColor = BgExpanded,
            Padding = Padding.Empty
        };

        _openDashboardButton = new Button
        {
            Dock = DockStyle.Bottom,
            Height = 26,
            Text = "Open Dashboard →",
            FlatStyle = FlatStyle.Flat,
            BackColor = AccentOrange,
            ForeColor = Color.White,
            Cursor = Cursors.Hand,
            Font = new Font("Segoe UI", 8.5F, FontStyle.Regular)
        };
        _openDashboardButton.FlatAppearance.BorderSize = 0;
        _openDashboardButton.Click += (_, _) => OpenDashboardRequested?.Invoke(this, EventArgs.Empty);

        _statusLabel = new Label
        {
            Dock = DockStyle.Top,
            Height = 16,
            BackColor = BgExpanded,
            ForeColor = TextMuted,
            TextAlign = ContentAlignment.MiddleLeft,
            Text = string.Empty,
            Font = new Font("Segoe UI", 7.75F, FontStyle.Regular, GraphicsUnit.Point),
            Padding = new Padding(4, 0, 0, 0)
        };

        _deliveryList = new ListBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            BackColor = BgExpanded,
            ForeColor = TextMain,
            Font = new Font("Segoe UI", 9.25F, FontStyle.Regular, GraphicsUnit.Point),
            IntegralHeight = false,
            ItemHeight = 19
        };

        // Expanded panel stacking order: button bottom, status top, list fills middle
        _expandedPanel.Controls.Add(_deliveryList);
        _expandedPanel.Controls.Add(_statusLabel);
        _expandedPanel.Controls.Add(_openDashboardButton);

        // Root: compact label and expanded panel overlap — only one visible at a time
        var root = new Panel { Dock = DockStyle.Fill };
        root.Controls.Add(_compactLabel);
        root.Controls.Add(_expandedPanel);
        Controls.Add(root);
        WireHover(root);

        _collapseTimer = new System.Windows.Forms.Timer { Interval = 100 };
        _collapseTimer.Tick += (_, _) =>
        {
            _collapseTimer.Stop();
            if (!Bounds.Contains(Cursor.Position))
            {
                SetExpanded(false);
            }
        };

        _refreshTimer = new System.Windows.Forms.Timer
        {
            Interval = Math.Max(5, settings.DataRefreshSeconds) * 1000
        };
        _refreshTimer.Tick += async (_, _) => await RefreshDataAsync();
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_TOPMOST;
            return cp;
        }
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        ApplyLockedBounds(expanded: false);
        Visible = false;
        _refreshTimer.Start();
        _ = RefreshDataAsync();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        NativeMethods.SetWindowPos(
            Handle,
            NativeMethods.HWND_TOPMOST,
            0, 0, 0, 0,
            NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == NativeMethods.WM_MOVING)
        {
            ApplyLockedBounds(_expanded);
            return;
        }

        base.WndProc(ref m);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _collapseTimer.Dispose();
            _refreshTimer.Dispose();
        }

        base.Dispose(disposing);
    }

    public void ApplyVisibilityPolicy(bool shouldShow)
    {
        Visible = shouldShow;
        if (shouldShow)
        {
            ApplyLockedBounds(_expanded);
        }
        else
        {
            SetExpanded(false);
        }
    }

    public void UpdateSettings(AppSettings settings)
    {
        _settings = settings;
        ApplyLockedBounds(_expanded);
    }

    public async Task RefreshDataAsync()
    {
        _summary = await _deliveryApiService.FetchTodaySummaryAsync();
        UpdateDisplay();
    }

    private void BeginExpanded()
    {
        _collapseTimer.Stop();
        SetExpanded(true);
    }

    private void ScheduleCollapse()
    {
        _collapseTimer.Stop();
        _collapseTimer.Start();
    }

    private void WireHover(Control control)
    {
        control.MouseEnter += (_, _) => BeginExpanded();
        control.MouseLeave += (_, _) => ScheduleCollapse();
        foreach (Control child in control.Controls)
        {
            WireHover(child);
        }
    }

    private void SetExpanded(bool expanded)
    {
        if (_expanded == expanded)
        {
            return;
        }

        _expanded = expanded;
        ApplyLockedBounds(expanded);
    }

    private void ApplyLockedBounds(bool expanded)
    {
        var width = _settings.CompactWidth;
        var height = expanded ? _settings.ExpandedHeight : _settings.CompactHeight;

        int x, y;
        if (_settings.HasFixedPosition)
        {
            x = _settings.HudX!.Value;
            y = _settings.HudY!.Value;
        }
        else
        {
            var screen = Screen.PrimaryScreen?.WorkingArea ?? Screen.FromControl(this).WorkingArea;
            x = screen.Right - width - _settings.HudMarginRight;
            y = screen.Bottom - height - _settings.HudMarginBottom;
        }

        _lockedBounds = new Rectangle(x, y, width, height);
        Bounds = _lockedBounds;
        _expandedPanel.Visible = expanded;
        _compactLabel.Visible = !expanded;

        ApplyRoundedCorners(width, height);
    }

    private void ApplyRoundedCorners(int width, int height)
    {
        var hrgn = NativeMethods.CreateRoundRectRgn(0, 0, width + 1, height + 1, 8, 8);
        var old = Region;
        Region = Region.FromHrgn(hrgn);
        NativeMethods.DeleteObject(hrgn);
        old?.Dispose();
    }

    private void UpdateDisplay()
    {
        _compactLabel.Text = _summary.CompactLine;
        _statusLabel.Text = _summary.IsOffline
            ? _summary.ErrorMessage ?? "Offline"
            : $"Updated {_summary.FetchedAt.ToLocalTime():h:mm tt}";

        _deliveryList.Items.Clear();
        if (_summary.Items.Count == 0)
        {
            _deliveryList.Items.Add(_summary.IsOffline
                ? "Unable to load delivery details"
                : "No deliveries to show");
        }
        else
        {
            foreach (var item in _summary.Items)
            {
                _deliveryList.Items.Add($"{item.DisplayName}  ·  {item.StatusLabel}");
            }
        }
    }
}
