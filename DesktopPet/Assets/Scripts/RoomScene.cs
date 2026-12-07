using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ayayo 的房間「永劫焚獄」。
/// 版面（由上而下）：頂列狀態 → 左欄選單／右欄角色＋輸入 → 底列對話。
/// 畫布 420×360 點陣格，2 倍顯示（840×720）。左欄疏朗、底對話獨立。
/// </summary>
public class RoomScene : MonoBehaviour
{
    const int W = 420, H = 360, Zoom = 2, FloorY = 292;
    // 床在 BedX..BedX+160；人要站在床右外側，避免床層與身體交疊像破圖
    const int HerX = 348;
    static float FeetY => H - FloorY - PetRig.FeetPad;
    PetRig rig;
    Transform her;
    float t, reloadT, sayT;
    string line = "", shown = "", input = "";
    SpriteRenderer dim, zzz;
    SpriteRenderer[] flames;
    Sprite[] flameFrames;
    Sprite ember, cake, bubble, heart;
    float emberT;
    readonly List<(SpriteRenderer sr, Vector2 v, float life)> fx = new List<(SpriteRenderer, Vector2, float)>();
    Vector2 mouse;   // 畫布座標（左上原點）
    readonly PatDetector pat = new PatDetector();
    float patT, patSaveT;
    SpriteRenderer spearSr;
    // 火焰魔王床（Tools/make_bed.py 產生，160×84，左上角放在 BedX, BedY）
    const int BedX = 140, BedY = 180;
    FlameBed fbed;
    enum UiPanel { None, Schedule, Ending, Quest, Explore, Bag, More }
    UiPanel panel = UiPanel.None;
    TurnBattle.State battle;
    string exploreSite;
    readonly MapExplore mapEx = new MapExplore();
    public static string PendingMapId;   // Boot -map 時改為同窗進入

    void Start()
    {
        BattleArt.ClearCache();
        AppWindow.Setup(W, H, Zoom, Launcher.RoomTitle, this);
        mapEx.Configure(W, H, Zoom);
        mapEx.OnExit = () =>
        {
            SetWorldVisible(true);
            if (!string.IsNullOrEmpty(Care.D.say)) Say(Care.D.say);
            Music.Play(false);
        };
        Boot.MakeCamera(W, H, new Vector2(W / 2f, H / 2f), Color.black);
        // 背景：Resources/Ayayo/room/bg.png（由參考圖點陣化，Tools/pixel_bg.py）；沒有就用程式畫的王座廳
        var bgTex = Resources.Load<Texture2D>("Ayayo/room/bg");
        // 舊 bg 若尺寸不符新畫布，改用程式繪製以免留白／裁切
        bool useBg = bgTex != null && bgTex.width == W && bgTex.height == H;
        bool painted = !useBg;
        if (useBg) bgTex.filterMode = FilterMode.Point;
        Pix.Make("Room", Pix.Sprite(useBg ? bgTex : DrawRoom(), Vector2.zero), 0);

        her = new GameObject("Ayayo").transform;
        rig = her.gameObject.AddComponent<PetRig>();
        // 身體層 10+；長槍要在床火之上、身體之下，且中心偏左，避免斜槍被身體切成兩截
        foreach (var sr in her.GetComponentsInChildren<SpriteRenderer>()) sr.sortingOrder += 10;
        rig.View = "front";
        rig.Body = "body_idle";
        her.position = new Vector3(HerX, FeetY, 0);
        spearSr = Pix.Make("Spear", Pix.Load("Ayayo/spear/spear_45", new Vector2(0.5f, 0.5f)), 9);
        PlaceSpear();

        fbed = new FlameBed(5, 35);   // 火在夜色上面，睡覺時火還是亮的
        fbed.SetTopLeft(BedX, BedY, H);
        fbed.Show(Care.D.sleeping);   // 醒著不擺床，沉眠才出現

        flameFrames = FlameFrames();
        flames = painted ? new[] { Pix.Make("Flame", flameFrames[0], 5), Pix.Make("Flame", flameFrames[1], 5) } : new SpriteRenderer[0];
        if (painted)
        {
            flames[0].transform.position = new Vector3(100, H - 160, 0);
            flames[1].transform.position = new Vector3(260, H - 160, 0);
        }
        ember = Pix.Sprite(Pix.Canvas(1, 1, s => s(0, 0, Pix.Hex("#ffb030"))), new Vector2(0.5f, 0.5f));
        dim = Pix.Make("Night", Pix.Sprite(Pix.Canvas(1, 1, s => s(0, 0, Pix.C(10, 8, 30))), Vector2.zero), 30);
        dim.transform.localScale = new Vector3(W, H, 1);
        zzz = Pix.Make("Zzz", Pix.Sprite(Pix.Zzz(), new Vector2(0.5f, 0.5f)), 40);
        cake = Pix.Load("Ayayo/items/cookie", new Vector2(0.5f, 0f)) ?? Pix.Sprite(Pix.Cake(), new Vector2(0.5f, 0f));   // 祭品：薑餅人餅乾
        bubble = Pix.Sprite(Pix.Bubble(), new Vector2(0.5f, 0.5f));
        heart = Pix.Sprite(Pix.Heart(), new Vector2(0.5f, 0.5f));
        Say(Care.D.sleeping ? Lines.Mutter(Care.D) : Lines.Greet());
        // 延一幀再播，確保 Camera／AudioListener 就緒
        StartCoroutine(StartBgm());
        if (!string.IsNullOrEmpty(PendingMapId))
        {
            string id = PendingMapId;
            PendingMapId = null;
            StartCoroutine(EnterMapNextFrame(id));
        }
    }

    System.Collections.IEnumerator EnterMapNextFrame(string id)
    {
        yield return null;
        BeginExplore(id, MapDefs.Get(id).title);
    }

