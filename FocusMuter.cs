using System.Diagnostics;
using System.Runtime.InteropServices;

namespace FocusMute;

/// <summary>
/// 核心邏輯：清單中的程式若不是前景視窗，就把它的音訊工作階段靜音；回到前景時解除。
/// 只會解除「由本程式靜音」的工作階段，使用者自己手動靜音的不會被動到。
/// </summary>
internal sealed class FocusMuter : IDisposable
{
    private static Guid EventContext = new("6B1F0E2A-5C3D-4E8F-9A1B-2C3D4E5F6A7B");

    private readonly HashSet<string> _mutedByUs = new();
    private readonly System.Windows.Forms.Timer _timer;
    private readonly WinEventDelegate _hookProc; // 必須持有參考，避免被 GC
    private readonly IntPtr _hook;

    private HashSet<string> _targets = new();
    private bool _enabled;

    public FocusMuter()
    {
        _hookProc = (_, _, _, _, _, _, _) => Apply();
        _hook = SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, IntPtr.Zero,
            _hookProc, 0, 0, WINEVENT_OUTOFCONTEXT);

        // 定期掃描：處理失焦後才開始出聲的新工作階段
        _timer = new System.Windows.Forms.Timer { Interval = 500 };
        _timer.Tick += (_, _) => Apply();
        _timer.Start();
    }

    public void Update(Config config)
    {
        _enabled = config.Enabled;
        _targets = config.NormalizedTargets();
        Apply();
    }

    private bool _applying, _pending;

    public void Apply()
    {
        // STA 執行緒上的跨 apartment COM 呼叫可能會處理訊息，導致重入
        if (_applying) { _pending = true; return; }
        _applying = true;
        try
        {
            do { _pending = false; ApplyCore(); } while (_pending);
        }
        finally { _applying = false; }
    }

    private void ApplyCore()
    {
        string? foreground = _enabled ? GetForegroundProcessName() : null;
        var nameCache = new Dictionary<uint, string?>();
        var seen = new HashSet<string>();

        bool ok = AudioSessions.ForEachSession((id, pid, volume) =>
        {
            seen.Add(id);
            if (!nameCache.TryGetValue(pid, out var name))
                nameCache[pid] = name = GetProcessName(pid);

            bool shouldMute = _enabled && name != null && _targets.Contains(name) && name != foreground;
            bool ours = _mutedByUs.Contains(id);

            if (shouldMute && !ours)
            {
                volume.GetMute(out int alreadyMuted);
                if (alreadyMuted == 0 && volume.SetMute(1, ref EventContext) == 0)
                    _mutedByUs.Add(id);
            }
            else if (!shouldMute && ours)
            {
                volume.SetMute(0, ref EventContext);
                _mutedByUs.Remove(id);
            }
        });

        if (ok) _mutedByUs.RemoveWhere(id => !seen.Contains(id));
    }

    /// <summary>還原所有由本程式靜音的工作階段。</summary>
    public void RestoreAll()
    {
        AudioSessions.ForEachSession((id, _, volume) =>
        {
            if (_mutedByUs.Remove(id))
                volume.SetMute(0, ref EventContext);
        });
        _mutedByUs.Clear();
    }

    public void Dispose()
    {
        _timer.Stop();
        _timer.Dispose();
        if (_hook != IntPtr.Zero) UnhookWinEvent(_hook);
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
