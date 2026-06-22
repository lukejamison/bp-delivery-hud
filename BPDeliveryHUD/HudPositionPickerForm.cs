namespace BPDeliveryHUD;

/// <summary>
/// Small floating bar at the top of the screen. Pioneer (and everything else)
/// is fully visible beneath it. A timer polls Cursor.Position every 30ms and
/// watches for a left-click outside this form to capture the coordinate.
/// </summary>
public sealed class HudPositionPickerForm : Form
{
    private readonly Label _coordLabel;
    private readonly System.Windows.Forms.Timer _pollTimer;
    private bool _mouseWasDown;

    public HudPositionPickerForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        TopMost = true;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        BackColor = Color.FromArgb(224, 106, 12);   // orange — matches HUD accent
        ForeColor = Color.White;
        Size = new Size(480, 36);
        KeyPreview = true;

        // Center horizontally at the top of the primary screen
        var screen = Screen.PrimaryScreen?.WorkingArea ?? Screen.FromPoint(default).WorkingArea;
        Location = new Point(screen.Left + (screen.Width - Width) / 2, screen.Top + 6);

        _coordLabel = new Label
        {
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = Color.White,
            BackColor = Color.Transparent,
            Font = new Font("Segoe UI", 9.25F, FontStyle.Regular),
            Text = "Move cursor to HUD corner · X: —  Y: — · Esc to cancel"
        };

        Controls.Add(_coordLabel);

        _pollTimer = new System.Windows.Forms.Timer { Interval = 30 };
        _pollTimer.Tick += OnPollTick;

        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape)
            {
                Close();
            }
        };

        Shown += (_, _) => _pollTimer.Start();
        FormClosed += (_, _) => _pollTimer.Stop();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _pollTimer.Dispose();
        }

        base.Dispose(disposing);
    }

    private void OnPollTick(object? sender, EventArgs e)
    {
        var pos = Cursor.Position;
        _coordLabel.Text = $"Click HUD top-left corner · X: {pos.X}   Y: {pos.Y} · Esc cancel";

        var isDown = (Control.MouseButtons & MouseButtons.Left) != 0;

        // Register click only on the down-edge, and only when cursor is outside this form
        if (isDown && !_mouseWasDown && !Bounds.Contains(pos))
        {
            _pollTimer.Stop();
            AppSettings.SaveHudPosition(pos.X, pos.Y);
            _coordLabel.Text = $"Saved!  HudX: {pos.X}   HudY: {pos.Y}";
            // Brief flash so user sees confirmation, then close
            var closeTimer = new System.Windows.Forms.Timer { Interval = 900 };
            closeTimer.Tick += (_, _) => { closeTimer.Stop(); closeTimer.Dispose(); Close(); };
            closeTimer.Start();
        }

        _mouseWasDown = isDown;
    }
}