    void SetWorldVisible(bool on)
    {
        if (her) her.gameObject.SetActive(on);
        if (spearSr) spearSr.gameObject.SetActive(on && Care.D.spear);
        if (dim) dim.enabled = on;
        if (zzz) zzz.enabled = on && Care.D.sleeping;
        if (fbed != null) fbed.Show(on && Care.D.sleeping);
        if (flames != null) foreach (var f in flames) if (f) f.enabled = on;
    }

    System.Collections.IEnumerator StartBgm()
    {
        yield return null;
        Music.Play(false);
        Music.Refresh();
    }

    void Say(string s)
    {
        if (string.IsNullOrEmpty(s)) return;
        line = Lines.BubbleText(s); shown = ""; sayT = 0;
    }

    /// <summary>正面背槍：與桌寵相同錨點，但再往左偏，斜槍不要從身體正中穿過。</summary>
    void PlaceSpear()
    {
        // Pet：P.x-4、P.y-58（螢幕 Y 向下）；房間世界 Y 向上 → feetY+58
        spearSr.sortingOrder = 9;   // 床火(5)之上、身體(11)之下
        spearSr.flipX = false;
        spearSr.transform.position = new Vector3(HerX - 20, FeetY + 58, 0);
    }

    void Update()
    {
        if (mapEx.Active)
        {
            mapEx.Tick();
            return;
        }
        float dt = Time.deltaTime;
        t += dt; reloadT += dt; sayT += dt;
        if (reloadT > 1f)
        {
            reloadT = 0;
            if (Care.ChangedOnDisk()) { Care.Load(); Music.Refresh(); if (!string.IsNullOrEmpty(Care.D.say) && Lines.BubbleText(Care.D.say) != line) Say(Care.D.say); }
        }
        shown = line.Substring(0, Mathf.Min(line.Length, (int)(sayT * 18)));   // 逐字打出

        bool sleeping = Care.D.sleeping;
        dim.color = new Color(1, 1, 1, sleeping ? 0.55f : 0f);
        zzz.enabled = sleeping;
        // 睡覺：躺到床上（整隻轉 90°，點陣不會糊），被子蓋過身體
        bool inBed = sleeping && fbed.Loaded;
        // 睡覺：參考朵莉姆，側躺在火焰床上、頭枕紅枕頭，被子從脖子蓋到床尾，只露出頭
        rig.Hidden = inBed;
        if (fbed.Loaded)
        {
            fbed.Show(sleeping);       // 只在睡覺時出現
            if (sleeping)
            {
                fbed.SetLying(true, 4);
                fbed.Tick(t);
                fbed.SetFireOrder(35); // 火蓋過夜色 dim(30)
            }
        }
        if (inBed) zzz.transform.position = new Vector3(BedX + FlameBed.HeadX + 10, H - (BedY + FlameBed.HeadY) + Mathf.Round(Mathf.Sin(t * 2) * 2), 0);
        else zzz.transform.position = new Vector3(HerX + 26, FeetY + 112 + Mathf.Round(Mathf.Sin(t * 2) * 2), 0);
        her.position = new Vector3(HerX, FeetY, 0);
        her.rotation = Quaternion.identity;
        // 她保持正面站著不動，只會眨眼（睡覺時閉眼）
        rig.View = "front"; rig.Body = "body_idle";
        rig.Head = Vector2Int.zero; rig.Iris = Vector2Int.zero;
        rig.ForceClosed = sleeping;
        spearSr.enabled = Care.D.spear && spearSr.sprite != null && !inBed;
        if (spearSr.enabled) PlaceSpear();

        // 摸頭：滑鼠在她頭上來回移動
        int hx = Mathf.FloorToInt(mouse.x - (HerX - 60)), hy = Mathf.FloorToInt(mouse.y - (FloorY + PetRig.FeetPad - 120));
        bool onHead = !sleeping && rig.HitTest(hx, hy) && hy < 50 && hx > 30 && hx < 90;
        if (pat.Rub(mouse * Zoom, onHead, dt))
        {
            patT = 0.9f;
            Spawn(heart, new Vector2(HerX + Random.Range(-16, 16), FloorY - 110), new Vector2(0, -22), 1f);
            if (Time.time > patSaveT)
            {
                patSaveT = Time.time + 1.5f;
                Say(Lines.Pat());
                Care.Change(d => d.mood += 2);
            }
        }
        if (patT > 0)
        {
            patT -= dt;
            rig.ForceClosed = true;
            rig.Blush = true;
            rig.Head = new Vector2Int(mouse.x > HerX ? 1 : -1, 1);
        }
        else rig.Blush = false;

        // 火焰、火星
        for (int i = 0; i < flames.Length; i++) flames[i].sprite = flameFrames[((int)(t * 8) + i) % 3];
        emberT -= dt;
        if (emberT <= 0)
        {
            emberT = Random.Range(0.05f, 0.18f);
            Spawn(ember, new Vector2(Random.Range(0f, W), Random.Range(FloorY - 50f, H)), new Vector2(Random.Range(-6f, 6f), -Random.Range(18f, 40f)), Random.Range(2.5f, 5f));
        }
        for (int i = fx.Count - 1; i >= 0; i--)
        {
            var (sr, v, life) = fx[i];
            life -= dt;
            sr.transform.position += (Vector3)(v * dt);
            if (life <= 0) { Destroy(sr.gameObject); fx.RemoveAt(i); }
            else fx[i] = (sr, v, life);
        }
    }

    void Spawn(Sprite s, Vector2 pos, Vector2 v, float life)
    {
        var sr = Pix.Make("fx", s, 45);
        sr.transform.position = new Vector3(pos.x, H - pos.y, 0);
        fx.Add((sr, new Vector2(v.x, -v.y), life));
    }

    void Feed() { Say(Care.Feed()); Spawn(cake, new Vector2(HerX + 22, FloorY - 60), new Vector2(0, -6), 1.6f); }
    void Bath()
    {
        Say(Care.Bath());
        for (int i = 0; i < 12; i++) Spawn(bubble, new Vector2(HerX + Random.Range(-30, 30), FloorY - Random.Range(10, 100)), new Vector2(Random.Range(-8, 8), -Random.Range(15, 40)), Random.Range(1f, 2.2f));
    }
    void Play() { Say(Care.Play()); Spawn(heart, new Vector2(HerX, FloorY - 122), new Vector2(0, -20), 1.2f); }

