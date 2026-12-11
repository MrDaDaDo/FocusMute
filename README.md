# FocusMute

[English](#english) | [繁體中文](#繁體中文)

## English

A small Windows tray tool: pick a list of programs, and FocusMute **mutes them whenever they are not the focused window**, then restores their sound when you switch back.

### Features

- Add programs from the running-process list, by name (e.g. `game.exe`), or by browsing for an exe
- Reacts instantly on window switch, and rescans every 0.5 s (catches programs that start playing audio after losing focus)
- Processes with the same name (e.g. Chrome) are treated as one program
- Only unmutes what FocusMute itself muted — programs you muted manually are left alone
- Restores all muted audio on exit or sign-out
- Optional start with Windows
- Shows each program's window title next to its name
- English / Traditional Chinese UI, chosen automatically from the Windows display language

### Download

Get the exe from [Releases](https://github.com/MrDaDaDo/FocusMute/releases):

- `FocusMute-win-x64.exe` (~0.2 MB) — requires the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0)
- `FocusMute-win-x64-selfcontained.exe` (~49 MB) — runs without installing anything

### Usage

After launch it lives in the system tray. Left-click the icon to open settings; right-click to enable/disable or exit.

### Build

Requires the .NET 10 SDK (Windows).

```
dotnet build -c Release
```

Single-file exe:

```
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true
```

Config file: `%APPDATA%\FocusMute\config.json`

---

## 繁體中文

Windows 系統匣小工具：設定一份程式清單，當這些程式**不是焦點視窗**時自動靜音，切回來就恢復聲音。

### 功能

- 從執行中程式挑選、輸入名稱（例如 `game.exe`）或瀏覽 exe 加入清單
- 切換視窗即時生效，並每 0.5 秒掃描一次（處理失焦後才開始出聲的程式）
- 同名的多個程序（如 Chrome）視為同一程式
- 只解除由 FocusMute 自己設定的靜音，不會動到你手動靜音的程式
- 結束程式或登出時自動還原所有靜音
- 可設定開機自動啟動
- 清單顯示每個程式的視窗標題，方便辨認
- 介面支援英文 / 繁體中文，依 Windows 顯示語言自動切換

### 下載

到 [Releases](https://github.com/MrDaDaDo/FocusMute/releases) 下載：

- `FocusMute-win-x64.exe`（約 0.2 MB）：需要先安裝 [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0)
- `FocusMute-win-x64-selfcontained.exe`（約 49 MB）：免安裝任何東西，直接執行

### 使用

執行後會出現在系統匣。左鍵開設定，右鍵可啟用/停用或結束。

### 建置

需要 .NET 10 SDK（Windows）。

```
dotnet build -c Release
```

單一 exe：

```
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true
```

設定檔位置：`%APPDATA%\FocusMute\config.json`
