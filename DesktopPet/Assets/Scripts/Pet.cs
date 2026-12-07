using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// Ayayo 的行為。每個動作是一個 IEnumerator（每格 yield 一次，可以 yield 另一個動作當子動作），
/// 做完就由 NextAction() 隨機挑下一個：發呆、左右走、轉圈、爬視窗、從視窗跳下來。
/// P = 腳底位置（螢幕像素，y 向下）。
/// </summary>
public class Pet : MonoBehaviour
{
    PetRig rig;
    public Vector2 P;
    Vector2 cursor;
    Win32.RECT work;                 // 目前所在螢幕的工作區（不含工作列）
    Win32.RECT desk;                 // 整個虛擬桌面，走路／拖曳可跨螢幕
    IntPtr platform;                 // 站在哪個視窗頂端（0 = 地面）
    Win32.RECT platRect;
    readonly Stack<IEnumerator> stack = new Stack<IEnumerator>();
    string kind = "idle", lastKind = "";
    bool lookOn = true, lookActive;
    bool stayStill = true;           // 停止遊蕩：預設站著，拖曳改位置
    string lookView;                 // 發呆時頭轉向滑鼠的斜側視角
    float t;

    // 滑鼠
    bool lWas, rWas, mWas, pressOnPet, dragging;
    bool clickThroughTarget = true;
    float clickThroughDelay;
    float lastClickT = -9, pendingSpinT = -1, careT;
    Vector2 pressPos, dragOff, lastCursor, throwV;

    // 長槍
    enum SpearState { Back, Raised, Flying, Stuck }
    SpearState spear = SpearState.Back;
    SpriteRenderer spearSr;
    readonly Dictionary<int, Sprite> spearSprites = new Dictionary<int, Sprite>();
    Vector2 spearPos, spearVel;      // 槍的中心（螢幕像素）
    int spearAng; bool spearFlip;
    float spearFloor, spearG = 1100f;     // 飛行中的落地高度／重力
    int spearDir = 1;
    bool bigActive; Win32.RECT bigRect;   // 丟槍時暫時放大的視窗
    bool spearRestoreShot;               // 朝還原鈕丟出的旋轉鐮
    float spearSpin;
    Vector2 spearAim;
    Camera cam;
    const float SpearHalf = 80f;   // 槍長約 160 格

    static int Z => DesktopWindow.Zoom;
    static float U => 112f * Z;      // 身高
    static float HW => 26f * Z;      // 半身寬
    const float WalkSpeed = 34f, ClimbSpeed = 30f, Gravity = 1500f;

    void Start()
    {
        rig = GetComponent<PetRig>();
        cam = Camera.main;
        for (int a = -90; a <= 90; a += 15)
        {
            var sp = Pix.Load("Ayayo/spear/spear_" + a, new Vector2(0.5f, 0.5f));
            if (sp != null) spearSprites[a] = sp;
        }
        spearSr = Pix.Make("Spear", null, -1);
        cursor = DesktopWindow.Cursor();
        desk = DesktopWindow.DesktopBounds();
        work = DesktopWindow.WorkArea(cursor);
        stayStill = !Care.D.allowWander; // 預設停止移動，用拖曳改位置
        // 出生在工作區底部中央，不要從半空摔下來（會看起來亂跳）
        P = new Vector2((work.l + work.r) / 2f, work.b);
        stickyWx = Mathf.RoundToInt(P.x - DesktopWindow.DefaultW / 2f);
        stickyWy = Mathf.RoundToInt(P.y - (120 - PetRig.FeetPad) - (DesktopWindow.DefaultH - 140));
        Run(ActIdle(stayStill ? 99f : 1.2f));
    }

    float Floor => platform != IntPtr.Zero ? platRect.t : work.b;

    void Run(IEnumerator e)
    {
        AbortThrow();
        if (kind == "sleep") CleanupBed();
        stack.Clear();
        stack.Push(e);
    }

    // ------------------------------------------------------------------ 對話泡泡（點陣字，頭上方）
    string bubbleText;
    float bubbleT, chatT = 20f, lastSayT = -99;
    void Say(string s, float dur = 3.2f)
    {
        if (string.IsNullOrEmpty(s)) return;
        bubbleText = Lines.BubbleText(s);
        int lines = 1;
        for (int i = 0; i < bubbleText.Length; i++) if (bubbleText[i] == '\n') lines++;
        bubbleT = dur + 1f + 0.35f * Mathf.Max(0, lines - 1);
        lastSayT = Time.time;
        bubbleCachedSize = Vector2.zero;   // 下次 PlaceWindow 重算泡泡範圍
    }
    void SayMaybe(string s, float chance) { if (Random.value < chance && Time.time - lastSayT > 4f) Say(s); }