    void ToggleMusic()
    {
        Care.Change(d => d.music = !d.music);
        Music.Refresh();
        Say(Care.D.music ? Lines.Pick("這是本王的主題曲。好好聽著。", "業火的旋律，響起吧。") : Lines.Pick("……安靜也不錯。", "好，先停下來。"));
    }

    void ToggleAutostart()
    {
        bool on = !(Care.D.autostart || AutoStart.IsEnabled);
        if (AutoStart.Set(on))
        {
            Care.Change(d => d.autostart = on);
            Say(on
                ? Lines.Pick("開機啟動已開啟。登入就會召喚本王。", "很好。凡人一開機就要侍奉。")
                : Lines.Pick("開機啟動已關閉。……本王才沒有失落。", "哼，隨便你。本王自己會降臨。"));
        }
        else Say("……啟動設定失敗。檢查資料夾權限。");
    }

    /// <summary>輸入框說的話：有關鍵字就照做，不然回一句。</summary>
    void Talk(string msg)
    {
        msg = msg.Trim();
        if (msg.Length == 0) return;
        if (Care.D.sleeping && !msg.Contains("起")) { Say(Lines.Mutter(Care.D)); return; }
        if (msg.Contains("吃") || msg.Contains("餓") || msg.Contains("祭品")) Feed();
        else if (msg.Contains("洗") || msg.Contains("澡")) Bath();
        else if (msg.Contains("睡") || msg.Contains("晚安")) { if (!Care.D.sleeping) RequestSleep(); }
        else if (msg.Contains("起")) { if (Care.D.sleeping) Say(Care.ToggleSleep()); else Say(Lines.Pick("……早就醒了。", "本王一直醒著。")); }
        else if (msg.Contains("遊戲") || msg.Contains("試煉")) { Say(Lines.Pick("……來吧，凡人。", "去龍鱗試煉證明你自己。")); Launcher.Trial(); }
        else if (msg.Contains("行程") || msg.Contains("養成") || msg.Contains("本週") || msg.Contains("安排"))
        { panel = UiPanel.Schedule; battle = null; Say("打開本週安排。先排七天, 再執行今日。"); }
        else if (msg.Contains("委託") || msg.Contains("任務")) { panel = UiPanel.Quest; battle = null; Care.Change(d => QuestBoard.EnsureBoard(d)); Say("委託板。接一單，給本王結果。"); }
        else if (msg.Contains("探險") || msg.Contains("鍛造") || msg.Contains("黑市") || msg.Contains("禁書")) { panel = UiPanel.Explore; battle = null; exploreSite = null; Say("三處危險地。選一個，別拖屍回來。"); }
        else if (msg.Contains("背包") || msg.Contains("道具")) { panel = UiPanel.Bag; battle = null; Say("打開背包。……少得可憐。"); }
        else if (msg.Contains("評價") || msg.Contains("稱號")) { var t = Ending.Evaluate(); Say($"[評價] {t.name}\n{t.blurb}"); }
        else if (msg.Contains("玩")) Play();
        else if (msg.Contains("音樂") && (msg.Contains("關") || msg.Contains("開"))) ToggleMusic();
        else Say(Lines.Reply(msg, Care.D));
    }

    void ClosePanels() { panel = UiPanel.None; exploreSite = null; }
    void OpenPanel(UiPanel p)
    {
        panel = panel == p ? UiPanel.None : p;
        battle = null;
        if (panel != UiPanel.Explore) exploreSite = null;
        if (panel == UiPanel.Quest) Care.Change(d => QuestBoard.EnsureBoard(d));
    }

    // ------------------------------------------------------------------ 介面：頂狀態／左選單／右輸入／底對話（互不重疊）
    /// <summary>沉眠／甦醒。</summary>
    void RequestSleep()
    {
        Say(Care.ToggleSleep());
    }

