using System.Diagnostics;

namespace FocusMute;

internal sealed class SettingsForm : Form
{
    private readonly Config _config;
    private readonly TrayApp _app;

    private readonly ListBox _list = new() { Dock = DockStyle.Fill, IntegralHeight = false, SelectionMode = SelectionMode.MultiExtended };
    private readonly ComboBox _input = new() { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDown };
    private readonly CheckBox _enabled = new() { Text = "啟用失焦靜音", AutoSize = true };
    private readonly CheckBox _startup = new() { Text = "開機時自動啟動", AutoSize = true };
    private bool _syncing;

    public SettingsForm(Config config, TrayApp app)
    {
        _config = config;
        _app = app;

        Text = "FocusMute 設定";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(460, 400);
        MinimumSize = new Size(380, 300);
        Font = new Font("Microsoft JhengHei UI", 9f);
        AutoScaleMode = AutoScaleMode.Dpi;

        var addBtn = new Button { Text = "加入", AutoSize = true };
        var browseBtn = new Button { Text = "瀏覽...", AutoSize = true };
        var removeBtn = new Button { Text = "移除選取", AutoSize = true };

        addBtn.Click += (_, _) => AddProcess(_input.Text);
        browseBtn.Click += (_, _) => Browse();
        removeBtn.Click += (_, _) => RemoveSelected();
        _input.DropDown += (_, _) => FillRunningProcesses();
        _input.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) { AddProcess(_input.Text); e.SuppressKeyPress = true; }
        };
        _list.KeyDown += (_, e) => { if (e.KeyCode == Keys.Delete) RemoveSelected(); };

        _enabled.CheckedChanged += (_, _) => { if (!_syncing) _app.SetEnabled(_enabled.Checked); };
        _startup.CheckedChanged += (_, _) =>
        {
            if (_syncing) return;
            try { Config.StartupEnabled = _startup.Checked; }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "無法設定開機啟動"); }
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
            Text = "下列程式在「不是目前焦點視窗」時會自動靜音，切回來就恢復聲音。\n" +
                   "可從下拉選單挑選執行中的程式、直接輸入名稱（例如 game.exe），或瀏覽 exe 檔。",
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 8)
        });
        root.Controls.Add(inputRow);
        root.Controls.Add(_list);
        root.Controls.Add(bottomRow);
        Controls.Add(root);

        SyncFromConfig();
    }

    public void SyncFromConfig()
    {
        _syncing = true;
        _enabled.Checked = _config.Enabled;
        _startup.Checked = Config.StartupEnabled;
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var p in _config.Processes) _list.Items.Add(p);
        _list.EndUpdate();
        _syncing = false;
    }

    private void AddProcess(string text)
    {
        var key = Config.Normalize(text);
        if (key.Length == 0) return;
        if (_config.Processes.Any(p => Config.Normalize(p) == key))
        {
            _input.Text = "";
            return;
        }
        _config.Processes.Add(key + ".exe");
        _app.ConfigChanged();
        SyncFromConfig();
        _input.Text = "";
    }

    private void RemoveSelected()
    {
        var selected = _list.SelectedItems.Cast<string>().ToList();
        if (selected.Count == 0) return;
        _config.Processes.RemoveAll(selected.Contains);
        _app.ConfigChanged();
        SyncFromConfig();
    }

    private void Browse()
    {
        using var dlg = new OpenFileDialog { Filter = "程式 (*.exe)|*.exe", Title = "選擇要加入的程式" };
        if (dlg.ShowDialog(this) == DialogResult.OK) AddProcess(dlg.FileName);
    }

    /// <summary>下拉選單：有視窗或正在使用音訊的執行中程式。</summary>
    private void FillRunningProcesses()
    {
        var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        var self = Environment.ProcessId;

        foreach (var p in Process.GetProcesses())
        {
            using (p)
            {
                try
                {
                    if (p.Id != self && p.MainWindowHandle != IntPtr.Zero)
                        names.Add(p.ProcessName + ".exe");
                }
                catch { }
            }
        }
        AudioSessions.ForEachSession((_, pid, _) =>
        {
            var n = FocusMuter.GetProcessName(pid);
            if (n != null) names.Add(n + ".exe");
        });

        var existing = _config.Processes.Select(Config.Normalize).ToHashSet();
        _input.BeginUpdate();
        _input.Items.Clear();
        foreach (var n in names.Where(n => !existing.Contains(Config.Normalize(n))))
            _input.Items.Add(n);
        _input.EndUpdate();
    }
}
