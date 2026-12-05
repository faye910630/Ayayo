# Ayayo（永劫焚獄）

Windows 點陣桌寵。Ayayo 住在桌面上：透明、無邊框、置頂；滑鼠不在身上時點擊穿透。

![Ayayo 六視圖點陣](shot_sixview_pixel.png)

六視圖：正面 · 右45° · 右側 · 左45° · 左側 · 背面（由 `turnaround/` 點陣化）

## 直接玩（免開 Unity）

解壓／進入後執行：

```
Release/Ayayo/AyayoPet.exe
```

或：

```
DesktopPet/Build/AyayoPet.exe
```

圖示為火種點陣。存檔在：

`%USERPROFILE%\AppData\LocalLow\Faye\Ayayo\care.json`

## 操作

| 動作 | 效果 |
|---|---|
| 拖曳 | 改位置；放開後預設停止遊蕩 |
| 點一下 | 轉一圈 |
| 雙擊 | 打開房間（永劫焚獄） |
| 右鍵 | 系統選單（房間／養成／試煉／業火鐮／停止移動／開機啟動…） |
| 摸頭（頭上來回滑） | 閉眼、臉紅、愛心 |
| 中鍵 | 轉兩圈 |

預設 **停止移動**。要她自己走：右鍵 →「恢復遊蕩」或「漫步」。

## 模式

| 指令 | 說明 |
|---|---|
| `AyayoPet.exe` | 桌寵 |
| `AyayoPet.exe -room` | 房間／養成 |
| `AyayoPet.exe -game trial` | 龍鱗彈幕試煉 |
| `AyayoPet.exe -map` | 地圖／戰鬥探索 |

房間可餵食、洗澡、睡覺、安排行程、進入試煉與世界地圖戰鬥。

## 用 Unity 建置

1. Unity Hub → Add → `DesktopPet`（建議 **6000.6.10f1**）
2. 選單 **Ayayo → Build Windows**
3. 輸出：`DesktopPet/Build/AyayoPet.exe`（圖示：`Assets/Icons/flame.png` 火種點陣）

批次：

```bat
Unity.exe -batchmode -quit -projectPath DesktopPet -executeMethod BuildScript.Build -logFile build.log
```

> 透明視窗只在建置後的 exe 有效；編輯器 Play 是黑底預覽。

火種圖示重產：

```bat
python DesktopPet/Tools/make_ember_icon.py
```

## 目錄

```
Ayayo/
├── README.md                 ← 本說明
├── DesktopPet/               ← Unity 專案（主體）
│   ├── Assets/Scripts/       ← Boot / Pet / Room / Battle…
│   ├── Assets/Icons/         ← 火種圖示 ember_seed / flame
│   ├── Build/                ← 建置輸出 AyayoPet.exe
│   ├── Tools/                ← 素材腳本、rcedit、敵人匯入
│   └── py_pet/               ← Python 版桌寵（實驗／備援）
├── Release/Ayayo/            ← 整包可執行（建議散佈這個）
├── l2d/                      ← 原始 PSD 分層
├── moster/                   ← 敵人參考圖
└── turnaround/               ← 轉身參考圖
```

更細的腳本說明見 [`DesktopPet/README.md`](DesktopPet/README.md)。  
Python 桌寵見 [`DesktopPet/py_pet/README.md`](DesktopPet/py_pet/README.md)。

## 授權／作者

個人專案 · Faye（`faye910630`）