    void OnGUI()
    {
        DemonUI.Init();
        var e = Event.current;
        mouse = e.mousePosition / Zoom;
        float sw = W * Zoom, sh = H * Zoom;

        if (mapEx.Active)
        {
            mapEx.DrawGui(sw, sh);
            return;
        }

        // 底對話先佔位；名牌高度另留
        float padX = 48f, padTop = 28f, padBot = 16f;
        float innerW = sw - 24 - padX;
        float textH = DemonUI.TextBlockHeight(string.IsNullOrEmpty(line) ? " " : line, DemonUI.Text, innerW, 28f, 168f);
        float dlgH = Mathf.Clamp(textH + padTop + padBot, 88f, 210f);
        float dlgY = sh - dlgH - 12f;
        float nameH = 36f;
        float leftW = 300f;
        float topH = 228f;
        float gap = 14f;
        float menuY = 8f + topH + gap;
        float menuBottom = dlgY - nameH - 10f;
        float menuH = menuBottom - menuY;

        // —— 狀態卡 ——
        var st = new Rect(10, 10, leftW, topH);
        DemonUI.Box(st);
        float ix = st.x + 16, iw = leftW - 32;
        DemonUI.Glow(new Rect(ix, st.y + 10, 110, 28), "Ayayo", DemonUI.BarLabel, new Color(0.35f, 0f, 0.03f, 0.9f));
        DemonUI.Shadow(new Rect(ix + 120, st.y + 14, iw - 120, 22), Care.DateText, DemonUI.Meta);
        DemonUI.Shadow(new Rect(ix, st.y + 42, iw * 0.5f, 18), $"魔幣  {Care.D.gold}", DemonUI.Meta);
        DemonUI.Shadow(new Rect(ix + iw * 0.5f, st.y + 42, iw * 0.5f, 18), $"壓力  {(int)Care.D.stress}", DemonUI.Meta);

        float barY = st.y + 68, barH = 22f, barGap = 8f;
        DemonUI.Bar(new Rect(ix, barY, iw, barH), "血食", Care.D.hunger);
        DemonUI.Bar(new Rect(ix, barY += barH + barGap, iw, barH), "淨化", Care.D.clean);
        DemonUI.Bar(new Rect(ix, barY += barH + barGap, iw, barH), "愉悅", Care.D.mood);
        DemonUI.Bar(new Rect(ix, barY += barH + barGap, iw, barH), "魔力", Care.D.energy);

        // 五欄固定寬，避免全形空白疊字；戰績只放背包
        float ay = barY + barH + 14f;
        float col = iw / 5f;
        string[] aLab = { "戰", "智", "氣", "魅", "威" };
        int[] aVal = { (int)Care.D.might, (int)Care.D.intellect, (int)Care.D.grace, (int)Care.D.charm, (int)Care.D.morale };
        for (int i = 0; i < 5; i++)
            DemonUI.Shadow(new Rect(ix + i * col, ay, col - 4, 18), $"{aLab[i]} {aVal[i]}", DemonUI.Meta);

        // —— 選單：只放按鈕，不塞戰績（避免與對話名牌打架）——
        var mn = new Rect(10, menuY, leftW, menuH);
        DemonUI.Box(mn);
        string[] labels =
        {
            "本週安排", "委託板", "探險", "背包",
            "獻上祭品", "回魔", Care.D.sleeping ? "甦醒" : "沉眠", "更多…"
        };
        float row = 38f, rowGap = 8f;
        float padTopM = 14f;
        float bw = leftW - 28f;
        float need = padTopM * 2 + labels.Length * row + (labels.Length - 1) * rowGap;
        if (need > menuH - 4)
        {
            // 空間不夠就等比縮小列距，但不低於可讀下限
            rowGap = 4f;
            row = Mathf.Max(30f, (menuH - padTopM * 2 - (labels.Length - 1) * rowGap) / labels.Length);
        }
        bool modal = panel != UiPanel.None || battle != null;
        float by = mn.y + padTopM;
        for (int i = 0; i < labels.Length; i++)
        {
            var r = new Rect(mn.x + 14, by + i * (row + rowGap), bw, row);
            // 面板開著時只顯示、不接點，避免蓋住「關」或誤觸
            if (modal) { DemonUI.Shadow(new Rect(r.x + 14, r.y + 8, r.width - 20, r.height - 12), labels[i], DemonUI.Line); continue; }
            if (!DemonUI.Item(r, labels[i])) continue;
            switch (i)
            {
                case 0: OpenPanel(UiPanel.Schedule); break;
                case 1: OpenPanel(UiPanel.Quest); break;
                case 2: OpenPanel(UiPanel.Explore); break;
                case 3: OpenPanel(UiPanel.Bag); break;
                case 4: Feed(); break;
                case 5: Say(Care.QuickMana()); break;
                case 6: RequestSleep(); break;
                case 7: OpenPanel(UiPanel.More); break;
            }
        }

        // —— 右上輸入（面板／戰鬥時關掉，否則會蓋住地圖「關」）——
        if (!modal)
        {
            float ibW = 280f;
            var ib = new Rect(sw - ibW - 10, 10, ibW, 52);
            DemonUI.Box(ib);
            bool enter = e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) && GUI.GetNameOfFocusedControl() == "talk";
            GUI.SetNextControlName("talk");
            input = GUI.TextField(new Rect(ib.x + 14, ib.y + 12, 190, 28), input, 40, DemonUI.Field);
            if (DemonUI.Btn(new Rect(ib.x + 212, ib.y + 10, 54, 32), "說") || enter)
            {
                Talk(input);
                input = "";
                if (enter) e.Use();
            }
        }
        else if (GUI.GetNameOfFocusedControl() == "talk")
            GUI.FocusControl(null);

        // —— 底對話（先畫；全幅地圖最後蓋上，避免擋「關」）——
        var dlg = new Rect(10, dlgY, sw - 20, dlgH);
        DemonUI.Box(dlg);
        var tag = new Rect(dlg.x + 14, dlg.y - nameH + 4, 124, nameH);
        DemonUI.Box(tag);
        DemonUI.Glow(tag, "Ayayo", DemonUI.NamePlate, new Color(0.3f, 0f, 0.02f, 0.9f));
        var textR = new Rect(dlg.x + 24, dlg.y + padTop, dlg.width - padX, dlg.height - padTop - padBot);
        DemonUI.Shadow(textR, shown, DemonUI.Text);

        // —— 彈出面板（最後畫，確保可點）——
        if (battle != null) DrawBattlePanel(sw, sh, leftW, dlgY);
        else if (panel == UiPanel.Schedule) DrawSchedulePanel(sw, sh, leftW, dlgY);
        else if (panel == UiPanel.Ending) DrawEndingPanel(sw, sh, leftW, dlgY);
        else if (panel == UiPanel.Quest) DrawQuestPanel(sw, sh, leftW, dlgY);
        else if (panel == UiPanel.Explore) DrawExplorePanel(sw, sh, leftW, dlgY);
        else if (panel == UiPanel.Bag) DrawBagPanel(sw, sh, leftW, dlgY);
        else if (panel == UiPanel.More) DrawMorePanel(sw, sh, leftW, dlgY);

        if (modal && e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape && battle == null)
        {
            ClosePanels();
            e.Use();
        }

