using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Timer = System.Windows.Forms.Timer;

namespace SignalWatch;

internal sealed partial class Dashboard : Form
{
    private const string Origin = "https://dashboard.signalwatch.local/";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly WebView2 _view;
    private readonly NotifyIcon _tray;
    private readonly Timer _clock = new() { Interval = 1000 };
    private readonly string _folder;
    private readonly EventWaitHandle _activate;
    private readonly bool _verify;
    private readonly ToolStripMenuItem _pause;
    private bool _ready, _quitting, _sharing;
    private void SetSharing(bool value)
    {
        _sharing=value;
        Send(new {type="sharing",value});
    }
    private int _mode = 1;
    private bool _refitPending;
    private Rectangle _normal;
    private int _beforeFullscreen = 1;

    internal Dashboard(string folder, bool verify, bool tray, EventWaitHandle activate)
    {
        _activate = activate;
        _verify = verify;
        _folder = folder;
        LoadRegistration();
        _database = Path.Combine(folder, "signals.sqlite");
        _store = new Store(_database, Feeds.Defaults, encryptNew:!verify);
        _config = _store.Settings();
        // 1.0 and 1.1 always saved FullScreen=false for the old default.
        // Apply the new launch default once and preserve subsequent user choices.
        if (!_config.HasDisplayPreference)
        {
            _config = _config with { FullScreen = true, HasDisplayPreference = true };
            _store.SaveSettings(_config);
        }
        Text = "SignalWatch";
        Icon = new Icon(typeof(Dashboard).Assembly.GetManifestResourceStream("SignalWatch.ico")!);
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = Color.FromArgb(2, 9, 13);
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        var area = Screen.FromPoint(Cursor.Position).WorkingArea;
        MinimumSize = new Size(Math.Min(area.Width, 960), Math.Min(area.Height, 580));
        var width = Math.Min(1440, area.Width * 9 / 10);
        var height = Math.Min(920, area.Height * 9 / 10);
        _normal = new Rectangle(area.X + (area.Width - width) / 2, area.Y + (area.Height - height) / 2, width, height);
        Bounds = _normal;
        if (verify)
        {
            Bounds = new Rectangle(-8000, 0, 1600, 960);
            ShowInTaskbar = false;
        }
        else if (tray || _config.StartMinimized)
        {
            ShowInTaskbar = false;
            Opacity = 0;
        }
        TopMost = !verify && _config.Topmost;
        _view = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = BackColor, AllowExternalDrop = false };
        Controls.Add(_view);
        BuildMenu();
        SetMode(verify || _config.FullScreen ? 2 : 1);
        var menu = new ContextMenuStrip();
        menu.Items.Add("Open SignalWatch", null, (_, _) => RestoreWindow());
        menu.Items.Add("Scan now", null, async (_, _) => { if (_ready) await ScanAsync(); });
        _pause = new ToolStripMenuItem("Pause automatic scans") { Checked = !_config.Automatic };
        _pause.Click += (_, _) =>
        {
            try { Persist(_config with { Automatic = !_config.Automatic }); }
            catch (Exception e) { Toast(e.Message); }
        };
        menu.Items.Add(_pause);
        menu.Items.Add("Toggle screen-sharing privacy",null,(_,_)=>{if(_ready)SetSharing(!_sharing);});
        var snooze = new ToolStripMenuItem();
        menu.Items.Add(snooze);
        menu.Opening += (_, e) =>
        {
            e.Cancel = _restoring;
            snooze.Enabled = _config.Notifications;
            snooze.Text = Snoozed ? "Resume notifications" : "Snooze notifications for 1 hour";
        };
        snooze.Click += (_, _) =>
        {
            try { Snooze(Snoozed ? 0 : 1); }
            catch (Exception e) { Toast(e.Message); }
        };
        menu.Items.Add("Alert history and mutes", null, (_, _) =>
        {
            RestoreWindow();
            if (_ready) Send(new { type = "route", page = "alerts" });
        });
        menu.Items.Add("Check for updates…", null, async (_, _) =>
        {
            RestoreWindow();
            if (_ready) await CheckUpdatesAsync(manual: true);
        });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => Quit());
        _tray = new NotifyIcon { Icon = Icon, Visible = !verify, Text = "SignalWatch", ContextMenuStrip = menu };
        _tray.DoubleClick += (_, _) => RestoreWindow();
        _tray.BalloonTipClicked += (_, _) =>
        {
            RestoreWindow();
            if (_updateBalloon) SendUpdateState(show: true);
            else Send(new { type = "route", page = "alerts" });
        };
        _clock.Tick += (_, _) => Tick();
        VisibleChanged += (_, _) => Send(new { type = "visibility", visible = Visible });
        Shown += async (_, _) =>
        {
            // Per-monitor DPI scaling can change the bounds during window creation.
            FitToDisplay();
            try { await StartBrowserAsync(); }
            catch (Exception ex) { FailStart(ex); }
        };
    }

    private async Task StartBrowserAsync()
    {
        var environment = await CoreWebView2Environment.CreateAsync(null, Path.Combine(_folder, "View"));
        await _view.EnsureCoreWebView2Async(environment);
        var web = _view.CoreWebView2;
        web.Settings.AreDefaultContextMenusEnabled = false;
        web.Settings.AreDevToolsEnabled = _verify;
        web.Settings.AreBrowserAcceleratorKeysEnabled = false;
        web.Settings.IsZoomControlEnabled = false;
        web.Settings.IsStatusBarEnabled = false;
        web.Settings.AreHostObjectsAllowed = false;
        web.Settings.IsNonClientRegionSupportEnabled = true;
        IsolateDashboard(web, environment);
        web.NavigationStarting += (_, e) => e.Cancel = e.Uri != Origin + "index.html";
        web.NewWindowRequested += (_, e) => e.Handled = true;
        web.ProcessFailed += (_, e) =>
        {
            if (!_quitting && e.ProcessFailedKind is CoreWebView2ProcessFailedKind.RenderProcessExited
                or CoreWebView2ProcessFailedKind.BrowserProcessExited)
                FailStart(new InvalidOperationException("WebView2 stopped. Reopen SignalWatch to resume monitoring."));
        };
        web.PermissionRequested += (_, e) => e.State = CoreWebView2PermissionState.Deny;
        web.NavigationCompleted += (_, e) =>
        {
            if (!e.IsSuccess && !_quitting && !_ready) FailStart(new Exception("Could not load the local dashboard. " + e.WebErrorStatus));
        };
        web.WebMessageReceived += async (_, e) =>
        {
            if (e.Source != Origin + "index.html" || web.Source != e.Source || _quitting || _restoring) return;
            try
            {
                string message = e.WebMessageAsJson;
                if (message.Length > 48 * 1024 * 1024) throw new InvalidDataException("Reduce the export size using filters.");
                using var doc = JsonDocument.Parse(message, new JsonDocumentOptions { MaxDepth = 8, AllowDuplicateProperties = false });
                await ReceiveAsync(doc.RootElement);
            }
            catch (Exception ex)
            {
                if (_verify || !_ready) FailStart(ex);
                else Toast(ex.Message);
            }
        };
        web.Navigate(Origin + "index.html");
    }

    private void FailStart(Exception error)
    {
        if (_verify) File.WriteAllText(Path.Combine(_folder, "error.log"), error.ToString());
        else MessageBox.Show(error.Message, "Unable to load SignalWatch", MessageBoxButtons.OK, MessageBoxIcon.Error);
        Environment.ExitCode = 1;
        Quit();
    }

    private void SetMode(int mode)
    {
        if (_mode == 0 && mode != 0) _normal = Bounds;
        if (mode == 2 && _mode != 2) _beforeFullscreen = _mode;
        _mode = mode;
        SuspendLayout();
        try
        {
            _bar.Visible = mode != 2;
            _maximize.Text = mode == 0 ? "\uE922" : "\uE923";
            _maximize.AccessibleName = _maximize.ToolTipText =
                mode switch { 0 => "Maximize", 1 => "Restore", _ => "Exit full screen" };
            Padding = new Padding(mode == 0 ? 5 : 0);
            FitToDisplay();
        }
        finally
        {
            ResumeLayout(false);
            // Menu visibility can change before Show(), when WinForms skips reflow.
            PerformLayout();
        }
        if (_ready) SendConfig();
    }

    private void FitToDisplay(Screen? target = null)
    {
        if (_verify || _quitting) return;
        var screen = target ?? Screen.FromRectangle(Bounds);
        var area = screen.WorkingArea;
        MinimumSize = new Size(Math.Min(area.Width, 960), Math.Min(area.Height, 580));
        if (_mode != 0)
        {
            Bounds = _mode == 2 ? screen.Bounds : area;
            return;
        }
        // A display may have been disconnected while the dashboard was hidden.
        var w = Math.Clamp(_normal.Width, MinimumSize.Width, area.Width);
        var h = Math.Clamp(_normal.Height, MinimumSize.Height, area.Height);
        Bounds = new Rectangle(Math.Clamp(_normal.X, area.Left, area.Right - w),
            Math.Clamp(_normal.Y, area.Top, area.Bottom - h), w, h);
    }

    private void MoveToMonitor(int direction)
    {
        var screens = Screen.AllScreens.OrderBy(s => s.Bounds.Left).ThenBy(s => s.Bounds.Top).ToArray();
        if (screens.Length < 2) { Toast("Only one display is connected."); return; }
        var current = Screen.FromRectangle(Bounds);
        var index = Array.FindIndex(screens, s => s.DeviceName == current.DeviceName);
        var target = screens[(index + direction + screens.Length) % screens.Length];
        if (_mode == 0) _normal = Bounds;
        _normal.Offset(target.WorkingArea.Left - current.WorkingArea.Left,
            target.WorkingArea.Top - current.WorkingArea.Top);
        FitToDisplay(target);
    }

    protected override void WndProc(ref Message m)
    {
        const int hitTest = 0x84, doubleClick = 0xA3, systemCommand = 0x112;
        const int settingsChanged = 0x1A, displayChanged = 0x7E, dpiChanged = 0x2E0;
        if (m.Msg == doubleClick && m.WParam == 2)
        {
            SetMode(_mode == 1 ? 0 : 1);
            return;
        }
        if (m.Msg == systemCommand)
        {
            switch (m.WParam.ToInt32() & 0xFFF0)
            {
                case 0xF020: Hide(); return; // SC_MINIMIZE
                case 0xF030 when _ready: SetMode(1); return; // SC_MAXIMIZE
            }
        }
        base.WndProc(ref m);
        const int setWorkArea = 0x2F;
        if ((m.Msg is displayChanged or dpiChanged || m.Msg == settingsChanged && m.WParam == setWorkArea) &&
            _ready && !_verify && !_quitting && !_refitPending && IsHandleCreated)
        {
            _refitPending = true;
            BeginInvoke(() =>
            {
                _refitPending = false;
                if (_mode == 0) _normal = Bounds;
                FitToDisplay();
                SendConfig();
            });
        }
        if (m.Msg != hitTest || _mode != 0) return;
        var pt = PointToClient(Cursor.Position);
        bool l = pt.X < 6, r = pt.X >= Width - 6, t = pt.Y < 6, b = pt.Y >= Height - 6;
        if (l || r || t || b)
            m.Result = t ? l ? 13 : r ? 14 : 12 : b ? l ? 16 : r ? 17 : 15 : l ? 10 : 11;
    }

    private void RestoreWindow()
    {
        if (_quitting || _restoring) return;
        Opacity = 1;
        ShowInTaskbar = true;
        if (!Visible) Show();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        if (_mode == 0) _normal = Bounds;
        SetMode(_mode);
        Activate();
    }

    private void Balloon(string title, string body)
    {
        if (_sharing) return;
        _updateBalloon = false;
        _tray.ShowBalloonTip(9000, "SignalWatch · " + title, body, ToolTipIcon.Warning);
    }

    private void Quit() { if (!_restoring) { _quitting = true; Close(); } }
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (_restoring && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; return; }
        if (e.CloseReason == CloseReason.UserClosing && !_quitting && _config.CloseToTray)
        {
            e.Cancel = true;
            Hide();
            return;
        }
        _quitting = true;
        _clock.Stop();
        _shutdown.Cancel();
        _tray.Visible = false;
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _tray?.ContextMenuStrip?.Dispose();
            _tray?.Dispose();
            _clock?.Dispose();
            _shutdown.Dispose();
        }
        base.Dispose(disposing);
    }

    private void Post(string json)
    {
        if (_ready && !_quitting && _view.CoreWebView2.Source == Origin + "index.html")
            _view.CoreWebView2.PostWebMessageAsJson(json);
    }
    private void Send(object value) => Post(JsonSerializer.Serialize(value, Json));
    private void SendConfig() => Send(new { type = "config", config = _config, mode = _mode, screens = Screen.AllScreens.Length });
    private void Toast(string message) => Send(new { type = "toast", message });
    private void Persist(Preferences settings)
    {
        if (_restoring || _quitting) return;
        if (settings.AutoStart != _config.AutoStart && !_verify && !StoreEdition) Program.SetStartup(settings.AutoStart);
        try { _store.SaveSettings(settings); }
        catch
        {
            if (settings.AutoStart != _config.AutoStart && !_verify && !StoreEdition) Program.SetStartup(_config.AutoStart);
            throw;
        }
        if (_ready && _config.ScalePercent!=settings.ScalePercent) _view.ZoomFactor=settings.ScalePercent/100d;
        if (!settings.Automatic || !settings.DiscoverFeeds) _automaticReview?.Cancel();
        _config = settings;
        TopMost = settings.Topmost && !_verify;
        _pause.Checked = !settings.Automatic;
        SendConfig();
    }

    private bool Snoozed => _config.SnoozeUntil > DateTimeOffset.UtcNow;
    private void Snooze(int hours)
    {
        if (hours is not (0 or 1 or 4 or 24)) throw new ArgumentException("Choose a valid snooze duration.");
        Persist(_config with { SnoozeUntil = hours == 0 ? null : DateTimeOffset.UtcNow.AddHours(hours) });
    }
}