    void UpdateChatter(float dt)
    {
        if (bubbleT > 0) bubbleT -= dt;
        chatT -= dt;
        if (chatT > 0) return;
        chatT = Random.Range(45f, 110f);
        if (dragging || menuOpen) return;
        Say(Care.D.sleeping ? Lines.Pick("Zzz……", "……唔……", "……Zzz……業火鐮……") : Lines.Pick(Lines.Mutter(Care.D), Lines.Idle(), Lines.Idle()));
    }

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        UpdateChatter(dt);
        t += dt;
        cursor = DesktopWindow.Cursor();
        desk = DesktopWindow.DesktopBounds();
        work = DesktopWindow.WorkArea(P + new Vector2(0, -10));
        UpdatePlatform();
        HandleMouse(dt);
        if (!dragging && platform == IntPtr.Zero)
        {
            if (P.y > work.b) P.y = work.b;
            else if (P.y < work.b - 2 && kind != "fall" && kind != "sleep" && kind != "climb")
                Run(ActFall(0, 0));
        }
        UpdateCare(dt);
        if (patT > 0) PatPose(dt);
        else if (!dragging && !pressOnPet && !menuOpen) Step();
        UpdateLook();
        UpdateSpear(dt);
        UpdateHearts(dt);
        if (dbed != null) dbed.Tick(t);
        UpdateFloorFires(dt);
        PlaceWindow();
    }

    // ------------------------------------------------------------------ 動作排程
    void Step()
    {
        while (stack.Count > 0)
        {
            var top = stack.Peek();
            if (top.MoveNext())
            {
                if (top.Current is IEnumerator sub) { stack.Push(sub); continue; }
                return;
            }
            stack.Pop();
        }
        stack.Push(NextAction());
    }

    bool HomeOnly => Care.D.lockMonitor;
    int PetXi => Mathf.RoundToInt(P.x);
    int PetYi => Mathf.RoundToInt(P.y);

    /// <summary>自己移動的左右界。鎖定螢幕時只在目前螢幕內；拖曳仍用整個虛擬桌面。</summary>
    void MoveXBounds(out float lo, out float hi, bool onPlatform)
    {
        if (HomeOnly)
        {
            var m = Win32.MonitorBoundsAt(PetXi, PetYi);
            lo = m.l + HW;
            hi = m.r - HW;
            if (onPlatform && platform != IntPtr.Zero)
            {
                lo = Mathf.Max(lo, platRect.l + HW);
                hi = Mathf.Min(hi, platRect.r - HW);
                if (hi < lo) { float mid = (lo + hi) * 0.5f; lo = hi = mid; }
            }
            return;
        }
        if (onPlatform && platform != IntPtr.Zero)
        {
            lo = platRect.l + HW;
            hi = platRect.r - HW;
            return;
        }
        lo = desk.l + HW;
        hi = desk.r - HW;
    }

    bool WindowAllowed(IntPtr hwnd) => !HomeOnly || WindowScanner.SameMonitor(hwnd, PetXi, PetYi);

    bool AllMaxForRestore() => WindowScanner.AllVisibleMaximized(PetXi, PetYi, HomeOnly);

    /// <summary>桌面有沒有可爬的真實視窗（排除桌面／工作列）。</summary>
    bool HasClimbableWindow()
    {
        MoveXBounds(out float lo, out float hi, false);
        foreach (var w in WindowScanner.List())
        {
            if (!WindowAllowed(w.hwnd)) continue;
            var r = w.rect;
            if (r.W < 3 * HW || r.t < desk.t + U * 1.05f || r.t > desk.b - 0.8f * U) continue;
            float axL = r.l - 0.15f * HW, axR = r.r + 0.15f * HW;
            if ((axL > lo && axL < hi) || (axR > lo && axR < hi))
                return true;
        }
        return false;
    }

    IEnumerator NextAction()
    {
        if (P.y < Floor - 1) return ActFall(0, 0);
        if (Care.D.sleeping) return ActSleep();
        if (Care.D.energy < 15) return ActSleep();
        if (stayStill) { lastKind = "idle"; return ActIdle(Random.Range(2.5f, 5f)); }
        if (lastKind != "idle") { lastKind = "idle"; return ActIdle(Random.Range(1.5f, 4f)); }
        var choices = new List<(string, float, Func<IEnumerator>)>
        {
            ("walk", 4f, () => ActWalk(0, 0)),
            ("spin", 0.9f, () => ActSpin(2)),
            ("look", 1.2f, () => ActIdle(Random.Range(2f, 4f))),
        };
        if (Care.D.spear && spearSprites.Count > 0) choices.Add(("throw", 1.0f, () => ActThrow()));
        if (platform == IntPtr.Zero) choices.Add(("ignite", 0.6f, () => ActIgnite()));
        if (platform != IntPtr.Zero) choices.Add(("jump", 1.2f, () => ActJumpDown()));
        else if (HasClimbableWindow()) choices.Add(("climb", 1.4f, () => ActClimb()));
        else if (Care.D.wanderRestore && AllMaxForRestore() && Care.D.spear && spearSprites.Count > 0)
            choices.Add(("climb", 1.4f, () => ActRestoreClimb()));
        float sum = 0; foreach (var c in choices) sum += c.Item2;
        float r = Random.Range(0, sum);
        foreach (var c in choices)
        {
            r -= c.Item2;
            if (r <= 0)
            {
                lastKind = c.Item1;
                if (c.Item1 == "throw") SayMaybe(Lines.Throw(), 0.5f);
                else if (c.Item1 == "climb") SayMaybe(Lines.Climb(), 0.3f);
                else if (c.Item1 == "jump") SayMaybe(Lines.JumpDown(), 0.3f);
                else if (c.Item1 == "spin") SayMaybe(Lines.Spin(), 0.3f);
                return c.Item3();
            }
        }
        lastKind = "walk";
        return ActWalk(0, 0);
    }

    void Pose(string view, string body = "body_idle", bool look = false)
    {
        rig.View = view;
        rig.Body = body;
        lookActive = look;
    }

    // ------------------------------------------------------------------ 動作
    IEnumerator ActIdle(float dur)
    {
        kind = "idle";
        for (float e = 0; e < dur; e += Time.deltaTime)
        {
            Pose(lookView ?? "front", "body_idle", true);
            yield return null;
        }
    }

    /// <summary>左右走一步；碰到邊界回傳 false。phase 播 0–3 腳步拆分幀。</summary>
    bool WalkStep(int dir, ref float phase)
    {
        MoveXBounds(out float lo, out float hi, true);
        float step = WalkSpeed * Z * Time.deltaTime;
        float nx = P.x + dir * step;
        // 約 5 幀／秒，每步看得清楚：0 邁左、1 著地、2 邁右、3 著地
        phase += Time.deltaTime * 5f;
        int frame = ((int)phase) & 3;
        string body = "body_walk" + frame;
        // 著地幀微微下壓、邁步幀抬一點，加強腳步感
        rig.Lift = (frame == 0 || frame == 2) ? 2 : 0;
        if (nx < lo || nx > hi)
        {
            P.x = Mathf.Clamp(nx, lo, hi);
            Pose(dir > 0 ? "right" : "left", body, false);
            return false;
        }
        P.x = nx;
        Pose(dir > 0 ? "right" : "left", body, false);
        return true;
    }

    /// <summary>左右走。dir = 0 隨機方向，dist = 0 隨機距離。</summary>
    IEnumerator ActWalk(int dir, float dist, IntPtr watchZoom = default)
    {
        kind = "walk";
        MoveXBounds(out float lo, out float hi, true);
        if (dir == 0) dir = P.x < lo + 40 * Z ? 1 : P.x > hi - 40 * Z ? -1 : (Random.value < 0.5f ? -1 : 1);
        if (dist <= 0) dist = Random.Range(60f, 260f) * Z;
        float gone = 0, phase = 0;
        while (gone < dist)
        {
            if (watchZoom != IntPtr.Zero && Win32.IsZoomed(watchZoom)) yield break;
            float x0 = P.x;
            if (!WalkStep(dir, ref phase))
            {
                if (platform != IntPtr.Zero && Random.value < 0.4f) { yield return ActJumpDown(dir); yield break; }
                break;
            }
            gone += Mathf.Abs(P.x - x0);
            yield return null;
        }
        rig.Lift = 0;
        Pose(dir > 0 ? "right" : "left");
        yield return Wait(0.2f);
    }

    /// <summary>轉一圈：正面 → 右45 → 右側 → 背面 → 左側 → 左45 → 正面。</summary>
    IEnumerator ActSpin(int turns)
    {
        kind = "spin";
        int n = PetRig.Views.Length * turns;
        for (int i = 0; i <= n; i++)
        {
            Pose(PetRig.Views[i % PetRig.Views.Length]);
            float hop = Mathf.Sin(Mathf.PI * i / n);
            rig.Lift = Mathf.RoundToInt(hop * 6);
            rig.Head = Vector2Int.zero;
            rig.Iris = Vector2Int.zero;
            float d = 0.07f;
            for (float e = 0; e < d; e += Time.deltaTime) yield return null;
        }
        rig.Lift = 0;
        Pose("front");
        yield return Wait(0.3f);
    }

    /// <summary>走到旁邊某個視窗的邊緣，背對我們爬上去，翻到視窗頂端。</summary>
    IEnumerator ActClimb(IntPtr prefer = default, bool announce = true)
    {
        if (platform != IntPtr.Zero) yield break;
        var cands = new List<(float d, IntPtr h, int side)>();
        MoveXBounds(out float edgeLo, out float edgeHi, false);
        void Consider(IntPtr h, Win32.RECT r)
        {
            if (!WindowAllowed(h)) return;
            if (r.W < 3 * HW || r.t < desk.t + U * 1.05f || r.t > desk.b - 0.8f * U) return;
            foreach (var (side, edge) in new[] { (-1, r.l), (1, r.r) })
            {
                float ax = edge + side * 0.15f * HW;
                if (ax > edgeLo && ax < edgeHi) cands.Add((Mathf.Abs(ax - P.x), h, side));
            }
        }
        if (prefer != IntPtr.Zero)
        {
            var pref = WindowScanner.GetRect(prefer);
            if (pref != null) Consider(prefer, pref.Value);
        }
        else
        {
            foreach (var w in WindowScanner.List()) Consider(w.hwnd, w.rect);
        }
        if (cands.Count == 0) { yield return ActIdle(1f); yield break; }
        cands.Sort((a, b) => a.d.CompareTo(b.d));
        var pick = cands[Random.Range(0, Mathf.Min(3, cands.Count))];
        IntPtr hwnd = pick.h;
        int sd = pick.side;
        if (announce) Say(Lines.FoundClimb(WindowScanner.ExeName(hwnd)), 2.4f);

        float EdgeX(Win32.RECT r) => sd < 0 ? r.l : r.r;
        var rc = WindowScanner.GetRect(hwnd);
        if (rc == null) yield break;
        if (Win32.IsZoomed(hwnd)) { yield return AbortMaximizedClimb(); yield break; }
        float target = EdgeX(rc.Value) + sd * 0.15f * HW;
        if (Mathf.Abs(target - P.x) > 2) yield return ActWalk(target > P.x ? 1 : -1, Mathf.Abs(target - P.x), hwnd);
        if (Win32.IsZoomed(hwnd)) { yield return AbortMaximizedClimb(); yield break; }

        // 轉身背對
        kind = "climb";
        Pose("back");
        yield return Wait(0.25f);
        rc = WindowScanner.GetRect(hwnd);
        if (rc == null) yield break;
        if (Win32.IsZoomed(hwnd)) { yield return AbortMaximizedClimb(); yield break; }
        float below = P.y - rc.Value.t;   // 腳離視窗頂端多遠
        float phase = 0;
        while (true)
        {
            rc = WindowScanner.GetRect(hwnd);
            if (rc == null) { yield return ActFall(0, 0); yield break; }
            if (Win32.IsZoomed(hwnd)) { yield return AbortMaximizedClimb(); yield break; }
            var r = rc.Value;
            phase += Time.deltaTime * 6f;
            below -= ClimbSpeed * Z * Time.deltaTime * (0.6f + 0.4f * Mathf.Abs(Mathf.Sin(phase * 0.5f)));
            if (below <= 0) break;
            P.x = EdgeX(r) + sd * 0.15f * HW;
            if (HomeOnly)
            {
                MoveXBounds(out float climbLo, out float climbHi, false);
                P.x = Mathf.Clamp(P.x, climbLo, climbHi);
            }
            P.y = r.t + below;
            Pose("back", "body_walk" + ((int)phase % 4));
            yield return null;
        }
        // 翻上去
        float x0 = P.x;
        for (float e = 0; e < 0.35f; e += Time.deltaTime)
        {
            rc = WindowScanner.GetRect(hwnd);
            if (rc == null) break;
            if (Win32.IsZoomed(hwnd)) { yield return AbortMaximizedClimb(); yield break; }
            float p = e / 0.35f;
            float tx = EdgeX(rc.Value) - sd * 1.6f * HW;
            P.x = Mathf.Lerp(x0, tx, p * p * (3 - 2 * p));
            P.y = rc.Value.t - Mathf.Sin(Mathf.PI * p) * 14 * Z;
            yield return null;
        }
        rc = WindowScanner.GetRect(hwnd);
        if (rc == null) { yield return ActFall(0, 0); yield break; }
        if (Win32.IsZoomed(hwnd)) { yield return AbortMaximizedClimb(); yield break; }
        platform = hwnd;
        platRect = rc.Value;
        P.y = platRect.t;
        Pose("front");
        yield return ActIdle(0.8f);
    }

    /// <summary>爬窗中途被放大：在半空就掉下去，並警告再按還原。</summary>
    IEnumerator AbortMaximizedClimb()
    {
        Say(Lines.MaximizedAgain(), 2.8f);
        platform = IntPtr.Zero;
        if (P.y < Floor - 2) yield return ActFall(0, 0);
        else yield return ActIdle(0.8f);
    }

    /// <summary>從視窗頂端走到邊邊跳下去。</summary>
    IEnumerator ActJumpDown(int dir = 0)
    {
        if (platform == IntPtr.Zero) yield break;
        if (dir == 0)
        {
            dir = (platRect.r - P.x) < (P.x - platRect.l) ? 1 : -1;
            float edge = dir > 0 ? platRect.r - HW : platRect.l + HW;
            if (Mathf.Abs(edge - P.x) > 2) yield return ActWalk(dir, Mathf.Abs(edge - P.x));
            if (platform == IntPtr.Zero) yield break;
        }
        Pose("front");
        yield return Wait(0.2f);
        platform = IntPtr.Zero;
        yield return ActFall(dir * 90f * Z, -260f * Z);
    }

    /// <summary>掉下來，落在工作列上方或某個視窗頂端。</summary>
    IEnumerator ActFall(float vx, float vy)
    {
        kind = "fall";
        platform = IntPtr.Zero;
        List<WindowScanner.Win> wins = WindowScanner.List();
        float rescan = 0;
        while (true)
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            rescan += dt;
            if (rescan > 0.3f) { rescan = 0; wins = WindowScanner.List(); }
            vy += Gravity * Z * dt;
            float ny = P.y + vy * dt;
            MoveXBounds(out float fallLo, out float fallHi, false);
            P.x = Mathf.Clamp(P.x + vx * dt, fallLo, fallHi);
            if (vy > 0)
            {
                foreach (var w in wins)
                {
                    if (!WindowAllowed(w.hwnd)) continue;
                    var r = w.rect;
                    if (P.x > r.l + HW * 0.5f && P.x < r.r - HW * 0.5f && P.y <= r.t && ny >= r.t && r.t > work.t + U)
                    {
                        platform = w.hwnd; platRect = r; P.y = r.t;
                        yield return Land();
                        yield break;
                    }
                }
                if (ny >= work.b) { P.y = work.b; yield return Land(); yield break; }
            }
            P.y = ny;
            Pose("front", "body_idle");
            rig.ForceClosed = vy < 0;
            yield return null;
        }
    }

    // ------------------------------------------------------------------ 睡覺（參考朵莉姆）：打呵欠 → 火焰床冒出來 → 跳上床側躺 → 拉被子 → 睡 1.5~3 分鐘
    FlameBed dbed;
    bool wakeReq;
    float bedL, bedT;
    Sprite emberSprite, zSprite;

    IEnumerator ActSleep()
    {
        if (platform != IntPtr.Zero) yield return ActJumpDown();
        kind = "sleep";
        wakeReq = false;
        if (!Care.D.sleeping) Care.Change(d => d.sleeping = true);
        Pose("front");
        rig.ForceClosed = true;
        Say("……睏。", 1.6f);
        yield return Wait(0.8f);
        if (dbed == null) dbed = new FlameBed(-10, -4);
        if (!dbed.Loaded) { yield return SleepStanding(); yield break; }
        float floor = P.y;
        bedL = Mathf.Clamp(P.x - FlameBed.W / 2f, work.l + 2, work.r - FlameBed.W - 2);
        bedT = floor - FlameBed.H;
        dbed.SetTopLeft(bedL, bedT);
        dbed.SetLying(false, 0);
        dbed.Show(true);
        for (int i = 0; i < 10; i++) Ember(new Vector2(bedL + Random.Range(10f, FlameBed.W - 10), floor - Random.Range(0f, 10f)));
        yield return Wait(0.35f);
        // 跳上床
        float x0 = P.x, cx = bedL + FlameBed.W / 2f;
        for (float e = 0; e < 0.5f; e += Time.deltaTime)
        {
            float p = e / 0.5f;
            P.x = Mathf.Lerp(x0, cx, p);
            P.y = floor - Mathf.Sin(Mathf.PI * p) * 34;
            Pose("front", "body_walk1");
            yield return null;
        }
        P = new Vector2(cx, floor);
        rig.Hidden = true;
        for (int f = 0; f <= 4; f++) { dbed.SetLying(true, f); yield return Wait(0.09f); }   // 把被子拉上來
        dbed.SetLying(true, 4);   // 鎖定蓋好（被子層在身體之上）
        float maxDur = Random.Range(90f, 180f), minDur = Mathf.Min(90f, maxDur), T = 0, zt = 0;
        while (T < maxDur && !wakeReq && Care.D.sleeping && !(T > minDur && Care.D.energy >= 100))
        {
            T += Time.deltaTime; zt += Time.deltaTime;
            dbed.SetLying(true, 4);   // 每幀維持被子蓋住，避免被其他邏輯蓋掉
            if (zt > 1.6f) { zt = 0; ZParticle(new Vector2(bedL + FlameBed.HeadX + 6, bedT + FlameBed.HeadY)); }
            yield return null;
        }
        Say(wakeReq ? "……？" : Lines.Wake(), 2f);
        for (int f = 4; f >= 0; f--) { dbed.SetLying(true, f); yield return Wait(0.08f); }   // 掀開被子
        rig.Hidden = false;
        rig.ForceClosed = false;
        dbed.SetLying(false, 0);
        // 下床
        for (float e = 0; e < 0.45f; e += Time.deltaTime)
        {
            float p = e / 0.45f;
            P.x = Mathf.Lerp(cx, x0, p);
            P.y = floor - Mathf.Sin(Mathf.PI * p) * 30;
            Pose("front", "body_walk1");
            yield return null;
        }
        P = new Vector2(x0, floor);
        for (int i = 0; i < 8; i++) Ember(new Vector2(bedL + Random.Range(10f, FlameBed.W - 10), floor - Random.Range(0f, 10f)));
        dbed.Show(false);
        bool slept = T > 20f;
        Care.Change(d => { d.sleeping = false; if (slept) d.energy += 30; });
        wakeReq = false;
        Pose("front");
        yield return Wait(0.3f);
    }

    /// <summary>床圖讀不到時的備案：站著打瞌睡。</summary>
    IEnumerator SleepStanding()
    {
        while (Care.D.sleeping && !wakeReq)
        {
            Pose("front"); rig.ForceClosed = true; rig.ShowZ = true;
            yield return null;
        }
        rig.ForceClosed = false; rig.ShowZ = false;
        if (Care.D.sleeping) Care.Change(d => d.sleeping = false);
    }

    /// <summary>動作被打斷（拖曳、選單指令）時把床收掉。</summary>
    void CleanupBed()
    {
        if (rig != null) { rig.Hidden = false; rig.ShowZ = false; rig.ForceClosed = false; }
        if (dbed != null && dbed.Loaded) dbed.Show(false);
    }

    void Ember(Vector2 p)
    {
        if (emberSprite == null) emberSprite = Pix.Sprite(Pix.Canvas(2, 2, set => { set(0, 0, Pix.C(255, 200, 80)); set(1, 0, Pix.C(255, 120, 40)); set(0, 1, Pix.C(255, 120, 40)); set(1, 1, Pix.C(200, 50, 30)); }), new Vector2(0.5f, 0.5f));
        var sr = Pix.Make("ember", emberSprite, 13);
        sr.transform.position = new Vector3(Mathf.Round(p.x), -Mathf.Round(p.y), 0);
        hearts.Add((sr, Random.Range(0.4f, 0.8f)));
    }

    void ZParticle(Vector2 p)
    {
        if (zSprite == null) zSprite = Pix.Sprite(Pix.Zzz(), new Vector2(0.5f, 0.5f));
        var sr = Pix.Make("z", zSprite, 13);
        sr.transform.position = new Vector3(Mathf.Round(p.x), -Mathf.Round(p.y), 0);
        hearts.Add((sr, 2f));
    }

    /// <summary>每 5 秒存一次養成數值（扣掉經過的時間）；房間改了數值就重新讀。</summary>
    void UpdateCare(float dt)
    {
        careT += dt;
        if (careT > 5f || Care.ChangedOnDisk())
        {
            careT = 0;
            Care.Load();
            Care.Save();
        }
        if (Care.D.sleeping && (kind == "idle" || kind == "walk" || kind == "spin") && P.y >= Floor - 1 && !dragging) Run(ActSleep());
        if (pendingSpinT > 0 && Time.time > pendingSpinT)
        {
            pendingSpinT = -1;
            if (Care.D.sleeping) { if (kind == "sleep") wakeReq = true; else Say(Lines.Mutter(Care.D)); }
            else if (kind != "fall") Clicked();   // 點一下：摸摸頭，她會回話（參考朵莉姆）
        }
    }

    // ------------------------------------------------------------------ 長槍：邊走邊扔龍鱗長槍，落地再走過去撿
    IEnumerator ActThrow()
    {
        if (!Care.D.spear || spearSprites.Count == 0 || P.y < Floor - 1 || Care.D.sleeping) yield break;
        if (spear != SpearState.Back) yield break;
        kind = "throw";
        MoveXBounds(out float lo, out float hi, true);
        lo += 30 - HW; hi -= 30 - HW;
        int dir = (hi - P.x) > (P.x - lo) ? 1 : -1;
        float space = dir > 0 ? hi - P.x : P.x - lo;
        float dist = Mathf.Min(Random.Range(220f, 360f), space - 20);
        if (dist < 80) { yield return ActIdle(1f); yield break; }
        spearDir = dir;
        spearFloor = Floor;
        spearG = 1100f;
        const float T = 0.8f;
        float phase = 0;

        // 視窗暫時放大，涵蓋整條拋物線（之後會隨她走動再擴）
        var start = new Vector2(P.x + dir * 20, P.y - 90);
        var land = new Vector2(P.x + dir * dist, spearFloor - 30);
        float vy0 = (land.y - start.y - 0.5f * spearG * T * T) / T;
        float apex = start.y - (vy0 < 0 ? vy0 * vy0 / (2 * spearG) : 0);
        float l = Mathf.Min(P.x - 60, land.x - 80), r = Mathf.Max(P.x + 60, land.x + 80);
        bigRect = new Win32.RECT { l = Mathf.FloorToInt(l), r = Mathf.CeilToInt(r), t = Mathf.FloorToInt(Mathf.Min(P.y - 120, apex - 70)), b = Mathf.CeilToInt(P.y + PetRig.FeetPad + 2) };
        bigActive = true;

        // 邊走邊舉槍
        spear = SpearState.Raised;
        spearAng = 15; spearFlip = dir < 0;
        for (float e = 0; e < 0.42f; e += Time.deltaTime)
        {
            WalkStep(dir, ref phase);
            spearPos = new Vector2(P.x - dir * (10 + e * 10), P.y - 88 - rig.Lift);
            ExpandThrowBounds();
            yield return null;
        }

        // 邊走邊扔出去；飛行物理在 UpdateSpear
        start = new Vector2(P.x + dir * 20, P.y - 90);
        spear = SpearState.Flying;
        spearPos = start;
        spearVel = new Vector2(dir * dist / T, vy0);
        SayMaybe(Lines.Throw(), 0.8f);
        while (spear == SpearState.Flying)
        {
            WalkStep(dir, ref phase);
            ExpandThrowBounds();
            yield return null;
        }

        // 落地後繼續朝槍走去撿（不呆站）
        float tipX = spearPos.x + (dir > 0 ? 1 : -1) * Mathf.Cos(spearAng * Mathf.Deg2Rad) * SpearHalf;
        float target = Mathf.Clamp(tipX - dir * 12, lo, hi);
        kind = "throw";
        while (Mathf.Abs(target - P.x) > 4)
        {
            int d = target > P.x ? 1 : -1;
            if (!WalkStep(d, ref phase)) break;
            ExpandThrowBounds();
            yield return null;
        }
        Pose(dir > 0 ? "right" : "left", "body_walk1");
        yield return Wait(0.15f);
        spear = SpearState.Back;
        bigActive = false;
        Pose("front");
        yield return ActSpin(1);
    }

    /// <summary>可見窗都放大時：旋轉業火鐮打還原鈕，縮成可設定大小後再爬上去。</summary>
    IEnumerator ActRestoreClimb()
    {
        if (platform != IntPtr.Zero) yield break;
        if (!Care.D.spear || spearSprites.Count == 0)
        {
            Say(Lines.NeedSpearRestore(), 2.8f);
            yield break;
        }
        if (!WindowScanner.TryTopMaximized(PetXi, PetYi, out var top, !HomeOnly)) { yield return ActIdle(1f); yield break; }
        IntPtr hwnd = top.hwnd;
        Say(Lines.FoundMaximized(WindowScanner.ExeName(hwnd)), 2.4f);
        yield return Wait(0.7f);
        var rc = WindowScanner.GetRect(hwnd);
        if (rc == null) yield break;
        spearAim = WindowScanner.RestoreButton(rc.Value);

        kind = "restore";
        CoverRestoreThrow(spearAim);

        Pose(spearAim.x >= P.x ? "right" : "left");
        spear = SpearState.Raised;
        spearRestoreShot = true;
        spearSpin = 0;
        spearAng = 45; spearFlip = spearAim.x < P.x;
        for (float e = 0; e < 0.38f; e += Time.deltaTime)
        {
            spearPos = new Vector2(P.x, P.y - 88 - rig.Lift);
            yield return null;
        }

        var start = new Vector2(P.x, P.y - 90);
        float dist = Vector2.Distance(start, spearAim);
        float T = Mathf.Clamp(dist / 420f, 0.75f, 1.45f);
        float arc = Mathf.Clamp(dist * 0.16f, 36f, 150f);
        spearPos = start;
        spearDir = spearAim.x >= P.x ? 1 : -1;
        spear = SpearState.Flying;
        Say(Lines.RestoreThrow(), 2.4f);
        float fly = 0;
        while (fly < T)
        {
            fly += Time.deltaTime;
            float u = Mathf.Clamp01(fly / T);
            spearPos = Vector2.Lerp(start, spearAim, u);
            spearPos.y -= Mathf.Sin(u * Mathf.PI) * arc;
            yield return null;
        }
        spearPos = spearAim;
        spear = SpearState.Stuck;
        yield return Wait(0.12f);

        var shrunk = WindowScanner.ShrinkMaximized(hwnd);
        Win32.SetForegroundWindow(hwnd);
        yield return Wait(0.18f);
        spear = SpearState.Back;
        spearRestoreShot = false;
        bigActive = false;
        if (shrunk == null)
        {
            Say("……這個窗不肯縮小。", 2.6f);
            yield break;
        }
        for (int i = 0; i < 12; i++)
        {
            var now = WindowScanner.GetRect(hwnd);
            if (now != null && !Win32.IsZoomed(hwnd) && now.Value.t >= desk.t + U * 1.05f) break;
            yield return null;
        }
        Say(Lines.RestoreHit(), 2.6f);
        yield return Wait(0.2f);
        yield return ActClimb(hwnd, false);
    }

    void CoverRestoreThrow(Vector2 aim)
    {
        int pad = 110;
        int l = Mathf.FloorToInt(Mathf.Min(P.x, aim.x) - pad);
        int r = Mathf.CeilToInt(Mathf.Max(P.x, aim.x) + pad);
        int t = Mathf.FloorToInt(Mathf.Min(P.y - 140, aim.y) - pad - 160);
        int b = Mathf.CeilToInt(Mathf.Max(P.y + PetRig.FeetPad + 8, aim.y) + pad);
        l = Mathf.Max(l, desk.l); t = Mathf.Max(t, desk.t);
        r = Mathf.Min(r, desk.r); b = Mathf.Min(b, desk.b);
        if (r - l < DesktopWindow.DefaultW) { int mid = (l + r) / 2; l = mid - DesktopWindow.DefaultW / 2; r = l + DesktopWindow.DefaultW; }
        if (b - t < DesktopWindow.DefaultH) { int mid = (t + b) / 2; t = mid - DesktopWindow.DefaultH / 2; b = t + DesktopWindow.DefaultH; }
        bigRect = new Win32.RECT { l = l, t = t, r = r, b = b };
        bigActive = true;
    }

    void ExpandThrowBounds()
    {
        if (!bigActive || spearRestoreShot) return;
        bigRect.l = Mathf.Min(bigRect.l, Mathf.FloorToInt(Mathf.Min(P.x, spearPos.x) - 90));
        bigRect.r = Mathf.Max(bigRect.r, Mathf.CeilToInt(Mathf.Max(P.x, spearPos.x) + 90));
        bigRect.t = Mathf.Min(bigRect.t, Mathf.FloorToInt(Mathf.Min(P.y - 120, spearPos.y - 90)));
        bigRect.b = Mathf.Max(bigRect.b, Mathf.CeilToInt(Mathf.Max(P.y, spearPos.y) + PetRig.FeetPad + 4));
    }

    void AbortThrow()
    {
        if (spear != SpearState.Back) spear = SpearState.Back;
        spearRestoreShot = false;
        bigActive = false;
    }

    void UpdateSpear(float dt)
    {
        if (spearSr == null) return;
        // 飛行中每幀推進拋物線（邊走邊扔時動作協程只管走路）
        if (spear == SpearState.Flying)
        {
            dt = Mathf.Min(dt, 0.05f);
            if (spearRestoreShot)
            {
                spearSpin += 540f * dt;
                int step = ((int)(spearSpin / 15f) % 13 + 13) % 13;
                spearAng = -90 + step * 15;
                spearFlip = ((int)(spearSpin / 180f) & 1) == 1;
            }
            else
            {
                spearVel.y += spearG * dt;
                spearPos += spearVel * dt;
                float ang = Mathf.Atan2(-spearVel.y, Mathf.Abs(spearVel.x)) * Mathf.Rad2Deg;
                spearAng = Mathf.Clamp(Mathf.RoundToInt(ang / 15f) * 15, -90, 90);
                spearFlip = spearDir < 0;
                float tipY = spearPos.y - Mathf.Sin(spearAng * Mathf.Deg2Rad) * SpearHalf;
                if (spearVel.y > 0 && tipY >= spearFloor + 3)
                {
                    spearPos.y -= tipY - (spearFloor + 3);
                    spear = SpearState.Stuck;
                }
                else if (spearPos.y > spearFloor + 240) spear = SpearState.Stuck;
            }
            ExpandThrowBounds();
        }

        bool show = Care.D.spear && spearSprites.Count > 0 && !rig.Hidden;
        spearSr.enabled = show;
        if (!show) return;
        Vector2 pos;
        if (spear == SpearState.Back)
        {
            // 斜背在背後：槍頭朝上，面向左時左右翻
            bool left = rig.View == "left" || rig.View == "left45";
            spearAng = 45; spearFlip = left;
            pos = new Vector2(P.x + (left ? 4 : -4), P.y - 58 - rig.Lift);
            spearSr.sortingOrder = rig.View == "back" ? 8 : -1;
        }
        else if (spear == SpearState.Raised)
        {
            pos = spearPos;
            spearSr.sortingOrder = 9;
        }
        else
        {
            pos = spearPos;
            spearSr.sortingOrder = 9;
        }
        if (spearSprites.TryGetValue(spearAng, out var s)) spearSr.sprite = s;
        spearSr.flipX = spearFlip;
        spearSr.transform.position = new Vector3(Mathf.Round(pos.x), -Mathf.Round(pos.y), 0);
    }

    Vector2 bubbleCachedSize;
    int stickyWx = int.MinValue, stickyWy = int.MinValue; // 黏窗：只搬窗不改大小，避免 SetResolution 甩到螢幕中央

    /// <summary>視窗從一開始就罩住整個虛擬桌面。換螢幕時不搬窗、不改解析度，避免白底閃一下。</summary>
    void PlaceWindow()
    {
        int ww = Mathf.Max(1, desk.W), wh = Mathf.Max(1, desk.H);
        int wx = desk.l, wy = desk.t;
        DesktopWindow.Place(wx, wy, ww, wh);
        // 實際客戶區可能比虛擬桌面大。相機若仍用桌面高，畫面會被拉長，腳會陷進工作列。
        int ox = wx, oy = wy, cw = ww, ch = wh;
        if (Win32.TryClientOnScreen(DesktopWindow.Hwnd, out var client))
        {
            ox = client.l; oy = client.t;
            cw = Mathf.Max(1, client.W); ch = Mathf.Max(1, client.H);
        }
        stickyWx = ox; stickyWy = oy;
        curWx = ox; curWy = oy;
        if (cam != null)
        {
            cam.orthographicSize = ch / 2f;
            cam.aspect = cw / (float)ch;
            cam.transform.position = new Vector3(ox + cw / 2f, -(oy + ch / 2f), -10);
        }
        transform.position = new Vector3(Mathf.Round(P.x), -(Mathf.Round(P.y) + PetRig.FeetPad), 0);
    }

    // ------------------------------------------------------------------ 摸頭
    readonly PatDetector pat = new PatDetector();
    float patT, patSaveT;
    Sprite heartSprite;
    readonly List<(SpriteRenderer sr, float life)> hearts = new List<(SpriteRenderer, float)>();

    void Patted()
    {
        if (Care.D.sleeping) return;
        if (patT <= 0) { stack.Clear(); AbortThrow(); rig.Lift = 0; }
        patT = 0.9f;
        if (Time.time > patSaveT) { patSaveT = Time.time + 1.5f; string pl = Lines.Pat(); Say(pl, 2.2f); Care.Change(d => { d.mood += 2; d.say = pl; }); }
        if (heartSprite == null) heartSprite = Pix.Sprite(Pix.Heart(), new Vector2(0.5f, 0.5f));
        var sr = Pix.Make("heart", heartSprite, 12);
        sr.transform.position = new Vector3(Mathf.Round(P.x + Random.Range(-14, 14)), -Mathf.Round(P.y - 108), 0);
        hearts.Add((sr, 0.8f));
    }

    // ------------------------------------------------------------------ 吃祭品：薑餅人餅乾從天上掉下來，她走過去撿起來吃掉
    Sprite cookieSprite;
    IEnumerator ActEat()
    {
        kind = "eat";
        if (cookieSprite == null) cookieSprite = Pix.Load("Ayayo/items/cookie", new Vector2(0.5f, 0f));
        int dir = P.x < (work.l + work.r) / 2f ? 1 : -1;
        float floor = P.y, cx = P.x + dir * 44;
        var ck = Pix.Make("cookie", cookieSprite, 9);
        float cy = floor - 170;
        Pose("front", "body_idle", true);
        while (cy < floor)   // 掉下來
        {
            cy = Mathf.Min(floor, cy + 260 * Time.deltaTime);
            ck.transform.position = new Vector3(Mathf.Round(cx), -Mathf.Round(cy), 0);
            yield return null;
        }
        for (int i = 0; i < 4; i++) Ember(new Vector2(cx + Random.Range(-6f, 6f), floor - 2));
        yield return ActWalk(dir, 30);
        kind = "eat";
        Pose("front", "body_walk1");   // 彎腰撿
        yield return Wait(0.25f);
        Pose("front");
        string line = Care.Feed();
        for (int bite = 0; bite < 3; bite++)   // 捧到嘴邊一口一口吃
        {
            ck.transform.position = new Vector3(Mathf.Round(P.x), -Mathf.Round(P.y - 58), 0);
            ck.transform.localScale = Vector3.one;
            rig.ForceClosed = bite % 2 == 0;
            yield return Wait(0.35f);
            Ember(new Vector2(P.x + Random.Range(-4f, 4f), P.y - 56));
            rig.ForceClosed = false;
            yield return Wait(0.2f);
        }
        Destroy(ck.gameObject);
        Say(line, 2.4f);
        Clicked();
        yield return Wait(0.4f);
    }

    // ------------------------------------------------------------------ 業火：跺一下腳，地板燃起火焰（取代種花）
    readonly List<(SpriteRenderer sr, float life, int seed)> floorFires = new List<(SpriteRenderer, float, int)>();
    Sprite[] fireFrames;
    IEnumerator ActIgnite()
    {
        kind = "ignite";
        Pose("front");
        rig.Lift = 4; yield return Wait(0.12f);
        rig.Lift = 0; yield return Wait(0.08f);
        if (fireFrames == null)
        {
            fireFrames = new Sprite[3];
            for (int f = 0; f < 3; f++)
            {
                int ff = f;
                fireFrames[f] = Pix.Sprite(Pix.Canvas(9, 14, set =>
                {
                    Color32[] c = { Pix.C(255, 248, 200), Pix.C(255, 214, 96), Pix.C(255, 146, 40), Pix.C(224, 64, 22), Pix.C(136, 22, 22) };
                    int h = 11 + (ff == 1 ? 2 : 0);
                    for (int y = 0; y < h; y++)
                    {
                        float k = y / (float)h;
                        int half = Mathf.RoundToInt(4 * Mathf.Pow(1 - k, 0.75f));
                        int sway = (ff == 2 && k > 0.5f) ? 1 : 0;
                        for (int dx = -half; dx <= half; dx++)
                            set(4 + dx + sway, 13 - y, c[Mathf.Min(4, (int)(Mathf.Abs(dx) / (half + 0.01f) * 2f + k * 2.4f))]);
                    }
                }), new Vector2(0.5f, 0f));
            }
        }
        SayMaybe(Lines.Pick("燃燒吧。", "業火，顯現。", "……地板有點冷，暖一下。"), 0.7f);
        for (int i = 0; i < 7; i++)
        {
            float x = P.x + (i - 3) * 14 + Random.Range(-3f, 3f);
            var sr = Pix.Make("floorfire", fireFrames[0], 11);
            sr.transform.position = new Vector3(Mathf.Round(x), -Mathf.Round(P.y), 0);
            floorFires.Add((sr, Random.Range(6f, 9f), i));
            yield return Wait(0.05f);
        }
        yield return ActIdle(1.2f);
    }

    void UpdateFloorFires(float dt)
    {
        for (int i = floorFires.Count - 1; i >= 0; i--)
        {
            var (sr, life, seed) = floorFires[i];
            life -= dt;
            if (life <= 0) { Destroy(sr.gameObject); floorFires.RemoveAt(i); continue; }
            sr.sprite = fireFrames[((int)(t * 8) + seed) % 3];
            sr.color = new Color(1, 1, 1, Mathf.Clamp01(life / 1.2f));
            floorFires[i] = (sr, life, seed);
        }
    }

    /// <summary>點一下：歪頭、冒愛心、回一句話，心情 +1（參考朵莉姆：點一下 = 摸摸頭）。</summary>
    void Clicked()
    {
        if (patT <= 0) { stack.Clear(); AbortThrow(); rig.Lift = 0; }
        patT = 0.6f;
        Say(Lines.Pick(Lines.Click(), Lines.Mutter(Care.D)), 2.4f);
        Care.Change(d => d.mood += 1);
        if (heartSprite == null) heartSprite = Pix.Sprite(Pix.Heart(), new Vector2(0.5f, 0.5f));
        var sr = Pix.Make("heart", heartSprite, 12);
        sr.transform.position = new Vector3(Mathf.Round(P.x), -Mathf.Round(P.y - 112), 0);
        hearts.Add((sr, 0.8f));
    }

    void PatPose(float dt)
    {
        patT -= dt;
        kind = "pat";
        Pose("front");
        rig.ForceClosed = true;
        rig.Blush = true;
        rig.Head = new Vector2Int(cursor.x > P.x ? 1 : -1, 1);   // 頭往手的方向歪
        if (patT <= 0) { rig.ForceClosed = false; rig.Blush = false; kind = "idle"; stack.Clear(); }
    }

    void UpdateHearts(float dt)
    {
        for (int i = hearts.Count - 1; i >= 0; i--)
        {
            var (sr, life) = hearts[i];
            life -= dt;
            sr.transform.position += new Vector3(0, 24 * dt, 0);
            if (life <= 0) { Destroy(sr.gameObject); hearts.RemoveAt(i); } else hearts[i] = (sr, life);
        }
    }

    IEnumerator Land()
    {
        rig.ForceClosed = false;
        Pose("front", "body_walk1");
        yield return Wait(0.12f);
        Pose("front");
        yield return Wait(0.2f);
    }

    IEnumerator Wait(float s)
    {
        for (float e = 0; e < s; e += Time.deltaTime) yield return null;
    }

    // ------------------------------------------------------------------ 每格更新
    /// <summary>站著的視窗被拖動就跟著移動；被關掉、縮小就掉下來。</summary>
    void UpdatePlatform()
    {
        if (platform == IntPtr.Zero || dragging) return;
        var rc = WindowScanner.GetRect(platform);
        if (Win32.IsZoomed(platform))
        {
            platform = IntPtr.Zero;
            Say(Lines.MaximizedOnTop(), 2.8f);
            Run(ActFall(0, 0));
            return;
        }
        if (rc == null || rc.Value.W < 2 * HW || rc.Value.t < work.t + 0.5f * U || rc.Value.t > work.b - 10)
        {
            platform = IntPtr.Zero;
            Run(ActFall(0, 0));
            return;
        }
        var r = rc.Value;
        P.x += r.l - platRect.l;
        P.y += r.t - platRect.t;
        platRect = r;
    }

    /// <summary>視線和頭跟著滑鼠。</summary>
    void UpdateLook()
    {
        if (patT > 0) return;   // 摸頭時頭往手的方向歪，不跟滑鼠
        rig.Head = Vector2Int.zero;
        rig.Iris = Vector2Int.zero;
        if (!lookOn || !lookActive || dragging) { lookView = null; return; }
        var eye = PetRig.EyePos.TryGetValue(rig.View, out var ep) ? ep : new Vector2Int(60, 40);
        float ex = P.x - 60 * Z + eye.x * Z;
        float ey = P.y - (120 - PetRig.FeetPad) * Z + eye.y * Z;
        float dx = cursor.x - ex, dy = cursor.y - ey;
        int ix = Mathf.Abs(dx) > 6 * Z ? (int)Mathf.Sign(dx) : 0;
        int iy = Mathf.Abs(dy) > 10 * Z ? (int)Mathf.Sign(dy) : 0;
        // 側面走路時只能往前看
        if (rig.View == "right" && ix < 0) ix = 0;
        if (rig.View == "left" && ix > 0) ix = 0;
        rig.Iris = new Vector2Int(ix, iy);
        rig.Head = new Vector2Int(Mathf.Abs(dx) > 40 * Z ? ix : 0, Mathf.Abs(dy) > 50 * Z ? iy : 0);
        if (kind == "idle")
        {
            // 滑鼠離很遠時，頭轉向斜側（有遲滯，不會一直抖）
            float enter = 0.9f * U, leave = 0.6f * U;
            if (lookView == "left45" && dx < -leave) { }
            else if (lookView == "right45" && dx > leave) { }
            else if (dx < -enter) lookView = "left45";
            else if (dx > enter) lookView = "right45";
            else lookView = null;
        }
        else lookView = null;
    }

    // ------------------------------------------------------------------ 滑鼠：拖曳、點擊、右鍵選單
    /// <summary>寬鬆可點區域（不依賴像素），拖曳才抓得到。</summary>
    static bool SoftHit(int lx, int ly) => lx >= 18 && lx <= 102 && ly >= 0 && ly <= 125;

    void HandleMouse(float dt)
    {
        bool l = Win32.Down(Win32.VK_LBUTTON), r = Win32.Down(Win32.VK_RBUTTON), m = Win32.Down(Win32.VK_MBUTTON);
        int z = Z;
        int lx = Mathf.FloorToInt((cursor.x - (P.x - 60 * z)) / z);
        int ly = Mathf.FloorToInt((cursor.y - (P.y - (120 - PetRig.FeetPad) * z)) / z);
        bool over = rig.Hidden && dbed != null
            ? dbed.Contains(cursor)
            : (rig.HitTest(lx, ly) || SoftHit(lx, ly));
        if (menuOpen)
        {
            HandlePetMenu(l, r);
            lWas = l; rWas = r; mWas = m;
            lastCursor = cursor;
            return;
        }
        // 按住／拖曳期間絕不可穿透，否則抓不起來
        bool wantCt = !over && !dragging && !pressOnPet;
        if (wantCt != clickThroughTarget)
        {
            clickThroughTarget = wantCt;
            // 進入立刻可點；離開稍等再穿透（減少閃框）
            clickThroughDelay = wantCt ? 0.14f : 0f;
        }
        if (clickThroughDelay > 0f) clickThroughDelay -= dt;
        else DesktopWindow.SetClickThrough(clickThroughTarget);
        // 摸頭：滑鼠在頭上來回移動
        bool onHead = over && ly < 50 && lx > 30 && lx < 90 && !l && !r;
        if (pat.Rub(cursor, onHead, dt)) Patted();

        if (l && !lWas && over)
        {
            pressOnPet = true;
            pressPos = cursor;
            dragOff = P - cursor;
            clickThroughTarget = false;
            clickThroughDelay = 0f;
            DesktopWindow.SetClickThrough(false);
        }
        if (pressOnPet && l && !dragging && (cursor - pressPos).magnitude > 3 * z)
        {
            dragging = true;
            if (kind == "sleep") { CleanupBed(); wakeReq = false; if (Care.D.sleeping) Care.Change(d => d.sleeping = false); kind = "drag"; }
            SayMaybe(Lines.Dragged(), 0.6f);
            AbortThrow();
            platform = IntPtr.Zero;
            stack.Clear();
            rig.Lift = 0;
            stayStill = true; // 一拖就改為手動定位
        }
        if (dragging)
        {
            P = cursor + dragOff;
            // 夾在虛擬桌面內，可拖到副螢幕，也不會拖出所有螢幕
            P.x = Mathf.Clamp(P.x, desk.l + HW, desk.r - HW);
            P.y = Mathf.Clamp(P.y, desk.t + 40, desk.b + 8);
            throwV = Vector2.Lerp(throwV, (cursor - lastCursor) / Mathf.Max(dt, 1e-3f), 0.3f);
            Pose("front", "body_walk" + ((int)(t * 6) % 4 == 0 ? 1 : 3));
            rig.ForceClosed = true;
        }
        if (!l && lWas && pressOnPet)
        {
            if (dragging)
            {
                dragging = false;
                rig.ForceClosed = false;
                stayStill = true;
                Care.Change(d => d.allowWander = false);
                // 輕輕放下；不要大力彈射造成亂跳
                float vx = Mathf.Clamp(throwV.x, -400, 400);
                float vy = Mathf.Clamp(throwV.y, -200, 600);
                if (P.y >= Floor - 2) { P.y = Floor; Run(ActIdle(99f)); }
                else Run(ActFall(vx, vy));
            }
            else if (Time.time - lastClickT < 0.35f) { pendingSpinT = -1; lastClickT = -9; Launcher.Room(); }   // 雙擊：開房間
            else { lastClickT = Time.time; pendingSpinT = Time.time + 0.36f; }                                    // 點一下：轉一圈
            pressOnPet = false;
        }
        if (m && !mWas && over && kind != "fall" && !Care.D.sleeping) Run(ActSpin(2));
        if (r && !rWas && over) ShowMenu();
        lWas = l; rWas = r; mWas = m;
        lastCursor = cursor;
    }

    // ------------------------------------------------------------------ 自繪右鍵選單：開／開始用綠色，關用灰色，退下用紅色
    bool menuOpen;
    int curWx, curWy;
    readonly List<(int id, string label)> menuItems = new List<(int, string)>();
    Rect menuRect;
    int menuHover = -1, menuPress = -1;
    const float MenuRowH = 22f, MenuPad = 8f;
    static readonly Color MenuOn = new Color(0.42f, 0.95f, 0.48f);
    static readonly Color MenuOff = new Color(0.62f, 0.58f, 0.56f);
    static readonly Color MenuQuit = new Color(1f, 0.38f, 0.36f);
    static readonly Color MenuText = new Color(0.93f, 0.87f, 0.81f);
    GUIStyle menuLabel;

    void ShowMenu()
    {
        if (menuOpen) return;
        menuItems.Clear();
        menuItems.Add((20, "前往永劫焚獄"));
        menuItems.Add((21, "獻上祭品"));
        menuItems.Add((22, "業火淨身"));
        menuItems.Add((25, "燃起業火"));
        menuItems.Add((23, Care.D.sleeping ? "甦醒" : "沉眠"));
        menuItems.Add((24, "試煉：龍鱗彈幕"));
        menuItems.Add((30, Care.D.spear ? "收起業火鐮" : "背負業火鐮"));
        if (Care.D.spear) menuItems.Add((31, "投擲業火鐮"));
        menuItems.Add((1, "迴旋"));
        menuItems.Add((2, platform != IntPtr.Zero ? "躍下" : "攀上窗沿"));
        menuItems.Add((3, "漫步"));
        menuItems.Add((5, stayStill ? "恢復遊蕩" : "停止移動"));
        menuItems.Add((4, lookOn ? "停止視線追隨" : "視線追隨"));
        menuItems.Add((41, Care.D.menuRestore ? "選單砸鐮：開" : "選單砸鐮：關"));
        menuItems.Add((42, Care.D.wanderRestore ? "遊蕩砸鐮：開" : "遊蕩砸鐮：關"));
        menuItems.Add((43, Care.D.lockMonitor ? "鎖定螢幕：開" : "鎖定螢幕：關"));
        bool bootOn = Care.D.autostart || AutoStart.IsEnabled;
        menuItems.Add((40, bootOn ? "開機啟動：開" : "開機啟動：關"));
        menuItems.Add((99, "退下"));

        int longest = 4;
        foreach (var item in menuItems) longest = Mathf.Max(longest, item.label.Length);
        float w = Mathf.Clamp(longest * 13f + 28f, 156f, 220f);
        float h = MenuPad * 2f + menuItems.Count * MenuRowH;
        float x = cursor.x - curWx;
        float y = cursor.y - curWy;
        // 副螢幕比主螢幕矮。用整個視窗高度限位時，選單下半會掉出副螢幕。
        var area = Win32.WorkAreaAt(Mathf.RoundToInt(cursor.x), Mathf.RoundToInt(cursor.y));
        float left = area.l - curWx + 4f;
        float top = area.t - curWy + 4f;
        float right = area.r - curWx - 4f;
        float bottom = area.b - curWy - 4f;
        if (x + w > right) x = right - w;
        if (y + h > bottom) y = bottom - h;
        if (x < left) x = left;
        if (y < top) y = top;
        menuRect = new Rect(x, y, w, h);
        menuHover = -1;
        menuPress = -1;
        menuOpen = true;
        clickThroughTarget = false;
        clickThroughDelay = 0f;
        DesktopWindow.SetClickThrough(false);
        if (DesktopWindow.Hwnd != System.IntPtr.Zero)
            Win32.SetForegroundWindow(DesktopWindow.Hwnd);
    }

    Color MenuColor(int id)
    {
        bool bootOn = Care.D.autostart || AutoStart.IsEnabled;
        switch (id)
        {
            case 99: return MenuQuit;
            case 3: return MenuOn;
            case 5: return stayStill ? MenuOn : MenuOff;
            case 4: return lookOn ? MenuOn : MenuOff;
            case 30: return Care.D.spear ? MenuOff : MenuOn;
            case 41: return Care.D.menuRestore ? MenuOn : MenuOff;
            case 42: return Care.D.wanderRestore ? MenuOn : MenuOff;
            case 43: return Care.D.lockMonitor ? MenuOn : MenuOff;
            case 40: return bootOn ? MenuOn : MenuOff;
            default: return MenuText;
        }
    }

    int MenuIndexAt(Vector2 screen)
    {
        float lx = screen.x - curWx, ly = screen.y - curWy;
        if (!menuRect.Contains(new Vector2(lx, ly))) return -1;
        int i = Mathf.FloorToInt((ly - menuRect.y - MenuPad) / MenuRowH);
        if (i < 0 || i >= menuItems.Count) return -1;
        return i;
    }

    void CloseMenu()
    {
        menuOpen = false;
        menuHover = -1;
        menuPress = -1;
        rWas = true;
    }

    void HandlePetMenu(bool l, bool r)
    {
        clickThroughTarget = false;
        clickThroughDelay = 0f;
        DesktopWindow.SetClickThrough(false);
        menuHover = MenuIndexAt(cursor);
        if (Win32.Down(0x1B)) { CloseMenu(); return; }
        if (l && !lWas)
        {
            if (menuHover >= 0) menuPress = menuHover;
            else CloseMenu();
            return;
        }
        if (!l && lWas && menuPress >= 0)
        {
            int pick = menuPress;
            menuPress = -1;
            if (pick == menuHover && pick < menuItems.Count)
            {
                int id = menuItems[pick].id;
                CloseMenu();
                Exec(id);
            }
        }
        if (r && !rWas) CloseMenu();
    }

    void DrawPetMenu()
    {
        if (!menuOpen) return;
        if (menuLabel == null)
        {
            menuLabel = new GUIStyle(DemonUI.Meta)
            {
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Overflow,
                wordWrap = false,
                fontSize = 12
            };
            menuLabel.normal.textColor = Color.white;
        }
        GUI.Box(menuRect, GUIContent.none, DemonUI.MiniPanel);
        for (int i = 0; i < menuItems.Count; i++)
        {
            var row = new Rect(menuRect.x + 6f, menuRect.y + MenuPad + i * MenuRowH, menuRect.width - 12f, MenuRowH);
            if (i == menuHover) GUI.Box(row, GUIContent.none, DemonUI.MiniItem);
            var old = GUI.color;
            GUI.color = MenuColor(menuItems[i].id);
            GUI.Label(new Rect(row.x + 8f, row.y, row.width - 10f, row.height), UiText.Clean(menuItems[i].label), menuLabel);
            GUI.color = old;
        }
    }

    void OnGUI()
    {
        DemonUI.Init();
        DrawPetMenu();
        if (bubbleT <= 0 || string.IsNullOrEmpty(bubbleText)) return;
        var bs = DemonUI.BubbleSize(bubbleText, DemonUI.MiniText, Mathf.Min(320f, Screen.width - 8f), 18f, 16f, 40f, 22f);
        float bw = bs.x, bh = bs.y;
        float cx = Mathf.Round(P.x) - curWx, top = Mathf.Round(P.y) - 120 + 6 - curWy - bh;
        float bx = Mathf.Clamp(cx - bw / 2, 2, Screen.width - bw - 2);
        float by = Mathf.Clamp(top, 2, Screen.height - bh - 2);
        var br = new Rect(Mathf.Round(bx), Mathf.Round(by), Mathf.Round(bw), Mathf.Round(bh));
        GUI.Box(br, GUIContent.none, DemonUI.MiniPanel);
        var old = GUI.color;
        if (bubbleT < 0.4f) GUI.color = new Color(1, 1, 1, bubbleT / 0.4f);
        GUI.Label(new Rect(br.x + 8, br.y + 6, br.width - 16, br.height - 10), bubbleText, DemonUI.MiniText);
        GUI.color = old;
    }

    void Exec(int cmd)
    {
        switch (cmd)
        {
            case 1: if (!Care.D.sleeping) { Run(ActSpin(2)); Say(Lines.Spin()); } break;
            case 2:
                if (platform != IntPtr.Zero) Run(ActJumpDown());
                else if (HasClimbableWindow()) Run(ActClimb());
                else if (AllMaxForRestore())
                {
                    if (!Care.D.menuRestore) Say(Lines.RestoreOff(), 2.8f);
                    else if (!Care.D.spear || spearSprites.Count == 0)
                    {
                        if (WindowScanner.TryTopMaximized(PetXi, PetYi, out var topMax, !HomeOnly))
                            Say(Lines.FoundMaximized(WindowScanner.ExeName(topMax.hwnd)) + Lines.NeedSpearRestore(), 3.2f);
                        else Say(Lines.NeedSpearRestore(), 2.8f);
                    }
                    else Run(ActRestoreClimb());
                }
                else Say(Lines.FoundNone() + "……沒有可爬的窗。本王不爬空氣。", 2.8f);
                break;
            case 3:
                stayStill = false;
                Care.Change(d => d.allowWander = true);
                Run(ActWalk(0, 0));
                break;
            case 5:
                stayStill = !stayStill;
                Care.Change(d => d.allowWander = !stayStill);
                if (stayStill) { platform = IntPtr.Zero; stack.Clear(); Run(ActIdle(99f)); Say("……站著。不准推本王。", 2.6f); }
                else { stack.Clear(); Run(ActIdle(0.4f)); Say("……繼續巡邏。", 2.2f); }
                break;
            case 4: lookOn = !lookOn; break;
            case 20: Launcher.Room(); break;
            case 21: if (!Care.D.sleeping) Run(ActEat()); else Say(Care.Feed()); break;
            case 22: Say(Care.Bath()); Run(ActSpin(1)); break;
            case 23: if (Care.D.sleeping) { if (kind == "sleep") wakeReq = true; else Care.Change(d => d.sleeping = false); } else Run(ActSleep()); break;
            case 24: Launcher.Trial(); break;
            case 25: if (!Care.D.sleeping && platform == IntPtr.Zero) Run(ActIgnite()); break;
            case 26:
            {
                var t = Ending.Evaluate();
                Say($"【{t.name}】{t.blurb}", 4.5f);
                break;
            }
            case 30: Care.Change(d => d.spear = !d.spear); break;
            case 31: if (!Care.D.sleeping) { Run(ActThrow()); Say(Lines.Throw(), 1.8f); } break;
            case 41:
                Care.Change(d => d.menuRestore = !d.menuRestore);
                Say(Care.D.menuRestore ? "選單砸鐮已開啟。" : "選單砸鐮已關閉。", 2.6f);
                break;
            case 42:
                Care.Change(d => d.wanderRestore = !d.wanderRestore);
                Say(Care.D.wanderRestore ? "遊蕩砸鐮已開啟。" : "遊蕩砸鐮已關閉。", 2.6f);
                break;
            case 43:
                Care.Change(d => d.lockMonitor = !d.lockMonitor);
                Say(Care.D.lockMonitor ? "鎖定螢幕已開啟。自己不會跑去別的螢幕。" : "鎖定螢幕已關閉。可以自己走到別的螢幕。", 3.0f);
                break;
            case 40:
            {
                bool on = !(Care.D.autostart || AutoStart.IsEnabled);
                if (AutoStart.Set(on))
                {
                    Care.Change(d => d.autostart = on);
                    Say(on ? "開機啟動已開啟。登入就會召喚本王。" : "開機啟動已關閉。……本王才沒有失落。", 3.2f);
                }
                else Say("……啟動設定失敗。檢查權限。", 2.5f);
                break;
            }
            case 99: Application.Quit(); break;
        }
    }
}
