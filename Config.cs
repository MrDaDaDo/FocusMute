using System.Text.Json;
using Microsoft.Win32;

namespace FocusMute;

internal sealed class Config
{
    public bool Enabled { get; set; } = true;
    public List<string> Processes { get; set; } = new();

    /// <summary>正規化程式名稱 → 最後看到的視窗標題（僅供顯示）。</summary>
    public Dictionary<string, string> Titles { get; set; } = new();

    public string? GetTitle(string process) => Titles.GetValueOrDefault(Normalize(process));

    private static readonly string Dir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FocusMute");
    private static readonly string FilePath = Path.Combine(Dir, "config.json");
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static Config Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<Config>(File.ReadAllText(FilePath)) ?? new Config();
        }
        catch
        {
            // 設定檔壞掉就用預設值
        }
        return new Config();
    }

    public void Save()
    {
        Directory.CreateDirectory(Dir);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, JsonOptions));
    }

    /// <summary>"Game.exe" / "C:\x\Game.exe" / "game" → "game"</summary>
    public static string Normalize(string name)
    {
        name = name.Trim();
        var file = Path.GetFileName(name);
        if (file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            file = file[..^4];
        return file.ToLowerInvariant();
    }

    public HashSet<string> NormalizedTargets() =>
        Processes.Select(Normalize).Where(s => s.Length > 0).ToHashSet();

    // ---- 開機自動啟動 ----
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValue = "FocusMute";

    public static bool StartupEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(RunValue) is string;
        }
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value)
                key.SetValue(RunValue, $"\"{Environment.ProcessPath}\"");
            else
                key.DeleteValue(RunValue, false);
        }
    }
}
