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
    private bool _ready, _quitting;
    private int _mode;
    private Rectangle _normal;
    private int _beforeFullscreen = 1;

    internal Dashboard(string folder, bool verify, bool tray, EventWaitHandle activate)
    {
        _activate = activate;
        _verify = verify;
        _folder = folder;
        _database = Path.Combine(folder, "signals.sqlite");
        _store = new Store(_database, Feeds.Defaults);
        _config = _store.Settings();
        Text = "SignalWatch";
        Icon = new Icon(typeof(Dashboard).Assembly.GetManifestResourceStream("SignalWatch.ico")!);
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = Color.FromArgb(9, 15, 25);
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        var area = Screen.FromPoint(Cursor.Position).WorkingArea;
        MinimumSize = new Size(Math.Min(area.Width, 960), Math.Min(area.Height, 580));
        var width = Math.Min(1440, area.Width * 9 / 10);
        var height = Math.Min(920, area.Height * 9 / 10);
        _normal = new Rectangle(area.X + (area.Width - width) / 2, area.Y + (area.Height - height) / 2, width, height);
        Bounds = _normal;
        SetMode(_config.FullScreen ? 2 : 1);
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
        Shown += async (_, _) =>
        {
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
            if (e.Source != Origin + "index.html" || _quitting) return;
            try
            {
                using var doc = JsonDocument.Parse(e.WebMessageAsJson);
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
        var screen = Screen.FromControl(this);
        if (mode == 2 && _mode != 2) _beforeFullscreen = _mode;
        _mode = mode;
        if (_maximize != null)
        {
            _maximize.Text = mode == 1 ? "\uE923" : "\uE922";
            _maximize.AccessibleName = _maximize.ToolTipText = mode == 1 ? "Restore" : "Maximize";
        }
        Padding = new Padding(mode == 0 ? 5 : 0);
        Bounds = mode switch { 2 => screen.Bounds, 1 => screen.WorkingArea, _ => _normal };
        if (_ready) SendConfig();
    }

    protected override void WndProc(ref Message m)
    {
        const int hitTest = 0x84, doubleClick = 0xA3, systemCommand = 0x112;
        if (m.Msg == doubleClick && m.WParam == 2)
        {
            SetMode(_mode == 1 ? 0 : 1);
            return;
        }
        if (m.Msg == systemCommand && (m.WParam.ToInt32() & 0xFFF0) == 0xF020)
        {
            Hide();
            return;
        }
        base.WndProc(ref m);
        if (m.Msg != hitTest || _mode != 0) return;
        var pt = PointToClient(Cursor.Position);
        bool l = pt.X < 6, r = pt.X >= Width - 6, t = pt.Y < 6, b = pt.Y >= Height - 6;
        if (l || r || t || b)
            m.Result = t ? l ? 13 : r ? 14 : 12 : b ? l ? 16 : r ? 17 : 15 : l ? 10 : 11;
    }

    private void RestoreWindow()
    {
        if (_quitting) return;
        Opacity = 1;
        ShowInTaskbar = true;
        if (!Visible) Show();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        if (_mode != 0) SetMode(_mode);
        Activate();
    }

    private void Balloon(string title, string body)
    {
        _updateBalloon = false;
        _tray.ShowBalloonTip(9000, "SignalWatch · " + title, body, ToolTipIcon.Warning);
    }

    private void Quit() { _quitting = true; Close(); }
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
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
    private void SendConfig() => Send(new { type = "config", config = _config, mode = _mode });
    private void Toast(string message) => Send(new { type = "toast", message });
    private void Persist(Preferences settings)
    {
        if (settings.AutoStart != _config.AutoStart && !_verify) Program.SetStartup(settings.AutoStart);
        _store.SaveSettings(settings);
        _config = settings;
        TopMost = settings.Topmost && !_verify;
        _pause.Checked = !settings.Automatic;
        _retryAfter = default;
        SendConfig();
    }
}
