using System.Diagnostics;
using System.Runtime.InteropServices;

namespace FocusMute;

/// <summary>
/// 核心邏輯：清單中的程式若不是前景視窗，就把它的音訊工作階段靜音；回到前景時解除。
/// 只會解除「由本程式靜音」的工作階段，使用者自己手動靜音的不會被動到。
///
/// 所有音訊（COM）操作都在獨立的 MTA 背景執行緒執行。若放在 UI（STA）執行緒，
/// 跨程序 COM 呼叫進行中時系統會丟棄滑鼠點擊並發出「登」聲，導致視窗要點兩次才會出現。
/// </summary>
internal sealed class FocusMuter : IDisposable
{
    private static Guid EventContext = new("6B1F0E2A-5C3D-4E8F-9A1B-2C3D4E5F6A7B");

    private readonly object _gate = new();
    private readonly HashSet<string> _mutedByUs = new();
    private readonly AutoResetEvent _wake = new(false);
    private readonly Thread _worker;
    private readonly WinEventDelegate _hookProc; // 必須持有參考，避免被 GC
    private readonly IntPtr _hook;

    private volatile HashSet<string> _targets = new();
    private volatile bool _enabled;
    private volatile bool _stopping;

    /// <summary>最近一次掃描到正在使用音訊的程式（正規化名稱）。</summary>
    public IReadOnlySet<string> AudioProcessNames { get; private set; } = new HashSet<string>();

    // 記錄「由本程式靜音」的工作階段；程式被強制結束或當掉後，下次啟動仍能接手解除靜音
    private static readonly string StateFile = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FocusMute", "muted.txt");

    private void LoadState()
    {
        try
        {
            if (File.Exists(StateFile))
                _mutedByUs.UnionWith(File.ReadAllLines(StateFile).Where(l => l.Length > 0));
        }
        catch { }
    }

    private void SaveState()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(StateFile)!);
            File.WriteAllLines(StateFile, _mutedByUs);
        }
        catch { }
    }

    public FocusMuter()
    {
        LoadState();

        _hookProc = (_, _, _, _, _, _, _) => _wake.Set();
        _hook = SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, IntPtr.Zero,
            _hookProc, 0, 0, WINEVENT_OUTOFCONTEXT);

        _worker = new Thread(WorkerLoop) { IsBackground = true, Name = "FocusMute audio" };
        _worker.SetApartmentState(ApartmentState.MTA);
        _worker.Start();
    }

    public void Update(Config config)
    {
        _targets = config.NormalizedTargets();
        _enabled = config.Enabled;
        _wake.Set();
    }

    private void WorkerLoop()
    {
        while (!_stopping)
        {
            // 前景切換時立即執行；另外每 0.5 秒掃描，處理失焦後才開始出聲的新工作階段
            _wake.WaitOne(500);
            if (_stopping) break;
            try { lock (_gate) ApplyCore(); }
            catch { /* 下一輪再試 */ }
        }
    }

    private void ApplyCore()
    {
        bool enabled = _enabled;
        var targets = _targets;
        string? foreground = enabled ? GetForegroundProcessName() : null;
        var nameCache = new Dictionary<uint, string?>();
        var seen = new HashSet<string>();
        bool changed = false;

        bool ok = AudioSessions.ForEachSession((id, pid, volume) =>
        {
            seen.Add(id);
            if (!nameCache.TryGetValue(pid, out var name))
                nameCache[pid] = name = GetProcessName(pid);

            bool shouldMute = enabled && name != null && targets.Contains(name) && name != foreground;
            bool ours = _mutedByUs.Contains(id);

            if (shouldMute && !ours)
            {
                volume.GetMute(out int alreadyMuted);
                if (alreadyMuted == 0 && volume.SetMute(1, ref EventContext) == 0)
                    changed |= _mutedByUs.Add(id);
            }
            else if (!shouldMute && ours)
            {
                volume.SetMute(0, ref EventContext);
                changed |= _mutedByUs.Remove(id);
            }
        });

        if (ok)
        {
            changed |= _mutedByUs.RemoveWhere(id => !seen.Contains(id)) > 0;
            AudioProcessNames = nameCache.Values.OfType<string>().ToHashSet();
        }
        if (changed) SaveState();
    }

    /// <summary>還原所有由本程式靜音的工作階段（在 MTA 執行緒上執行，可從任何執行緒呼叫）。</summary>
    public void RestoreAll()
    {
        var t = new Thread(() =>
        {
            lock (_gate)
            {
                AudioSessions.ForEachSession((id, _, volume) =>
                {
                    if (_mutedByUs.Remove(id))
                        volume.SetMute(0, ref EventContext);
                });
                _mutedByUs.Clear();
                SaveState();
            }
        }) { IsBackground = true };
        t.SetApartmentState(ApartmentState.MTA);
        t.Start();
        t.Join(3000);
    }

    public void Dispose()
    {
        if (_hook != IntPtr.Zero) UnhookWinEvent(_hook);
        _stopping = true;
        _wake.Set();
        _worker.Join(3000);
        RestoreAll();
    }

    // ---------------- 前景程式偵測 ----------------

    public static string? GetForegroundProcessName()
    {
        IntPtr hwnd = GetForegroundWindow();
        if (hwnd == IntPtr.Zero) return null;
        GetWindowThreadProcessId(hwnd, out uint pid);
        string? name = GetProcessName(pid);

        // UWP / 市集 App 的外框是 ApplicationFrameHost，真正的程式在子視窗裡
        if (name == "applicationframehost")
        {
            uint inner = 0;
            EnumChildWindows(hwnd, (child, _) =>
            {
                GetWindowThreadProcessId(child, out uint childPid);
                if (childPid != pid) { inner = childPid; return false; }
                return true;
            }, IntPtr.Zero);
            if (inner != 0) name = GetProcessName(inner);
        }
        return name;
    }

    public static string? GetProcessName(uint pid)
    {
        try
        {
            using var p = Process.GetProcessById((int)pid);
            return p.ProcessName.ToLowerInvariant();
        }
        catch
        {
            return null;
        }
    }

    // ---------------- Win32 ----------------

    private const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
    private const uint WINEVENT_OUTOFCONTEXT = 0x0000;

    private delegate void WinEventDelegate(IntPtr hWinEventHook, uint eventType, IntPtr hwnd,
        int idObject, int idChild, uint dwEventThread, uint dwmsEventTime);

    private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr hmodWinEventProc,
        WinEventDelegate lpfnWinEventProc, uint idProcess, uint idThread, uint dwFlags);

    [DllImport("user32.dll")]
    private static extern bool UnhookWinEvent(IntPtr hWinEventHook);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [DllImport("user32.dll")]
    private static extern bool EnumChildWindows(IntPtr hWndParent, EnumWindowsProc lpEnumFunc, IntPtr lParam);
}