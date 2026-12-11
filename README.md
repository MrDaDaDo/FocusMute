# FocusMute

Windows 系統匣小工具：設定一份程式清單，當這些程式**不是焦點視窗**時自動靜音，切回來就恢復聲音。

## 功能

- 從執行中程式挑選、輸入名稱（例如 `game.exe`）或瀏覽 exe 加入清單
- 切換視窗即時生效，並每 0.5 秒掃描一次（處理失焦後才開始出聲的程式）
- 同名的多個程序（如 Chrome）視為同一程式
- 只解除由 FocusMute 自己設定的靜音，不會動到你手動靜音的程式
- 結束程式或登出時自動還原所有靜音
- 可設定開機自動啟動

## 建置

需要 .NET 10 SDK（Windows）。

```
dotnet build -c Release
```

單一 exe：

```
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true
```

設定檔位置：`%APPDATA%\FocusMute\config.json`
