using System.Globalization;

namespace FocusMute;

/// <summary>介面文字。依作業系統 UI 語言自動選擇：中文（zh-*）用繁體中文，其餘用英文。</summary>
internal static class Strings
{
    // 可用環境變數 FOCUSMUTE_LANG=en / zh 強制指定語言
    public static readonly bool IsChinese =
        (Environment.GetEnvironmentVariable("FOCUSMUTE_LANG") ?? CultureInfo.CurrentUICulture.Name)
        .StartsWith("zh", StringComparison.OrdinalIgnoreCase);

    private static string T(string en, string zh) => IsChinese ? zh : en;

    public static string FontName => IsChinese ? "Microsoft JhengHei UI" : "Segoe UI";

    // Program
    public static string AlreadyRunning => T(
        "FocusMute is already running (check the system tray).",
        "FocusMute 已經在執行中（請查看右下角系統匣）。");

    // Tray
    public static string MenuSettings => T("Settings...", "設定...");
    public static string MenuEnabled => T("Enabled", "啟用");
    public static string MenuExit => T("Exit", "結束");
    public static string TrayOn(int count) => T(
        $"FocusMute: enabled ({count} program{(count == 1 ? "" : "s")})",
        $"FocusMute：啟用（{count} 個程式）");
    public static string TrayOff => T("FocusMute: disabled", "FocusMute：已停用");

    // Settings
    public static string SettingsTitle => T("FocusMute Settings", "FocusMute 設定");
    public static string SettingsHelp => T(
        "The programs below are muted whenever they are not the focused window,\n" +
        "and unmuted when you switch back. Pick a running program from the drop-down,\n" +
        "type a name (e.g. game.exe), or browse for an exe.",
        "下列程式在「不是目前焦點視窗」時會自動靜音，切回來就恢復聲音。\n" +
        "可從下拉選單挑選執行中的程式、直接輸入名稱（例如 game.exe），或瀏覽 exe 檔。");
    public static string Add => T("Add", "加入");
    public static string Browse => T("Browse...", "瀏覽...");
    public static string RemoveSelected => T("Remove selected", "移除選取");
    public static string EnableMute => T("Mute on focus loss", "啟用失焦靜音");
    public static string StartWithWindows => T("Start with Windows", "開機時自動啟動");
    public static string StartupError => T("Could not set startup", "無法設定開機啟動");
    public static string ExeFilter => T("Programs (*.exe)|*.exe", "程式 (*.exe)|*.exe");
    public static string BrowseTitle => T("Choose a program to add", "選擇要加入的程式");
}
