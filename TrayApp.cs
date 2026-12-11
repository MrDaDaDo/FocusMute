using System.Drawing.Drawing2D;
using Microsoft.Win32;

namespace FocusMute;

internal sealed class TrayApp : ApplicationContext
{
    private readonly Config _config = Config.Load();
    private readonly FocusMuter _muter = new();
    private readonly NotifyIcon _tray;
    private readonly ToolStripMenuItem _enabledItem;
    private readonly Icon _iconOn = MakeIcon(true);
    private readonly Icon _iconOff = MakeIcon(false);
    private SettingsForm? _settings;

    public TrayApp()
    {
        _enabledItem = new ToolStripMenuItem(Strings.MenuEnabled, null, (_, _) => SetEnabled(!_config.Enabled));

        var menu = new ContextMenuStrip();
        menu.Items.Add(Strings.MenuSettings, null, (_, _) => ShowSettings());
        menu.Items.Add(_enabledItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(Strings.MenuExit, null, (_, _) => ExitThread());

        _tray = new NotifyIcon { ContextMenuStrip = menu, Visible = true };
        _tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) ShowSettings(); };

        SystemEvents.SessionEnding += OnSessionEnding;
        Refresh();

        if (_config.Processes.Count == 0) ShowSettings();
    }

    public void SetEnabled(bool enabled)
    {
        _config.Enabled = enabled;
        _config.Save();
        Refresh();
        _settings?.SyncFromConfig();
    }

    public IReadOnlySet<string> AudioProcessNames => _muter.AudioProcessNames;

    public void ConfigChanged()
    {
        _config.Save();
        Refresh();
    }

    private void Refresh()
    {
        _enabledItem.Checked = _config.Enabled;
        _tray.Icon = _config.Enabled ? _iconOn : _iconOff;
        _tray.Text = _config.Enabled
            ? Strings.TrayOn(_config.Processes.Count)
            : Strings.TrayOff;
        _muter.Update(_config);
    }

    private void ShowSettings()
    {
        if (_settings == null || _settings.IsDisposed)
        {
            _settings = new SettingsForm(_config, this);
            _settings.Show();
        }
        if (_settings.WindowState == FormWindowState.Minimized)
            _settings.WindowState = FormWindowState.Normal;
        _settings.Activate();
    }

    private void OnSessionEnding(object? sender, SessionEndingEventArgs e) => _muter.RestoreAll();

    protected override void ExitThreadCore()
    {
        SystemEvents.SessionEnding -= OnSessionEnding;
        if (_settings is { IsDisposed: false }) _settings.Close();
        _muter.Dispose(); // 會還原所有被靜音的程式
        _tray.Visible = false;
        _tray.Dispose();
        base.ExitThreadCore();
    }

    private static Icon MakeIcon(bool on)
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var color = on ? Color.FromArgb(0, 120, 215) : Color.Gray;
            using var brush = new SolidBrush(color);
            // 喇叭
            g.FillPolygon(brush, new PointF[]
            {
                new(3, 11), new(10, 11), new(18, 4), new(18, 28), new(10, 21), new(3, 21)
            });
            // 靜音叉叉
            using var pen = new Pen(on ? Color.FromArgb(220, 50, 50) : Color.DarkGray, 3.5f)
            { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLine(pen, 21, 11, 29, 21);
            g.DrawLine(pen, 29, 11, 21, 21);
        }
        return Icon.FromHandle(bmp.GetHicon());
    }
}
