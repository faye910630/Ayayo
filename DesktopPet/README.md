# Ayayo 點陣桌寵（Unity + C#）

120×120 點陣風的 Ayayo，住在 Windows 桌面上：透明、無邊框、永遠在最上層，滑鼠不在她身上時點擊會穿透。

## 打開與建置

1. Unity Hub → Add → 選這個 `DesktopPet` 資料夾（專案設定是 Unity 6000.6.10f1，其他 Unity 6 版本也可以）。
2. 打開後選單 **Ayayo > Build Windows**，會輸出 `DesktopPet/Build/AyayoPet.exe`。
3. 執行 `AyayoPet.exe` 就會出現在桌面上。

批次建置：
```
Unity.exe -batchmode -quit -projectPath DesktopPet -executeMethod BuildScript.Build -logFile build.log
```

> 透明視窗只在建置出來的 exe 裡有效；在 Unity 編輯器按 Play 只會看到動畫（黑底）。

## 操作

| 動作 | 效果 |
|---|---|
| 滑鼠移動 | 視線和頭跟著滑鼠；滑鼠離很遠時頭轉向斜側 |
| 點一下 | 轉一圈 |
| 雙擊 | 打開 Ayayo 的房間 |
| 拖曳 | 拎起來，放開會掉下來（可以甩出去） |
| 中鍵 | 轉兩圈 |
| 右鍵 | 點陣惡魔風選單：前往永劫焚獄、獻上祭品、業火淨身、沉眠／甦醒、試煉、背負業火鐮、投擲業火鐮、迴旋、攀上窗沿／躍下、漫步、視線追隨、退下 |
| 在頭上來回移動滑鼠 | 摸頭：閉眼、臉紅、冒愛心，愉悅上升（房間裡也可以） |

她會自己在工作列上走來走去、轉圈、走到視窗旁邊沿邊緣爬上去，在視窗頂端散步；拖動視窗她會跟著移動，關掉或縮小視窗她會掉下來。

## 房間、養成、小遊戲

- **房間**（`AyayoPet.exe -room`）：哥德風小閣樓。左上狀態條，右邊按鈕「餵食／洗澡／玩耍／睡覺／小遊戲」，下面對話框；點她會說話。
- **養成**：飽食、清潔、心情、體力會隨時間下降（關掉程式也照算，最多算 12 小時）。存檔在 `%USERPROFILE%\AppData\LocalLow\Faye\Ayayo\care.json`，桌寵、房間、小遊戲共用。體力低於 15 會自己睡覺，睡飽自己醒。
- **小遊戲「接糖果」**（`AyayoPet.exe -game catch`）：← → / A D 或滑鼠移動，糖果 +1、紅龍鱗 +3、荊棘球 −3 並暈一下；60 秒結束，分數加心情。

## 檔案

- `Assets/Resources/Ayayo/<視角>/*.png`：分層點陣圖（front、right45、right、back、left、left45）
  - `body_idle`、`body_walk0~3`（走路／爬窗）、`body_climb0~3`（側面爬，備用）
  - `head`、`iris_XY`（眼珠 9 個方向，X/Y = 0 左上 ~ 2 右下）、`lids`、`closed`（眨眼）、`hair`、`head_outline`
- `Assets/Scripts/`
  - `Boot.cs` 進入點，執行時產生相機與角色
  - `DesktopWindow.cs` 透明置頂視窗、點擊穿透、移動視窗
  - `WindowScanner.cs` 列出可以爬的視窗
  - `PetRig.cs` 分層顯示、眨眼、點擊判定
  - `Pet.cs` 行為（發呆、走路、轉圈、爬視窗、跳下來、掉落、拖曳、右鍵選單）
  - `Win32.cs` Windows API
  - `Care.cs` 養成數值與存檔
  - `RoomScene.cs` 房間
  - `CatchGame.cs` 小遊戲
  - `Pix.cs` 程式畫的點陣道具與背景
- `Assets/Editor/` 匯入設定（最近鄰、不壓縮）與一鍵建置
- `Tools/make_sprites.py`：從 `l2d/*.psd` 重新產生點陣圖
  ```
  pip install psd-tools pillow numpy
  python Tools/make_sprites.py ../l2d Assets/Resources/Ayayo 32
  ```
