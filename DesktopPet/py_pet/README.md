# Ayayo 桌寵（Python）

桌寵本體改由此目錄執行；**房間／戰鬥／探險仍用 Unity**（`Build/AyayoPet.exe -room`）。

## 啟動

```bat
run.bat
```

或：

```bat
python bake_sprites.py
python ayayo_pet.py
```

## 操作

- **右鍵**她：選單  
  - 前往永劫焚獄 → 開 Unity 房間  
  - 試煉：龍鱗彈幕  
  - 漫步／停止移動  
  - 退下  
- 無一般應用視窗時不會自動亂爬（爬窗邏輯在 Python 版先關閉自動觸發）。

## Unity

- 預設／`-room`：房間  
- `-game trial`：彈幕試煉  
- `-pet`：舊版 C# 桌寵（除錯用）
