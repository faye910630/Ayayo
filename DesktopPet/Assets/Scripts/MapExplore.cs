using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>房間同窗格子探險（不另開視窗）。</summary>
public class MapExplore
{
    const int Tile = MapDefs.Tile;
    const float StepCd = 0.14f;

    public bool Active { get; private set; }
    public Action OnExit;

    int canvasW, canvasH, zoom;
    int viewTw, viewTh;
    MapDefs.Def map;
    int px, py, camX, camY, steps;
    float stepT, logT;
    string log = "";
    readonly HashSet<string> used = new HashSet<string>();
    Texture2D texFloor, texWall, texLava, texCrystal, texPlayer, texEv;
    readonly Dictionary<MapDefs.Ev, Color> evCol = new Dictionary<MapDefs.Ev, Color>();
    readonly Dictionary<MapDefs.Ev, Texture2D> evIcon = new Dictionary<MapDefs.Ev, Texture2D>();
    TurnBattle.State battle;
    bool shopOpen;
    bool foePickOpen;
    List<WorldMap.FoeOption> foePickList;
    string pendingFoeKey;
    bool ready;

    public void Configure(int w, int h, int z)
    {
        canvasW = w; canvasH = h; zoom = z;
        viewTw = Mathf.Max(1, w / Tile);
        viewTh = Mathf.Max(1, h / Tile);
    }

    public void Begin(string id)
    {
        if (!ready) { BuildTextures(); ready = true; }
        used.Clear();
        steps = 0;
        shopOpen = false;
        foePickOpen = false;
        foePickList = null;
        pendingFoeKey = null;
        battle = null;
        string sid = string.IsNullOrEmpty(id) ? "capital" : id;
        LoadMap(sid, true);
        Care.Change(d => WorldMap.MarkVisited(d, sid));
        Active = true;
        Music.Play(false);
        Log("方向鍵移動。紅骷髏=選怪開戰  黃=出口  Esc 回房");
    }

    public void End(string say)
    {
        if (!Active) return;
        Active = false;
        battle = null;
        shopOpen = false;
        foePickOpen = false;
        foePickList = null;
        pendingFoeKey = null;
        Music.Play(false);
        if (!string.IsNullOrEmpty(say))
            Care.Change(d => d.say = say);
        OnExit?.Invoke();
    }