        // 點她
        if (e.type == EventType.MouseDown && e.button == 0 && panel == UiPanel.None && battle == null)
        {
            int lx = Mathf.FloorToInt(mouse.x - (HerX - 60)), ly = Mathf.FloorToInt(mouse.y - (FloorY + PetRig.FeetPad - 120));
            bool onBed = Care.D.sleeping && fbed.Loaded && mouse.x >= BedX && mouse.x < BedX + 160 && mouse.y >= BedY && mouse.y < BedY + 84;
            if (onBed || (!Care.D.sleeping && rig.HitTest(lx, ly)))
            {
                if (Care.D.sleeping) Say("……Zzz。（睡得很熟）。");
                else
                {
                    Say(Care.Mutter());
                    Care.Change(d => d.mood += 1);
                    Spawn(heart, new Vector2(HerX, FloorY - 122), new Vector2(0, -20), 1.2f);
                }
                e.Use();
            }
        }
    }

    /// <summary>彈出面板放在左欄右側、對話上方的可用區。</summary>
    static Rect ModalRect(float sw, float leftW, float dlgY, float wantW, float wantH)
    {
        float x0 = leftW + 20f;
        float y0 = 64f;
        float maxW = sw - x0 - 12f;
        float maxH = dlgY - y0 - 12f;
        float w = Mathf.Min(wantW, maxW);
        float h = Mathf.Min(wantH, maxH);
        float x = x0 + (maxW - w) * 0.5f;
        float y = y0 + Mathf.Max(0f, (maxH - h) * 0.15f);
        return new Rect(x, y, w, h);
    }

    void DrawSchedulePanel(float sw, float sh, float leftW, float dlgY)
    {
        var panel = ModalRect(sw, leftW, dlgY, 520, 420);
        DemonUI.Box(panel);
        DemonUI.Glow(new Rect(panel.x + 16, panel.y + 10, 280, 26), "本週安排", DemonUI.BarLabel, new Color(0.35f, 0f, 0.03f, 0.9f));
        if (DemonUI.Btn(new Rect(panel.x + panel.width - 72, panel.y + 10, 56, 28), "關")) ClosePanels();

        var today = Schedule.InfoOf(Schedule.TodayId);
        string nowLine = Care.ForceRest
            ? $"今日 {Schedule.WeekdayLabel}: 強制休養 (狀態太差)"
            : $"今日 {Schedule.WeekdayLabel}: {today.label}  {today.hint}";
        DemonUI.Shadow(new Rect(panel.x + 16, panel.y + 42, panel.width - 32, 18), nowLine, DemonUI.Meta);

        // 當下要幹嘛
        if (DemonUI.Btn(new Rect(panel.x + 16, panel.y + 66, panel.width - 32, 40), "執行今日安排"))
        {
            string result = Schedule.DoToday(out bool needTrial);
            Say(result);
            ClosePanels();
            if (needTrial) Launcher.Trial();
        }
        DemonUI.Shadow(new Rect(panel.x + 16, panel.y + 112, panel.width - 32, 16),
            "點下面七天可輪換行程。排好後再按執行。", DemonUI.Meta);

        float y = panel.y + 134;
        float rowH = 34f;
        float gap = 4f;
        float inner = panel.width - 32f;
        int wd = Schedule.Weekday;
        for (int i = 0; i < 7; i++)
        {
            var plan = Schedule.InfoOf(Schedule.GetPlan(Care.D, i));
            var r = new Rect(panel.x + 16, y, inner, rowH);
            string mark = i == wd ? "> " : "  ";
            if (DemonUI.Item(r, ""))
            {
                Care.Change(d => Schedule.SetPlan(d, i, Schedule.CyclePlan(Schedule.GetPlan(d, i))));
            }
            DemonUI.Shadow(new Rect(r.x + 12, r.y + 8, 70, 20), mark + Schedule.WeekdayNames[i], DemonUI.Meta);
            DemonUI.Shadow(new Rect(r.x + 90, r.y + 8, 160, 20), plan.label, DemonUI.Line);
            DemonUI.Shadow(new Rect(r.x + 250, r.y + 8, r.width - 262, 18), plan.hint, DemonUI.Meta);
            y += rowH + gap;
        }
    }

    void DrawEndingPanel(float sw, float sh, float leftW, float dlgY)
    {
        var panel = ModalRect(sw, leftW, dlgY, 440, 240);
        DemonUI.Box(panel);
        DemonUI.Glow(new Rect(panel.x + 16, panel.y + 10, 240, 26), "終焉評定", DemonUI.BarLabel, new Color(0.35f, 0f, 0.03f, 0.9f));
        if (DemonUI.Btn(new Rect(panel.x + panel.width - 70, panel.y + 10, 54, 26), "關")) ClosePanels();
        string fin = Ending.Finale(true);
        float finH = DemonUI.TextBlockHeight(fin, DemonUI.Small, panel.width - 32, 48f, 120f);
        DemonUI.Shadow(new Rect(panel.x + 16, panel.y + 44, panel.width - 32, finH), fin, DemonUI.Small);
        float by2 = panel.y + 52 + finH;
        float half = (panel.width - 48) / 2f;
        if (DemonUI.Btn(new Rect(panel.x + 16, by2, half, 36), "繼續統治"))
        {
            Care.Change(d => { d.endingSeen = true; d.say = "……評定結束。統治繼續。別鬆懈。"; });
            Say(Care.D.say);
            ClosePanels();
        }
        if (DemonUI.Btn(new Rect(panel.x + 32 + half, by2, half, 36), "再開新局"))
        {
            Care.NewReign();
            Say(Care.D.say);
            ClosePanels();
        }
    }

    void DrawMorePanel(float sw, float sh, float leftW, float dlgY)
    {
        var p = ModalRect(sw, leftW, dlgY, 380, 280);
        DemonUI.Box(p);
        DemonUI.Glow(new Rect(p.x + 16, p.y + 8, 200, 24), "更多", DemonUI.BarLabel, new Color(0.35f, 0f, 0.03f, 0.9f));
        if (DemonUI.Btn(new Rect(p.x + p.width - 70, p.y + 8, 54, 26), "關")) ClosePanels();
        float y = p.y + 48;
        float rowH = 36f;
        if (DemonUI.Item(new Rect(p.x + 16, y, p.width - 32, rowH), "業火淨身")) Bath();
        if (DemonUI.Item(new Rect(p.x + 16, y += rowH + 6, p.width - 32, rowH), "終焉評定"))
        {
            if (!Ending.YearGate)
                Say($"統治未滿三年(現在 {Care.DateText})。可先看評價, 或繼續排行程。");
            else { panel = UiPanel.Ending; }
        }
        if (DemonUI.Item(new Rect(p.x + 16, y += rowH + 6, p.width - 32, rowH), Care.D.music ? "音樂: 開" : "音樂: 關")) ToggleMusic();
        bool bootOn = Care.D.autostart || AutoStart.IsEnabled;
        if (DemonUI.Item(new Rect(p.x + 16, y += rowH + 6, p.width - 32, rowH), bootOn ? "開機啟動: 開" : "開機啟動: 關"))
            ToggleAutostart();
    }

    void DrawQuestPanel(float sw, float sh, float leftW, float dlgY)
    {
        var p = ModalRect(sw, leftW, dlgY, 500, 380);
        DemonUI.Box(p);
        DemonUI.Glow(new Rect(p.x + 16, p.y + 8, 240, 24), "委託板", DemonUI.BarLabel, new Color(0.35f, 0f, 0.03f, 0.9f));
        if (DemonUI.Btn(new Rect(p.x + p.width - 70, p.y + 8, 54, 26), "關")) ClosePanels();

        DemonUI.Shadow(new Rect(p.x + 16, p.y + 40, p.width - 120, 18), QuestBoard.ProgressLine(Care.D), DemonUI.Meta);
        if (!string.IsNullOrEmpty(Care.D.activeQuest) && DemonUI.Btn(new Rect(p.x + p.width - 100, p.y + 36, 80, 26), "放棄"))
        {
            string m = null;
            Care.Change(d => m = QuestBoard.Abandon(d));
            Say(m);
        }

        float y = p.y + 72;
        var slots = QuestBoard.BoardSlots(Care.D);
        foreach (var id in slots)
        {
            QuestBoard.Def q = null;
            foreach (var c in QuestBoard.Catalog) if (c.id == id) { q = c; break; }
            if (q == null) continue;
            var r = new Rect(p.x + 16, y, p.width - 32, 56);
            GUI.Box(r, GUIContent.none, DemonUI.ItemStyle);
            // 列標題用 12px Line，勿用 24px 塞矮格（會橫切破圖）
            DemonUI.Shadow(new Rect(r.x + 12, r.y + 8, r.width - 100, 20), q.name, DemonUI.Line);
            DemonUI.Shadow(new Rect(r.x + 12, r.y + 30, r.width - 100, 18), $"{q.desc}  獎{q.gold}幣", DemonUI.Meta);
            bool busy = !string.IsNullOrEmpty(Care.D.activeQuest);
            if (!busy && DemonUI.Btn(new Rect(r.xMax - 86, r.y + 12, 74, 32), "接取"))
            {
                string m = null;
                Care.Change(d => m = QuestBoard.Accept(d, id));
                Say(m);
            }
            y += 62;
        }
        DemonUI.Shadow(new Rect(p.x + 16, y + 4, p.width - 32, 36), "同時一單。完成自動發獎。換日刷新。", DemonUI.Meta);
    }

    void DrawExplorePanel(float sw, float sh, float leftW, float dlgY)
    {
        // 地獄之境世界地圖（同窗全幅）
        var p = new Rect(20, 20, sw - 40, sh - 40);
        DemonUI.Box(p);
        DemonUI.Glow(new Rect(p.x + 16, p.y + 8, 280, 24), "地獄之境·地圖", DemonUI.BarLabel, new Color(0.35f, 0f, 0.03f, 0.9f));
        if (DemonUI.Btn(new Rect(p.x + p.width - 70, p.y + 8, 54, 26), "關")) ClosePanels();

        float mapX = p.x + 16, mapY = p.y + 42;
        float mapW = p.width - 32, mapH = p.height - 120;
        var world = WorldMap.Bg();

        // 依原圖比例置中；整數倍縮放，點陣更清楚
        float texAspect = world != null ? world.width / (float)world.height : 420f / 278f;
        float boxAspect = mapW / Mathf.Max(1f, mapH);
        float drawW = mapW, drawH = mapH, ox = mapX, oy = mapY;
        if (boxAspect > texAspect) { drawW = mapH * texAspect; ox = mapX + (mapW - drawW) * 0.5f; }
        else { drawH = mapW / texAspect; oy = mapY + (mapH - drawH) * 0.5f; }
        if (world != null)
        {
            // 粗點陣：盡量整數倍放大
            float sc = Mathf.Min(drawW / world.width, drawH / world.height);
            float px = Mathf.Max(1f, Mathf.Floor(sc));
            if (px * world.width > drawW + 0.5f || px * world.height > drawH + 0.5f) px = sc;
            drawW = world.width * px;
            drawH = world.height * px;
            ox = Mathf.Round(mapX + (mapW - drawW) * 0.5f);
            oy = Mathf.Round(mapY + (mapH - drawH) * 0.5f);
            world.filterMode = FilterMode.Point;
            GUI.DrawTexture(new Rect(ox, oy, drawW, drawH), world, ScaleMode.StretchToFill, false);
        }
        else
        {
            var oldBg = GUI.color;
            GUI.color = new Color(0.12f, 0.04f, 0.06f);
            GUI.DrawTexture(new Rect(mapX, mapY, mapW, mapH), Texture2D.whiteTexture);
            GUI.color = oldBg;
        }

        string tip = Care.D.sleeping ? "沉眠中無法出發。" :
            Care.D.energy < 12 ? "魔力不足。先點「回魔」。" : "點標記出發（各地全開）。圖內紅骷髏可選怪開戰。";

        foreach (var loc in WorldMap.All)
        {
            float cx = Mathf.Round(ox + loc.nx * drawW);
            float cy = Mathf.Round(oy + loc.ny * drawH);
            bool seen = WorldMap.Visited(Care.D, loc.id);
            bool here = Care.D.worldAt == loc.id;
            float ms = 28f;
            var mark = WorldMap.Marker(here, seen);
            GUI.DrawTexture(new Rect(cx - ms * 0.5f, cy - ms * 0.5f, ms, ms), mark, ScaleMode.StretchToFill, true);

            var r = new Rect(cx - 54, cy + 10, 108, 22);
            if (DemonUI.Item(new Rect(cx - ms * 0.5f - 4, cy - ms * 0.5f - 4, ms + 8, ms + 28), ""))
                BeginExplore(loc.id, loc.name);
            DemonUI.Shadow(r, loc.name, DemonUI.Meta);
        }

        DemonUI.Shadow(new Rect(p.x + 16, p.yMax - 56, p.width - 32, 40), tip, DemonUI.Meta);
    }

    void BeginExplore(string site, string name)
    {
        if (Care.D.sleeping) { Say("...先叫醒本王。"); return; }
        if (Care.D.energy < 12) { Say("魔力不夠。點「回魔」或沉眠。"); return; }
        Care.Change(d =>
        {
            d.energy = Mathf.Max(0, d.energy - 8);
            d.say = $"出發前往[{name}]。";
        });
        Say(Care.D.say);
        ClosePanels();
        SetWorldVisible(false);
        mapEx.Begin(site);
    }

    void DrawBagPanel(float sw, float sh, float leftW, float dlgY)
    {
        var p = ModalRect(sw, leftW, dlgY, 400, 280);
        DemonUI.Box(p);
        DemonUI.Glow(new Rect(p.x + 16, p.y + 8, 200, 24), "背包", DemonUI.BarLabel, new Color(0.35f, 0f, 0.03f, 0.9f));
        if (DemonUI.Btn(new Rect(p.x + p.width - 70, p.y + 8, 54, 26), "關")) ClosePanels();
        float ix = p.x + 16, iw = p.width - 32;
        DemonUI.Shadow(new Rect(ix, p.y + 48, iw, 20), $"魔幣  {Care.D.gold}", DemonUI.Meta);
        DemonUI.Shadow(new Rect(ix, p.y + 76, iw, 20), $"傷藥  x{Care.D.potion}   戰鬥回復", DemonUI.Meta);
        DemonUI.Shadow(new Rect(ix, p.y + 104, iw, 20), $"護符  x{Care.D.ward}   重擊減傷", DemonUI.Meta);
        DemonUI.Shadow(new Rect(ix, p.y + 132, iw, 20), $"業火礦  x{Care.D.ore}   黑市可賣", DemonUI.Meta);
        DemonUI.Shadow(new Rect(ix, p.y + 168, iw, 20), $"勝場 {Care.D.battlesWon}   委託 {Care.D.questsDone}", DemonUI.Meta);
        DemonUI.Shadow(new Rect(ix, p.y + 196, iw, 40), QuestBoard.ProgressLine(Care.D), DemonUI.Meta);
    }

    void DrawBattlePanel(float sw, float sh, float leftW, float dlgY)
    {
        var s = battle;
        var cmd = BattleView.Draw(s, sw, sh);
        switch (cmd)
        {
            case BattleView.Cmd.Attack: BattleAct(TurnBattle.Act.Attack); break;
            case BattleView.Cmd.Guard: BattleAct(TurnBattle.Act.Guard); break;
            case BattleView.Cmd.Bolt: BattleAct(TurnBattle.Act.Bolt); break;
            case BattleView.Cmd.Potion: BattleAct(TurnBattle.Act.Potion); break;
            case BattleView.Cmd.End:
                Say(s.log);
                battle = null;
                exploreSite = null;
                break;
        }
    }

    void BattleAct(TurnBattle.Act act)
    {
        if (battle == null || battle.over) return;
        Care.Change(d => TurnBattle.Step(battle, act, d));
        Say(battle.log);
    }

    // ------------------------------------------------------------------ 煉獄王座廳（程式畫的點陣圖）
    static Texture2D DrawRoom() => Pix.Canvas(W, H, set =>
    {
        int gy = FloorY;   // 地面線
        int sky = gy;
        var outline = Pix.Hex("#120609");
        for (int y = 0; y < sky; y++)
        {
            float k = Mathf.Floor(y / (float)sky * 8f) / 8f;
            Color c = Color.Lerp(new Color(0.07f, 0.02f, 0.03f), new Color(0.36f, 0.06f, 0.05f), k);
            for (int x = 0; x < W; x++) set(x, y, c);
        }
        var far = Pix.Hex("#2a0a10");
        int[] towers = { 24, 70, 120, 260, 310, 360 };
        foreach (int tx in towers)
        {
            int th = 60 + (tx * 37 % 40);
            Pix.Rect(set, tx - 8, sky - th, 16, th, far);
            for (int i = 0; i < 10; i++) Pix.Rect(set, tx - i, sky - th - 10 + i, 2 * i + 1, 1, far);
            set(tx - 3, sky - th + 14, Pix.Hex("#ff7a1a")); set(tx + 2, sky - th + 24, Pix.Hex("#ff7a1a"));
        }
        for (int x = 0; x < W; x++)
        {
            int hh = (int)(26 + 10 * Mathf.Sin(x * 0.045f) + 5 * Mathf.Sin(x * 0.17f + 2));
            Pix.Rect(set, x, sky - hh, 1, hh, Pix.Hex("#1e070b"));
        }
        var rock = Pix.Hex("#160609");
        for (int x = 0; x < W; x++)
        {
            int hh = 8 + (int)(6 * Mathf.Abs(Mathf.Sin(x * 0.21f)) + 18 * Mathf.Pow(Mathf.Abs(Mathf.Sin(x * 0.067f + 1)), 6));
            Pix.Rect(set, x, 0, 1, hh, rock);
        }
        foreach (int lx in new[] { 48, W - 44 })
        {
            for (int i = 14; i > 0; i--) Pix.Rect(set, lx - 6 - i, 14, 12 + 2 * i, sky - 14, new Color32(255, 90, 20, (byte)(4 + (14 - i))));
            for (int y = 14; y < sky; y++)
            {
                int wob = (int)(Mathf.Sin(y * 0.3f) * 1.2f);
                Pix.Rect(set, lx - 5 + wob, y, 10, 1, Pix.Hex("#e8481a"));
                Pix.Rect(set, lx - 2 + wob, y, 4, 1, y % 9 < 3 ? Pix.Hex("#fff0a0") : Pix.Hex("#ffb030"));
            }
        }
        int cx = W / 2;
        int throneY = gy - 100;
        var obs = Pix.Hex("#1c1420"); var obsL = Pix.Hex("#2e2236"); var red = Pix.Hex("#8a1c2b"); var gold = Pix.Hex("#d6a84a");
        for (int i = 0; i < 5; i++)
        {
            int sx = cx - 40 + i * 20, shh = i == 2 ? 70 : (i % 2 == 1 ? 54 : 40);
            for (int y = 0; y < shh; y++) { int hw = Mathf.Max(1, 7 - y * 7 / shh); Pix.Rect(set, sx - hw, throneY + 4 - y, hw * 2, 1, y < 4 ? obsL : obs); }
        }
        Pix.Rect(set, cx - 46, throneY, 92, 84, obs);
        Pix.Rect(set, cx - 46, throneY, 92, 3, red);
        Pix.Rect(set, cx - 36, throneY + 10, 72, 46, Pix.Hex("#5e1220"));
        for (int y = throneY + 12; y < throneY + 54; y += 6) Pix.Rect(set, cx - 34, y, 68, 1, Pix.Hex("#4a0e18"));
        Pix.Rect(set, cx - 52, throneY + 52, 104, 10, obsL);
        Pix.Rect(set, cx - 52, throneY + 52, 104, 2, gold);
        Pix.Disc(set, cx, throneY - 8, 5, Pix.Hex("#c0283a"));
        Pix.Disc(set, cx - 1, throneY - 9, 1, Pix.Hex("#ffb0b8"));
        for (int s = -1; s <= 1; s += 2)
            for (int i = 0; i < 18; i++)
            {
                int hx = cx + s * (50 + i / 2), hy = throneY + 14 - i - (i * i) / 30;
                Pix.Rect(set, hx - 2, hy, 4, 2, Pix.Hex("#3e2e55"));
            }
        Pix.Rect(set, 0, gy, W, H - gy, Pix.Hex("#2a1a1c"));
        Pix.Rect(set, 0, gy, W, 2, outline);
        var rnd = new System.Random(3);
        for (int i = 0; i < 320; i++) set(rnd.Next(W), gy + 2 + rnd.Next(Mathf.Max(8, H - gy - 8)), Pix.Hex("#352224"));
        var crack = Pix.Hex("#e04a1a"); var crackHot = Pix.Hex("#ffb030");
        for (int c = 0; c < 10; c++)
        {
            int x = rnd.Next(W), y = gy + 6 + rnd.Next(Mathf.Max(4, H - gy - 20));
            for (int k = 0; k < 26; k++)
            {
                set(x, y, k % 5 == 0 ? crackHot : crack);
                set(x, y - 1, new Color32(255, 90, 20, 60));
                x += rnd.Next(-1, 3); y += rnd.Next(-1, 2);
                if (y < gy + 2 || y > H - 4) break;
            }
        }
        for (int x = 0; x < W; x++)
        {
            int top = H - 18 + (int)(Mathf.Sin(x * 0.12f) * 1.5f);
            Pix.Rect(set, x, top, 1, H - top, Pix.Hex("#e8481a"));
            set(x, top, Pix.Hex("#ffd060"));
        }
        foreach (int bx in new[] { 110, W - 120 })
        {
            Pix.Rect(set, bx - 4, gy - 28, 8, 32, Pix.Hex("#3a2a2e"));
            Pix.Rect(set, bx - 6, gy, 12, 3, Pix.Hex("#2a1e22"));
            Pix.Rect(set, bx - 12, gy - 36, 24, 8, Pix.Hex("#4a3638"));
            Pix.Rect(set, bx - 12, gy - 36, 24, 2, gold);
            for (int i = 22; i > 0; i--) Pix.Disc(set, bx, gy - 46, i, new Color32(255, 120, 30, (byte)(3 + (22 - i))));
        }
        foreach (int chx in new[] { 16, 90, W - 100, W - 20 })
        {
            int len = 40 + chx % 30;
            for (int y = 0; y < len; y += 4)
            {
                var col = Pix.Hex("#5a4a52");
                if ((y / 4) % 2 == 0) { set(chx, y, col); set(chx, y + 1, col); set(chx, y + 2, col); }
                else { set(chx - 1, y + 1, col); set(chx + 1, y + 1, col); }
            }
        }
    });

    /// <summary>火盆的火焰（3 格動畫）</summary>
    static Sprite[] FlameFrames()
    {
        var frames = new Sprite[3];
        for (int f = 0; f < 3; f++)
        {
            int ff = f;
            var tex = Pix.Canvas(16, 22, set =>
            {
                for (int y = 0; y < 22; y++)
                {
                    float k = y / 21f;                                    // 0 = 頂、1 = 底
                    float wob = Mathf.Sin(y * 0.7f + ff * 2.1f) * (1 - k) * 2.5f;
                    int hw = Mathf.RoundToInt(Mathf.Lerp(0.5f, 7f, Mathf.Sqrt(k)));
                    for (int x = -hw; x <= hw; x++)
                    {
                        float d = Mathf.Abs(x) / (float)(hw + 1);
                        Color32 c = d < 0.35f && k > 0.3f ? Pix.Hex("#fff0a0") : d < 0.7f ? Pix.Hex("#ffb030") : Pix.Hex("#e8481a");
                        set(8 + x + Mathf.RoundToInt(wob), y, c);
                    }
                }
            });
            frames[f] = Pix.Sprite(tex, new Vector2(0.5f, 0f));
        }
        return frames;
    }

    static void Disc2(System.Action<int, int, Color32> set, int x, int y, Color32 c) => Pix.Disc(set, x, y, 2, c);
}
