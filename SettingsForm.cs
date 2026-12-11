using System.Diagnostics;

namespace FocusMute;

internal sealed class SettingsForm : Form
{
    private readonly Config _config;
    private readonly TrayApp _app;

    private readonly ListBox _list = new() { Dock = DockStyle.Fill, IntegralHeight = false, SelectionMode = SelectionMode.MultiExtended };
    private readonly ComboBox _input = new() { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDown };
    private readonly CheckBox _enabled = new() { Text = Strings.EnableMute, AutoSize = true };
    private readonly CheckBox _startup = new() { Text = Strings.StartWithWindows, AutoSize = true };
    private bool _syncing;

    public SettingsForm(Config config, TrayApp app)
    {
        _config = config;
        _app = app;

        Text = Strings.SettingsTitle;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(520, 400);
        MinimumSize = new Size(380, 300);
        Font = new Font(Strings.FontName, 9f);
        AutoScaleMode = AutoScaleMode.Dpi;

        var addBtn = new Button { Text = Strings.Add, AutoSize = true };
        var browseBtn = new Button { Text = Strings.Browse, AutoSize = true };
        var removeBtn = new Button { Text = Strings.RemoveSelected, AutoSize = true };

        addBtn.Click += (_, _) => AddFromInput();
        browseBtn.Click += (_, _) => Browse();
        removeBtn.Click += (_, _) => RemoveSelected();
        _input.DropDown += (_, _) => FillRunningProcesses();
        _input.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) { AddFromInput(); e.SuppressKeyPress = true; }
        };
        _list.KeyDown += (_, e) => { if (e.KeyCode == Keys.Delete) RemoveSelected(); };

        _enabled.CheckedChanged += (_, _) => { if (!_syncing) _app.SetEnabled(_enabled.Checked); };
        _startup.CheckedChanged += (_, _) =>
        {
            if (_syncing) return;
            try { Config.StartupEnabled = _startup.Checked; }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, Strings.StartupError); }
        };

        var inputRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, AutoSize = true };
        inputRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        inputRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        inputRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        inputRow.Controls.Add(_input, 0, 0);
        inputRow.Controls.Add(addBtn, 1, 0);
        inputRow.Controls.Add(browseBtn, 2, 0);

        var bottomRow = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false };
        bottomRow.Controls.Add(_enabled);
        bottomRow.Controls.Add(_startup);
        bottomRow.Controls.Add(removeBtn);
        removeBtn.Margin = new Padding(24, 0, 0, 0);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(10) };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.Controls.Add(new Label
        {
            Text = Strings.SettingsHelp,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 8)
        });
        root.Controls.Add(inputRow);
        root.Controls.Add(_list);
        root.Controls.Add(bottomRow);
        Controls.Add(root);

        SyncFromConfig();
    }

    /// <summary>清單項目：程式名稱 + 視窗標題（顯示用）。</summary>
    private sealed record ProcItem(string Exe, string? Title)
    {
        public override string ToString() =>
            string.IsNullOrWhiteSpace(Title) ? Exe : $"{Exe}{TitleSeparator}{Title}";
    }

    private const string TitleSeparator = "  —  ";

    public void SyncFromConfig()
    {
        _syncing = true;
        _enabled.Checked = _config.Enabled;
        _startup.Checked = Config.StartupEnabled;

        // 執行中的程式用目前的視窗標題，並記下來；沒在執行就用上次記住的標題
        var live = GetWindowTitles();
        bool changed = false;
        foreach (var p in _config.Processes)
        {
            var key = Config.Normalize(p);
            if (live.TryGetValue(key, out var t) && _config.GetTitle(p) != t)
            {
                _config.Titles[key] = t;
                changed = true;
            }
        }
        if (changed) _config.Save();

        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var p in _config.Processes) _list.Items.Add(new ProcItem(p, _config.GetTitle(p)));
        _list.EndUpdate();
        _syncing = false;
    }

    private void AddFromInput()
    {
        // 從下拉選單選的項目，文字是「名稱 — 標題」
        if (_input.SelectedItem is ProcItem item && _input.Text == item.ToString())
            AddProcess(item.Exe, item.Title);
        else
            AddProcess(_input.Text, null);
    }

    private void AddProcess(string text, string? title)
    {
        int sep = text.IndexOf(TitleSeparator, StringComparison.Ordinal);
        if (sep >= 0) text = text[..sep];

        var key = Config.Normalize(text);
        if (key.Length == 0) return;
        if (!_config.Processes.Any(p => Config.Normalize(p) == key))
        {
            _config.Processes.Add(key + ".exe");
            title ??= GetWindowTitles().GetValueOrDefault(key);
            if (!string.IsNullOrWhiteSpace(title)) _config.Titles[key] = title;
            _app.ConfigChanged();
            SyncFromConfig();
        }
        _input.SelectedItem = null;
        _input.Text = "";
    }

    private void RemoveSelected()
    {
        var selected = _list.SelectedItems.Cast<ProcItem>().Select(i => i.Exe).ToList();
        if (selected.Count == 0) return;
        _config.Processes.RemoveAll(selected.Contains);
        foreach (var s in selected) _config.Titles.Remove(Config.Normalize(s));
        _app.ConfigChanged();
        SyncFromConfig();
    }

    private void Browse()
    {
        using var dlg = new OpenFileDialog { Filter = Strings.ExeFilter, Title = Strings.BrowseTitle };
        if (dlg.ShowDialog(this) == DialogResult.OK) AddProcess(dlg.FileName, null);
    }

    /// <summary>執行中程式的主視窗標題（正規化名稱 → 標題）。</summary>
    private static Dictionary<string, string> GetWindowTitles()
    {
        var titles = new Dictionary<string, string>();
        foreach (var p in Process.GetProcesses())
        {
            using (p)
            {
                try
                {
                    var t = p.MainWindowTitle;
                    if (!string.IsNullOrWhiteSpace(t))
                        titles.TryAdd(p.ProcessName.ToLowerInvariant(), t);
                }
                catch { }
            }
        }
        return titles;
    }

    /// <summary>下拉選單：有視窗或正在使用音訊的執行中程式。</summary>
    private void FillRunningProcesses()
    {
        var names = new HashSet<string>();
        var self = Process.GetCurrentProcess().ProcessName.ToLowerInvariant();

        foreach (var p in Process.GetProcesses())
        {
            using (p)
            {
                try
                {
                    if (p.MainWindowHandle != IntPtr.Zero)
                        names.Add(p.ProcessName.ToLowerInvariant());
                }
                catch { }
            }
        }
        AudioSessions.ForEachSession((_, pid, _) =>
        {
            var n = FocusMuter.GetProcessName(pid);
            if (n != null) names.Add(n);
        });
        names.Remove(self);

        var titles = GetWindowTitles();
        var existing = _config.Processes.Select(Config.Normalize).ToHashSet();
        _input.BeginUpdate();
        _input.Items.Clear();
        foreach (var n in names.Where(n => !existing.Contains(n)).Order(StringComparer.OrdinalIgnoreCase))
            _input.Items.Add(new ProcItem(n + ".exe", titles.GetValueOrDefault(n)));
        int widest = _input.Items.Cast<object>()
            .Select(o => TextRenderer.MeasureText(o.ToString(), _input.Font).Width)
            .DefaultIfEmpty(0).Max() + SystemInformation.VerticalScrollBarWidth + 8;
        _input.DropDownWidth = Math.Clamp(widest, _input.Width, Screen.FromControl(this).WorkingArea.Width / 2);
        _input.EndUpdate();
    }
}