    public void Tick()
    {
        if (!Active) return;
        float dt = Time.deltaTime;
        stepT -= dt;
        logT -= dt;
        if (battle != null || shopOpen || foePickOpen) return;

        int dx = 0, dy = 0;
        if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) dx = -1;
        else if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) dx = 1;
        else if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) dy = -1;
        else if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) dy = 1;
        else if (stepT <= 0f)
        {
            if (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A)) dx = -1;
            else if (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D)) dx = 1;
            else if (Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.W)) dy = -1;
            else if (Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.S)) dy = 1;
        }
        if (dx == 0 && dy == 0) return;
        bool tap = Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.RightArrow)
            || Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.DownArrow)
            || Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.D)
            || Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.S);
        if (stepT > 0f && !tap) return;

        int nx = px + dx, ny = py + dy;
        if (MapDefs.Solid(map, nx, ny)) { Log("撞牆。"); return; }
        px = nx; py = ny;
        stepT = StepCd;
        steps++;
        CenterCam();
        TriggerHere();
    }

    public void DrawGui(float sw, float sh)
    {
        if (!Active) return;
        DemonUI.Init();
        DrawMapBody(sw, sh);
        DrawMapHud(sw, sh);
    }

    void DrawMapBody(float sw, float sh)
    {
        // 全螢幕深底（不再用熔岩填空白）
        var old = GUI.color;
        GUI.color = new Color(0.05f, 0.02f, 0.04f, 1f);
        GUI.DrawTexture(new Rect(0, 0, sw, sh), Texture2D.whiteTexture);
        GUI.color = old;

        LayoutMap(sw, sh, out float ox, out float oy, out float ts, out int visW, out int visH);

        // 地圖外框
        float framePad = 6f;
        DemonUI.Box(new Rect(ox - framePad, oy - framePad, visW * ts + framePad * 2, visH * ts + framePad * 2));

        for (int ty = 0; ty < visH; ty++)
            for (int tx = 0; tx < visW; tx++)
            {
                int mx = camX + tx, my = camY + ty;
                if (mx < 0 || my < 0 || mx >= map.w || my >= map.h) continue;
                var r = new Rect(ox + tx * ts, oy + ty * ts, ts, ts);
                bool wall = MapDefs.Solid(map, mx, my);
                if (wall)
                {
                    bool deep = MapDefs.Solid(map, mx - 1, my) && MapDefs.Solid(map, mx + 1, my)
                        && MapDefs.Solid(map, mx, my - 1) && MapDefs.Solid(map, mx, my + 1);
                    GUI.DrawTexture(r, deep ? texLava : texWall, ScaleMode.StretchToFill, false);
                }
                else
                {
                    GUI.DrawTexture(r, texFloor, ScaleMode.StretchToFill, false);
                    int h = (mx * 17 + my * 31 + map.id.GetHashCode()) & 31;
                    if (h == 3 || h == 19)
                        GUI.DrawTexture(r, texCrystal, ScaleMode.StretchToFill, true);
                }
                var ev = MapDefs.EventAt(map, mx, my);
                if (!wall && ev != MapDefs.Ev.None && ev != MapDefs.Ev.Start)
                {
                    bool spent = used.Contains(Key(mx, my));
                    var icon = evIcon.TryGetValue(ev, out var ic) ? ic : null;
                    float m = ts * 0.08f;
                    var ir = new Rect(r.x + m, r.y + m, ts - m * 2, ts - m * 2);
                    var og = GUI.color;
                    if (spent) GUI.color = new Color(1f, 1f, 1f, 0.35f);
                    else
                    {
                        float pulse = 0.88f + 0.12f * Mathf.Sin(Time.realtimeSinceStartup * 4f + mx + my);
                        GUI.color = new Color(1f, 1f, 1f, pulse);
                    }
                    if (icon != null)
                        GUI.DrawTexture(ir, icon, ScaleMode.StretchToFill, true);
                    else if (evCol.TryGetValue(ev, out var c))
                    {
                        GUI.color = new Color(c.r, c.g, c.b, spent ? 0.25f : 0.9f);
                        GUI.DrawTexture(ir, texEv, ScaleMode.StretchToFill, false);
                    }
                    GUI.color = og;
                }
            }

        // 玩家：整格點陣放大（整數倍）
        {
            float pw = ts;
            float sx = Mathf.Round(ox + (px - camX) * ts);
            float sy = Mathf.Round(oy + (py - camY) * ts);
            GUI.DrawTexture(new Rect(sx, sy, pw, pw), texPlayer, ScaleMode.StretchToFill, true);
        }
    }

    void DrawMapHud(float sw, float sh)
    {
        if (battle == null && !shopOpen && !foePickOpen)
        {
            float topW = Mathf.Min(420f, sw - 40f);
            DemonUI.Box(new Rect((sw - topW) * 0.5f, 8, topW, 42));
            DemonUI.Shadow(new Rect((sw - topW) * 0.5f + 14, 14, topW - 28, 16), $"{map.title}  {Care.DateText}", DemonUI.Meta);
            DemonUI.Shadow(new Rect((sw - topW) * 0.5f + 14, 30, topW - 28, 14),
                $"魔 {Care.D.energy:0}  幣{Care.D.gold}  藥{Care.D.potion} 礦{Care.D.ore}    Esc 回房", DemonUI.Meta);

            if (logT > 0 && !string.IsNullOrEmpty(log))
            {
                float lh = DemonUI.TextBlockHeight(log, DemonUI.Meta, sw - 80, 24, 60);
                float botW = Mathf.Min(520f, sw - 40f);
                DemonUI.Box(new Rect((sw - botW) * 0.5f, sh - lh - 28, botW, lh + 16));
                DemonUI.Shadow(new Rect((sw - botW) * 0.5f + 14, sh - lh - 20, botW - 28, lh), log, DemonUI.Meta);
            }
            else
            {
                float botW = Mathf.Min(480f, sw - 40f);
                DemonUI.Shadow(new Rect((sw - botW) * 0.5f, sh - 28, botW, 20),
                    "紅骷髏選怪開戰　黃=出口　Esc 回房", DemonUI.Meta);
            }
            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
                End("探險中途折返。");
        }

        if (foePickOpen) DrawFoePick(sw, sh);
        if (shopOpen) DrawShop(sw, sh);
        if (battle != null) DrawBattle(sw, sh);
    }

    void BuildTextures()
    {
        evCol[MapDefs.Ev.ExitRoom] = new Color(1f, 0.85f, 0.35f);
        evCol[MapDefs.Ev.Battle] = new Color(0.95f, 0.25f, 0.2f);
        evCol[MapDefs.Ev.Shop] = new Color(0.35f, 0.85f, 0.95f);
        evCol[MapDefs.Ev.Warp1] = new Color(1f, 0.55f, 0.2f);
        evCol[MapDefs.Ev.Warp2] = new Color(0.7f, 0.45f, 0.95f);
        evCol[MapDefs.Ev.Warp3] = new Color(0.35f, 0.9f, 0.5f);
        evCol[MapDefs.Ev.OreNode] = new Color(0.95f, 0.55f, 0.25f);
        evCol[MapDefs.Ev.BookNode] = new Color(0.8f, 0.7f, 1f);

        // 地板：高對比棋盤＋黑框，放大後仍清楚
        texFloor = Pix.Canvas(Tile, Tile, set =>
        {
            var a = Pix.Hex("#2a141c"); var b = Pix.Hex("#3a1c28");
            var line = Pix.Hex("#100608"); var spark = Pix.Hex("#7a3040");
            for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                {
                    var c = (((x >> 2) + (y >> 2)) & 1) == 0 ? a : b;
                    if (x == 0 || y == 0 || x == Tile - 1 || y == Tile - 1) c = line;
                    else if (((x * 13 + y * 7) & 63) == 0) c = spark;
                    set(x, y, c);
                }
        });
        // 牆：粗黑框＋亮邊，跟地板一眼可分
        texWall = Pix.Canvas(Tile, Tile, set =>
        {
            var fill = Pix.Hex("#0c060a"); var brick = Pix.Hex("#1c0c14");
            var edge = Pix.Hex("#000000"); var hi = Pix.Hex("#c86850"); var mid = Pix.Hex("#6a3040");
            for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                {
                    var c = ((y / 4) & 1) == 0
                        ? (((x / 5) & 1) == 0 ? fill : brick)
                        : (((x + 2) / 5 & 1) == 0 ? brick : fill);
                    if (x == 0 || y == 0 || x == Tile - 1 || y == Tile - 1) c = edge;
                    else if (x == 1 || y == 1) c = hi;
                    else if (x == Tile - 2 || y == Tile - 2) c = mid;
                    set(x, y, c);
                }
        });
        texLava = Pix.Canvas(Tile, Tile, set =>
        {
            var deep = Pix.Hex("#2a0800"); var mid = Pix.Hex("#e04010"); var hot = Pix.Hex("#ffe060"); var edge = Pix.Hex("#000000");
            for (int y = 0; y < Tile; y++)
                for (int x = 0; x < Tile; x++)
                {
                    int band = (x + y * 2) % 7;
                    var c = band < 2 ? deep : band < 5 ? mid : hot;
                    if (x == 0 || y == 0 || x == Tile - 1 || y == Tile - 1) c = edge;
                    set(x, y, c);
                }
        });
        // 火把／結晶裝飾（透明底＋黑描邊）
        texCrystal = Pix.Pattern(new[]
        {
            "................",
            ".......kk.......",
            "......kYYk......",
            "......kOOk......",
            ".....kOOOOk.....",
            ".....kORROk.....",
            "......kRRk......",
            "......kbbk......",
            ".......kk.......",
            ".......bb.......",
            "......bbbb......",
            "......bkkb......",
            ".......kk.......",
            "................",
            "................",
            "................",
        }, new Dictionary<char, Color32>
        {
            { 'k', Pix.Hex("#000000") }, { 'Y', Pix.Hex("#fff0a0") }, { 'O', Pix.Hex("#ffb030") },
            { 'R', Pix.Hex("#e8481a") }, { 'b', Pix.Hex("#4a2830") },
        });

        texPlayer = Resources.Load<Texture2D>("Ayayo/map/player_x3");
        if (texPlayer != null) texPlayer.filterMode = FilterMode.Point;
        else texPlayer = BattleArt.MapPlayer();

        texEv = Texture2D.whiteTexture;
        BuildEventIcons();
    }

    void BuildEventIcons()
    {
        // 出口：黃門
        evIcon[MapDefs.Ev.ExitRoom] = Pix.Pattern(new[]
        {
            "................",
            "...kkkkkkkkkk...",
            "...kYYYYYYYYk...",
            "...kYOOOOOOYk...",
            "...kYOOOOOOYk...",
            "...kYOOOOOOYk...",
            "...kYOOOOYkYk...",
            "...kYOOOOYkYk...",
            "...kYOOOOOOYk...",
            "...kYOOOOOOYk...",
            "...kYOOOOOOYk...",
            "...kYYYYYYYYk...",
            "...kkkkkkkkkk...",
            "................",
            "................",
            "................",
        }, new Dictionary<char, Color32>
        {
            { 'k', Pix.Hex("#000000") }, { 'Y', Pix.Hex("#ffe060") }, { 'O', Pix.Hex("#d4a020") },
        });
        // 戰鬥：紅骷髏感
        evIcon[MapDefs.Ev.Battle] = Pix.Pattern(new[]
        {
            "................",
            ".....kkkkkk.....",
            "....kRRRRRRk....",
            "...kRRwRRwRRk...",
            "...kRRkkkkRRk...",
            "...kRRRRRRRRk...",
            "....kRRkkRRk....",
            "....kRRRRRRk....",
            ".....kkRRkk.....",
            "......kRRk......",
            ".....kRRRRk.....",
            "....kRRkRRk.....",
            "....kkkkkkkk....",
            "................",
            "................",
            "................",
        }, new Dictionary<char, Color32>
        {
            { 'k', Pix.Hex("#000000") }, { 'R', Pix.Hex("#e03028") }, { 'w', Pix.Hex("#fff0e0") },
        });
        // 商店：青袋
        evIcon[MapDefs.Ev.Shop] = Pix.Pattern(new[]
        {
            "................",
            "......kkkk......",
            ".....kCCCCk.....",
            "....kCCkkCCk....",
            "...kCCCCCCCCCk..",
            "...kCCyyyyCCk...",
            "...kCyYkkYyCk...",
            "...kCyyyyyyCk...",
            "...kCCyyyyCCk...",
            "...kCCCCCCCCCk..",
            "....kCCCCCCk....",
            ".....kkkkkk.....",
            "................",
            "................",
            "................",
            "................",
        }, new Dictionary<char, Color32>
        {
            { 'k', Pix.Hex("#000000") }, { 'C', Pix.Hex("#40c8e0") }, { 'y', Pix.Hex("#ffe060") }, { 'Y', Pix.Hex("#fff0a0") },
        });
        // 傳送門
        Texture2D Warp(string a, string b) => Pix.Pattern(new[]
        {
            "................",
            ".....kkkkkk.....",
            "....k......k....",
            "...k..aaaa..k...",
            "...k.aAAAAa.k...",
            "..k.aAAbbAAa.k..",
            "..k.aAb..bAa.k..",
            "..k.aAb..bAa.k..",
            "..k.aAAbbAAa.k..",
            "...k.aAAAAa.k...",
            "...k..aaaa..k...",
            "....k......k....",
            ".....kkkkkk.....",
            "................",
            "................",
            "................",
        }, new Dictionary<char, Color32>
        {
            { 'k', Pix.Hex("#000000") }, { 'a', Pix.Hex(a) }, { 'A', Pix.Hex(b) }, { 'b', Pix.Hex("#fff8d0") },
        });
        evIcon[MapDefs.Ev.Warp1] = Warp("#e05018", "#ff9030");
        evIcon[MapDefs.Ev.Warp2] = Warp("#7040c0", "#b080ff");
        evIcon[MapDefs.Ev.Warp3] = Warp("#208050", "#50e090");
        // 礦
        evIcon[MapDefs.Ev.OreNode] = Pix.Pattern(new[]
        {
            "................",
            "................",
            "......kkkk......",
            ".....kOOOOk.....",
            "....kOYkkYOk....",
            "...kOOYOOYOOk...",
            "...kOOOOOOOOk...",
            "...kOYOOOOYOk...",
            "....kOOOOOOk....",
            ".....kOOOOk.....",
            "......kkkk......",
            "................",
            "................",
            "................",
            "................",
            "................",
        }, new Dictionary<char, Color32>
        {
            { 'k', Pix.Hex("#000000") }, { 'O', Pix.Hex("#e07030") }, { 'Y', Pix.Hex("#ffe080") },
        });
        // 書
        evIcon[MapDefs.Ev.BookNode] = Pix.Pattern(new[]
        {
            "................",
            "...kkkkkkkkkk...",
            "...kPPPPPPPPk...",
            "...kPkkkkkkPk...",
            "...kPkYYYYkPk...",
            "...kPkYkkYkPk...",
            "...kPkYYYYYPk...",
            "...kPkkkkkkPk...",
            "...kPPPPPPPPk...",
            "...kP......Pk...",
            "...kPPPPPPPPk...",
            "...kkkkkkkkkk...",
            "................",
            "................",
            "................",
            "................",
        }, new Dictionary<char, Color32>
        {
            { 'k', Pix.Hex("#000000") }, { 'P', Pix.Hex("#a090e0") }, { 'Y', Pix.Hex("#ffe080") },
        });
    }

    void LoadMap(string id, bool toStart)
    {
        map = MapDefs.Get(id);
        if (toStart) { px = map.startX; py = map.startY; }
        battle = null; shopOpen = false; foePickOpen = false; foePickList = null; pendingFoeKey = null;
        CenterCam();
        Log($"進入[{map.title}]");
    }

    void DoWarp(string dest)
    {
        if (string.IsNullOrEmpty(dest)) { Log("傳送門沒有反應。"); return; }
        LoadMap(dest, true);
        Care.Change(d => WorldMap.MarkVisited(d, dest));
        Log($"傳送到[{map.title}]");
    }

    void CenterCam()
    {
        float sw = canvasW * zoom, sh = canvasH * zoom;
        LayoutMap(sw, sh, out _, out _, out _, out _, out _);
    }

    void Log(string s) { log = UiText.Clean(s); logT = 4f; }
    string Key(int x, int y) => map.id + ":" + x + ":" + y;

    /// <summary>置中地圖面板：回傳 origin、tile 螢幕尺寸、可見格數。</summary>
    void LayoutMap(float sw, float sh, out float ox, out float oy, out float ts, out int visW, out int visH)
    {
        float padTop = 56f, padBot = 56f, padSide = 24f;
        float areaW = sw - padSide * 2, areaH = sh - padTop - padBot;
        // 整數倍放大 16px 點陣（最少 ×2）
        float fit = Mathf.Min(areaW / map.w, areaH / map.h);
        int scale = Mathf.Max(2, Mathf.FloorToInt(fit / Tile));
        // 若 ×N 放不下整圖，改較小整數倍；再不行就用可視窗捲動
        while (scale > 2 && map.w * Tile * scale > areaW + 0.5f) scale--;
        while (scale > 2 && map.h * Tile * scale > areaH + 0.5f) scale--;
        ts = Tile * scale;
        float mapW = map.w * ts, mapH = map.h * ts;
        if (mapW <= areaW + 0.5f && mapH <= areaH + 0.5f)
        {
            ox = Mathf.Round((sw - mapW) * 0.5f);
            oy = Mathf.Round(padTop + (areaH - mapH) * 0.5f);
            visW = map.w;
            visH = map.h;
            camX = 0; camY = 0;
        }
        else
        {
            // 放大一點看清楚，周圍可捲
            scale = Mathf.Max(2, Mathf.FloorToInt(Mathf.Min(areaW / 12f, areaH / 10f) / Tile));
            ts = Tile * Mathf.Max(2, scale);
            visW = Mathf.Max(1, Mathf.FloorToInt(areaW / ts));
            visH = Mathf.Max(1, Mathf.FloorToInt(areaH / ts));
            mapW = visW * ts; mapH = visH * ts;
            ox = Mathf.Round((sw - mapW) * 0.5f);
            oy = Mathf.Round(padTop + (areaH - mapH) * 0.5f);
            camX = Mathf.Clamp(px - visW / 2, 0, Mathf.Max(0, map.w - visW));
            camY = Mathf.Clamp(py - visH / 2, 0, Mathf.Max(0, map.h - visH));
        }
    }

    void TriggerHere()
    {
        var ev = MapDefs.EventAt(map, px, py);
        string k = Key(px, py);
        switch (ev)
        {
            case MapDefs.Ev.ExitRoom:
                End($"從[{map.title}]回來了。");
                break;
            case MapDefs.Ev.Battle:
                if (used.Contains(k)) { Log("這裡的敵人已清除。踩別的紅骷髏或重進地圖。"); break; }
                OpenFoePick(k);
                break;
            case MapDefs.Ev.Shop:
                shopOpen = true; Log("黑市攤位。"); break;
            case MapDefs.Ev.Warp1:
                DoWarp(map.warp1); break;
            case MapDefs.Ev.Warp2:
                DoWarp(map.warp2); break;
            case MapDefs.Ev.Warp3:
                DoWarp(map.warp3); break;
            case MapDefs.Ev.OreNode:
                if (used.Contains(k)) { Log("礦脈空了。"); break; }
                used.Add(k);
                Care.Change(d =>
                {
                    d.ore++;
                    d.energy = Mathf.Max(0, d.energy - 3);
                    var q = QuestBoard.Notify(d, QuestBoard.Cond.GainOre, 1);
                    log = "敲下一塊業火礦。";
                    if (!string.IsNullOrEmpty(q)) log += "\n" + q;
                    d.say = log;
                });
                Log(Care.D.say);
                break;
            case MapDefs.Ev.BookNode:
                if (used.Contains(k)) { Log("這本看過了。"); break; }
                used.Add(k);
                Care.Change(d =>
                {
                    d.intellect += 2;
                    if (UnityEngine.Random.value < 0.35f) d.potion++;
                    d.energy = Mathf.Max(0, d.energy - 2);
                    log = UnityEngine.Random.value < 0.35f ? "禁書邊注裡掉出傷藥。" : "讀完一頁, 智略微升。";
                    d.say = log;
                });
                Log(Care.D.say);
                break;
            default:
                // 已取消走路隨機伏擊：只在紅骷髏格選怪開戰
                break;
        }
    }

    void OpenFoePick(string tileKey)
    {
        if (Care.D.energy < 6) { Log("魔力太低, 先回魔再戰。"); return; }
        foePickList = WorldMap.Roster(map.battleSite);
        if (foePickList == null || foePickList.Count == 0)
        {
            Log("此地沒有可戰之敵。");
            return;
        }
        pendingFoeKey = tileKey;
        foePickOpen = true;
        Log("選擇要挑戰的敵人。");
    }

    void StartBattle(string foeId)
    {
        if (Care.D.energy < 6) { Log("魔力太低, 強敵放過你。"); return; }
        BeginBattleNow(foeId);
    }

    void BeginBattleNow(string foeId)
    {
        Care.Change(d => d.energy = Mathf.Max(0, d.energy - 4));
        battle = TurnBattle.Start(map.battleSite, foeId);
        Music.Play(true);
        Log(battle.log);
    }

    void DrawFoePick(float sw, float sh)
    {
        var old = GUI.color;
        GUI.color = new Color(0, 0, 0, 0.5f);
        GUI.DrawTexture(new Rect(0, 0, sw, sh), Texture2D.whiteTexture);
        GUI.color = old;

        var roster = foePickList ?? WorldMap.Roster(map.battleSite);
        int n = Mathf.Max(1, roster.Count);
        float rowH = 44f;
        float panelH = Mathf.Min(sh - 48f, 72f + n * (rowH + 6f) + 56f);
        var p = new Rect(sw / 2 - 230, Mathf.Max(24f, (sh - panelH) * 0.5f), 460, panelH);
        DemonUI.Box(p);
        DemonUI.Glow(new Rect(p.x + 16, p.y + 10, 260, 24), "選擇敵人", DemonUI.BarLabel, new Color(0.35f, 0f, 0.03f, 0.9f));
        if (DemonUI.Btn(new Rect(p.x + p.width - 70, p.y + 10, 54, 28), "關"))
        {
            foePickOpen = false;
            pendingFoeKey = null;
            Event.current?.Use();
        }
        DemonUI.Shadow(new Rect(p.x + 16, p.y + 40, p.width - 32, 18),
            $"[{map.title}] 點名開戰（精英較強，仍可挑戰）", DemonUI.Meta);

        float y = p.y + 66f;
        float maxY = p.yMax - 40f;
        for (int i = 0; i < roster.Count; i++)
        {
            if (y + rowH > maxY) break;
            var opt = roster[i];
            var r = new Rect(p.x + 16, y, p.width - 32, rowH);
            if (DemonUI.Item(r, ""))
                ConfirmFoe(opt.id);
            string tag = opt.elite ? "精英" : "可戰";
            DemonUI.Shadow(new Rect(r.x + 14, r.y + 12, 220, 20), opt.name, DemonUI.Line);
            DemonUI.Shadow(new Rect(r.xMax - 120, r.y + 12, 100, 20), tag, DemonUI.Meta);
            y += rowH + 6f;
        }
        DemonUI.Shadow(new Rect(p.x + 16, p.yMax - 28, p.width - 32, 20), "Esc 關閉選單。", DemonUI.Meta);
        if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
        {
            foePickOpen = false;
            pendingFoeKey = null;
            Event.current.Use();
        }
    }

    void ConfirmFoe(string foeId)
    {
        if (string.IsNullOrEmpty(foeId)) return;
        if (!string.IsNullOrEmpty(pendingFoeKey))
            used.Add(pendingFoeKey);
        foePickOpen = false;
        pendingFoeKey = null;
        foePickList = null;
        StartBattle(foeId);
    }

    void DrawShop(float sw, float sh)
    {
        var old = GUI.color;
        GUI.color = new Color(0, 0, 0, 0.5f);
        GUI.DrawTexture(new Rect(0, 0, sw, sh), Texture2D.whiteTexture);
        GUI.color = old;
        var p = new Rect(sw / 2 - 210, 40, 420, 340);
        DemonUI.Box(p);
        DemonUI.Glow(new Rect(p.x + 16, p.y + 10, 220, 24), "黑市攤", DemonUI.BarLabel, new Color(0.35f, 0f, 0.03f, 0.9f));
        if (DemonUI.Btn(new Rect(p.x + p.width - 70, p.y + 10, 54, 28), "關")) shopOpen = false;
        DemonUI.Shadow(new Rect(p.x + 16, p.y + 42, 380, 18),
            $"幣{Care.D.gold}  藥{Care.D.potion}  符{Care.D.ward}  礦{Care.D.ore}", DemonUI.Meta);
        float y = p.y + 72, rowH = 48f;
        DrawShopRow(p.x + 16, y, p.width - 32, rowH, "買傷藥", "25 魔幣  戰鬥回血", () => ShopBuy("potion", 25, "傷藥"));
        DrawShopRow(p.x + 16, y += rowH + 8, p.width - 32, rowH, "買護符", "40 魔幣  擋重擊", () => ShopBuy("ward", 40, "護符"));
        DrawShopRow(p.x + 16, y += rowH + 8, p.width - 32, rowH, "賣業火礦", "+20 魔幣 / 塊", () =>
        {
            Care.Change(d =>
            {
                if (d.ore <= 0) { log = "沒礦可賣。"; return; }
                d.ore--; d.gold += 20; log = "賣掉礦 +20。"; d.say = log;
            });
            Log(log);
        });
        DemonUI.Shadow(new Rect(p.x + 16, y + rowH + 16, p.width - 32, 40),
            string.IsNullOrEmpty(log) ? "點列購買。Esc 關閉攤位。" : log, DemonUI.Meta);
        if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
        { shopOpen = false; Event.current.Use(); }
    }

    void DrawShopRow(float x, float y, float w, float h, string title, string hint, Action buy)
    {
        var r = new Rect(x, y, w, h);
        if (DemonUI.Item(r, "") && buy != null) buy();
        DemonUI.Shadow(new Rect(r.x + 14, r.y + 8, 160, 18), title, DemonUI.Line);
        DemonUI.Shadow(new Rect(r.x + 160, r.y + 10, r.width - 180, 18), hint, DemonUI.Meta);
        DemonUI.Shadow(new Rect(r.xMax - 70, r.y + 14, 56, 18), "買", DemonUI.Meta);
    }

    void ShopBuy(string item, int price, string label)
    {
        Care.Change(d =>
        {
            if (d.gold < price) { log = "魔幣不夠。"; d.say = log; return; }
            d.gold -= price;
            if (item == "potion") d.potion++;
            else if (item == "ward") d.ward++;
            var q = QuestBoard.Notify(d, QuestBoard.Cond.SpendGold, price);
            log = $"買下{label}。-{price}幣。";
            if (!string.IsNullOrEmpty(q)) log += "\n" + q;
            d.say = log;
        });
        Log(log);
    }

    void DrawBattle(float sw, float sh)
    {
        var cmd = BattleView.Draw(battle, sw, sh);
        switch (cmd)
        {
            case BattleView.Cmd.Attack: BattleAct(TurnBattle.Act.Attack); break;
            case BattleView.Cmd.Guard: BattleAct(TurnBattle.Act.Guard); break;
            case BattleView.Cmd.Bolt: BattleAct(TurnBattle.Act.Bolt); break;
            case BattleView.Cmd.Potion: BattleAct(TurnBattle.Act.Potion); break;
            case BattleView.Cmd.End:
                Log(battle.won ? "勝利。" : "敗北...");
                battle = null;
                Music.Play(false);
                break;
        }
    }

    void BattleAct(TurnBattle.Act act)
    {
        if (battle == null || battle.over) return;
        Care.Change(d => TurnBattle.Step(battle, act, d));
        Log(battle.log);
    }
}
