using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 試煉「龍鱗彈幕」：縱向彈幕射擊。Ayayo 往上飛，自動擲出光槍；
/// 先打倒成群的「鱗靈」，再擊破頭目「鱗獄魔核」。
/// 方向鍵 / WASD 移動（也可以用滑鼠帶），按住 Shift 低速並顯示判定點，X 或右鍵放「業火」清彈。
/// 畫布 270×360，2 倍顯示。座標：場地用左上原點、y 向下；畫面上 y = H - y。
/// </summary>
public class DanmakuGame : MonoBehaviour
{
    const int W = 270, H = 360, Zoom = 2;
    const float PlayerR = 2f, GrazeR = 11f;

    class Bullet { public SpriteRenderer sr; public Vector2 p, v; public float r, acc, spin; public bool grazed; }
    class Enemy { public SpriteRenderer sr; public Vector2 p, v; public float hp, t, fireT; public int kind; }
    class Shot { public SpriteRenderer sr; public Vector2 p; }

    // 物件池
    readonly List<Bullet> bullets = new List<Bullet>();
    readonly List<Enemy> enemies = new List<Enemy>();
    readonly List<Shot> shots = new List<Shot>();
    readonly Stack<SpriteRenderer> pool = new Stack<SpriteRenderer>();
    readonly List<(SpriteRenderer sr, float life, Vector2 v)> fx = new List<(SpriteRenderer, float, Vector2)>();

    Sprite sScale, sOrb, sBig, sShot, sSpirit, sBoss, sDot, sSpark, sHeart, herBack, herLeft, herRight;
    SpriteRenderer her, dot, bossSr, bgA, bgB, bombFx;
    Vector2 pos = new Vector2(W / 2f, H - 50);
    float t, fireT, invT, bombT, mouseIdle = 99, spawnT, scroll;
    int lives, bombs, score, graze, waveIdx;
    bool keyL, keyR, keyU, keyD, focus, over, cleared, reported;
    Vector2 mouse = new Vector2(-1, -1);

    // 頭目
    Enemy boss;
    float bossMax = 900, patT;
    int pattern;
    string bossLine = "";
    float bossLineT;

    void Start()
    {
        AppWindow.Setup(W, H, Zoom, Launcher.TrialTitle, this);
        Music.Play(true);
        Boot.MakeCamera(W, H, new Vector2(W / 2f, H / 2f), new Color(0.05f, 0.01f, 0.02f));
        var c = new Vector2(0.5f, 0.5f);
        var bg = Pix.Sprite(DrawBg(), new Vector2(0, 0));
        bgA = Pix.Make("bgA", bg, -10); bgB = Pix.Make("bgB", bg, -10);
        sScale = Pix.Sprite(ScaleBullet(), c);
        sOrb = Pix.Sprite(OrbBullet(), c);
        sBig = Pix.Sprite(BigScale(), c);
        sShot = Pix.Sprite(SpearShot(), c);
        sSpirit = Pix.Sprite(Spirit(), c);
        sBoss = Pix.Sprite(BossCore(), c);
        sDot = Pix.Sprite(HitDot(), c);
        sSpark = Pix.Sprite(SparkTex(), c);
        sHeart = Pix.Sprite(Pix.Heart(), c);
        herBack = Pix.Load("Ayayo/mini/back", c);
        herLeft = Pix.Load("Ayayo/mini/left45", c) ?? herBack;
        herRight = Pix.Load("Ayayo/mini/right45", c) ?? herBack;
        her = Pix.Make("Ayayo", herBack, 20);
        dot = Pix.Make("hit", sDot, 60);
        bombFx = Pix.Make("bomb", Pix.Sprite(Pix.Canvas(4, 4, s => Pix.Rect(s, 0, 0, 4, 4, Pix.C(255, 140, 40))), c), 50);
        bombFx.transform.position = new Vector3(W / 2f, H / 2f, 0);
        bombFx.transform.localScale = new Vector3(W / 4f + 2, H / 4f + 2, 1);
        bombFx.enabled = false;
        Restart();
    }

    void Restart()
    {
        foreach (var b in bullets) Free(b.sr); bullets.Clear();
        foreach (var e in enemies) Free(e.sr); enemies.Clear();
        foreach (var s in shots) Free(s.sr); shots.Clear();
        foreach (var f in fx) Free(f.sr); fx.Clear();
        if (bossSr != null) { Destroy(bossSr.gameObject); bossSr = null; }
        boss = null;
        pos = new Vector2(W / 2f, H - 50);
        t = 0; fireT = 0; invT = 2f; bombT = 0; spawnT = 1.2f; waveIdx = 0;
        lives = 3; bombs = 2; score = 0; graze = 0;
        over = cleared = reported = false;
        pattern = 0; patT = 0;
    }

    // ------------------------------------------------------------------ 池
    SpriteRenderer Get(Sprite s, int order)
    {
        var sr = pool.Count > 0 ? pool.Pop() : Pix.Make("o", s, order);
        sr.sprite = s; sr.sortingOrder = order; sr.color = Color.white; sr.enabled = true;
        sr.transform.localScale = Vector3.one; sr.transform.rotation = Quaternion.identity;
        return sr;
    }
    void Free(SpriteRenderer sr) { sr.enabled = false; pool.Push(sr); }
    static Vector3 Scr(Vector2 p) => new Vector3(Mathf.Round(p.x), Mathf.Round(H - p.y), 0);

    void Fire(Vector2 p, float ang, float spd, Sprite s, float r, float acc = 0)
    {
        if (bullets.Count > 700) return;
        float a = ang * Mathf.Deg2Rad;
        var b = new Bullet { p = p, v = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * spd, r = r, acc = acc, sr = Get(s, 40) };
        bullets.Add(b);
    }
    float AimAt(Vector2 from) { var d = pos - from; return Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg; }

    // ------------------------------------------------------------------ 主迴圈
    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 1 / 30f);
        scroll = Mathf.Repeat(scroll + dt * 40, H);
        bgA.transform.position = new Vector3(0, -Mathf.Round(scroll), 0);
        bgB.transform.position = new Vector3(0, H - Mathf.Round(scroll), 0);

        if (!over)
        {
            t += dt;
            MovePlayer(dt);
            Shoot(dt);
            Waves(dt);
            BossUpdate(dt);
        }
        UpdateShots(dt);
        UpdateEnemies(dt);
        UpdateBullets(dt);
        UpdateFx(dt);

        // 業火
        if (bombT > 0)
        {
            bombT -= dt;
            bombFx.enabled = true;
            bombFx.color = new Color(1, 0.45f, 0.1f, Mathf.Clamp01(bombT) * 0.55f * (((int)(Time.time * 20) % 2 == 0) ? 1 : 0.7f));
            foreach (var b in bullets) { Spark(b.p); score += 5; Free(b.sr); }
            bullets.Clear();
        }
        else bombFx.enabled = false;

        // 角色
        float h = (keyL ? -1 : 0) + (keyR ? 1 : 0);
        her.sprite = h < 0 ? herLeft : h > 0 ? herRight : herBack;
        her.transform.position = Scr(pos + new Vector2(0, 8));
        her.enabled = over && !cleared ? false : (invT <= 0 || ((int)(Time.time * 16) % 2 == 0));
        dot.enabled = focus && !over;
        dot.transform.position = Scr(pos);

        if (over && !reported)
        {
            reported = true;
            Care.TrialResult(score, cleared);
        }
    }

    void MovePlayer(float dt)
    {
        var mv = new Vector2((keyR ? 1 : 0) - (keyL ? 1 : 0), (keyD ? 1 : 0) - (keyU ? 1 : 0));
        float spd = focus ? 70 : 150;
        mouseIdle += dt;
        if (mv != Vector2.zero) { pos += mv.normalized * spd * dt; mouseIdle = 99; }
        else if (mouseIdle < 3f && mouse.x >= 0)
        {
            var d = mouse - pos;
            float step = spd * dt;
            pos += d.magnitude <= step ? d : d.normalized * step;
        }
        pos.x = Mathf.Clamp(pos.x, 10, W - 10);
        pos.y = Mathf.Clamp(pos.y, 40, H - 14);
        if (invT > 0) invT -= dt;
    }

    void Shoot(float dt)
    {
        fireT -= dt;
        if (fireT > 0) return;
        fireT = 0.085f;
        float spread = focus ? 4 : 12;
        for (int i = -1; i <= 1; i++)
        {
            var s = new Shot { p = pos + new Vector2(i * spread, -18), sr = Get(sShot, 30) };
            shots.Add(s);
        }
    }

    // ------------------------------------------------------------------ 關卡
    void Waves(float dt)
    {
        if (boss != null) return;
        spawnT -= dt;
        if (spawnT > 0) return;
        waveIdx++;
        if (waveIdx > 9 && enemies.Count == 0) { SpawnBoss(); return; }
        if (waveIdx > 9) { spawnT = 0.5f; return; }
        spawnT = 2.6f;
        int kind = waveIdx % 3;
        if (kind == 1)          // 左右兩排斜飛
        {
            for (int i = 0; i < 5; i++)
            {
                bool left = waveIdx % 2 == 1;
                AddEnemy(new Vector2(left ? -10 - i * 22 : W + 10 + i * 22, 40 + i * 6), new Vector2(left ? 70 : -70, 22), 6, 0);
            }
        }
        else if (kind == 2)     // 正上方落下、停一下開花
        {
            for (int i = 0; i < 3; i++) AddEnemy(new Vector2(60 + i * 75, -12 - i * 10), new Vector2(0, 55), 14, 1);
        }
        else                    // V 字隊形，瞄準射擊
        {
            for (int i = -2; i <= 2; i++) AddEnemy(new Vector2(W / 2f + i * 30, -12 - Mathf.Abs(i) * 16), new Vector2(0, 45), 8, 2);
        }
    }

    void AddEnemy(Vector2 p, Vector2 v, float hp, int kind)
    {
        enemies.Add(new Enemy { p = p, v = v, hp = hp, kind = kind, fireT = Random.Range(0.6f, 1.4f), sr = Get(sSpirit, 25) });
    }

    void SpawnBoss()
    {
        boss = new Enemy { p = new Vector2(W / 2f, -40), v = Vector2.zero, hp = bossMax, kind = 9 };
        bossSr = Pix.Make("Boss", sBoss, 26);
        Line(Lines.Pick("……凡人，能穿過黑鱗之雨嗎？", "龍鱗試煉，最後的考驗。", "讓本王看看你的本事。"));
        patT = 0; pattern = 0;
    }

    void Line(string s) { bossLine = s; bossLineT = 3f; }

    void BossUpdate(float dt)
    {
        if (boss == null) return;
        boss.t += dt;
        if (bossLineT > 0) bossLineT -= dt;
        // 進場
        if (boss.p.y < 70) { boss.p.y += 40 * dt; bossSr.transform.position = Scr(boss.p); return; }
        boss.p.x = W / 2f + Mathf.Sin(boss.t * 0.6f) * 60;
        bossSr.transform.position = Scr(boss.p);
        bossSr.transform.position += new Vector3(0, Mathf.Round(Mathf.Sin(boss.t * 2) * 2), 0);
        bool rage = boss.hp < bossMax * 0.5f;
        patT += dt;
        float len = 7f;
        if (patT > len) { patT = 0; pattern = (pattern + 1) % 4; if (rage && pattern == 0) Line("鱗獄……燃燒吧！"); }
        boss.fireT -= dt;
        if (boss.fireT > 0) return;
        float k = rage ? 0.75f : 1f;
        switch (pattern)
        {
            case 0:   // 雙螺旋龍鱗
                boss.fireT = 0.07f * k;
                for (int i = 0; i < 2; i++) Fire(boss.p, boss.t * 140 + i * 180, 85, sScale, 3);
                if (rage) Fire(boss.p, -boss.t * 110, 70, sOrb, 2.5f);
                break;
            case 1:   // 瞄準扇形
                boss.fireT = 0.55f * k;
                float aim = AimAt(boss.p);
                int n = rage ? 9 : 7;
                for (int i = 0; i < n; i++) Fire(boss.p, aim + (i - (n - 1) / 2f) * 9, 120, sScale, 3);
                break;
            case 2:   // 花環：大鱗環狀擴散
                boss.fireT = 0.9f * k;
                float off = Random.value * 360;
                int m = rage ? 22 : 16;
                for (int i = 0; i < m; i++) Fire(boss.p, off + i * 360f / m, 60, sBig, 5, 25);
                break;
            case 3:   // 鱗雨＋瞄準紫彈
                boss.fireT = 0.12f * k;
                Fire(new Vector2(Random.Range(0, W), -6), 90 + Random.Range(-8f, 8f), Random.Range(70, 110), sScale, 3);
                if (Random.value < 0.25f) Fire(boss.p, AimAt(boss.p), 140, sOrb, 2.5f);
                break;
        }
    }

    // ------------------------------------------------------------------ 更新
    void UpdateShots(float dt)
    {
        for (int i = shots.Count - 1; i >= 0; i--)
        {
            var s = shots[i];
            s.p.y -= 420 * dt;
            s.sr.transform.position = Scr(s.p);
            bool hit = false;
            foreach (var e in enemies)
                if (Mathf.Abs(e.p.x - s.p.x) < 9 && Mathf.Abs(e.p.y - s.p.y) < 10) { e.hp -= 1; hit = true; e.sr.color = new Color(1, 0.6f, 0.6f); break; }
            if (!hit && boss != null && boss.p.y >= 70 && Mathf.Abs(boss.p.x - s.p.x) < 22 && Mathf.Abs(boss.p.y - s.p.y) < 22)
            {
                boss.hp -= 1; hit = true; score += 2;
                bossSr.color = new Color(1, 0.55f, 0.55f);
                if (boss.hp <= 0) BossDown();
            }
            if (hit) Spark(s.p);
            if (hit || s.p.y < -20) { Free(s.sr); shots.RemoveAt(i); }
        }
        if (bossSr != null) bossSr.color = Color.Lerp(bossSr.color, Color.white, dt * 10);
    }

    void BossDown()
    {
        score += 5000 + lives * 1000 + bombs * 500;
        for (int i = 0; i < 24; i++) Spark(boss.p + Random.insideUnitCircle * 20);
        foreach (var b in bullets) { Spark(b.p); Free(b.sr); }
        bullets.Clear();
        Destroy(bossSr.gameObject); bossSr = null; boss = null;
        cleared = true; over = true;
    }

    void UpdateEnemies(float dt)
    {
        for (int i = enemies.Count - 1; i >= 0; i--)
        {
            var e = enemies[i];
            e.t += dt;
            if (e.kind == 1 && e.t > 1.6f && e.t < 4f) e.p += e.v * 0.05f * dt;   // 停住開花
            else e.p += e.v * dt;
            e.p.x += Mathf.Sin(e.t * 3) * 10 * dt;
            e.sr.transform.position = Scr(e.p);
            e.sr.color = Color.Lerp(e.sr.color, Color.white, dt * 10);
            if (!over)
            {
                e.fireT -= dt;
                if (e.fireT <= 0 && e.p.y > 0 && e.p.y < H * 0.7f)
                {
                    if (e.kind == 0) { e.fireT = 1.3f; Fire(e.p, AimAt(e.p), 95, sScale, 3); }
                    else if (e.kind == 1) { e.fireT = 0.7f; float o = e.t * 40; for (int k = 0; k < 10; k++) Fire(e.p, o + k * 36, 70, sOrb, 2.5f); }
                    else { e.fireT = 1.1f; float a = AimAt(e.p); for (int k = -1; k <= 1; k++) Fire(e.p, a + k * 14, 105, sScale, 3); }
                }
            }
            if (e.hp <= 0)
            {
                score += 100;
                for (int k = 0; k < 6; k++) Spark(e.p + Random.insideUnitCircle * 6);
                if (Random.value < 0.08f && lives < 5) { lives++; Pop(sHeart, e.p); }
                Free(e.sr); enemies.RemoveAt(i); continue;
            }
            if (e.p.y > H + 20 || (e.t > 3 && (e.p.x < -80 || e.p.x > W + 80))) { Free(e.sr); enemies.RemoveAt(i); }
        }
    }

    void UpdateBullets(float dt)
    {
        for (int i = bullets.Count - 1; i >= 0; i--)
        {
            var b = bullets[i];
            if (b.acc != 0) b.v += b.v.normalized * b.acc * dt;
            b.p += b.v * dt;
            b.sr.transform.position = Scr(b.p);
            if (!over)
            {
                float d = (b.p - pos).magnitude;
                if (d < b.r + PlayerR && invT <= 0) { Hit(); return; }
                if (!b.grazed && d < GrazeR) { b.grazed = true; graze++; score += 10; Spark(Vector2.Lerp(pos, b.p, 0.5f)); }
            }
            if (b.p.x < -20 || b.p.x > W + 20 || b.p.y < -30 || b.p.y > H + 20) { Free(b.sr); bullets.RemoveAt(i); }
        }
    }

    void Hit()
    {
        lives--;
        for (int k = 0; k < 14; k++) Spark(pos + Random.insideUnitCircle * 10);
        foreach (var b in bullets) Free(b.sr);
        bullets.Clear();
        invT = 2.2f;
        if (bombs < 2) bombs++;
        if (lives <= 0) { over = true; cleared = false; }
    }

    void Bomb()
    {
        if (bombs <= 0 || over || bombT > 0) return;
        bombs--; bombT = 1.2f; invT = Mathf.Max(invT, 1.6f);
        foreach (var e in enemies) e.hp -= 10;
        if (boss != null && boss.p.y >= 70) { boss.hp -= 60; if (boss.hp <= 0) BossDown(); }
    }

    void Spark(Vector2 p)
    {
        if (fx.Count > 200) return;
        var sr = Get(sSpark, 45);
        sr.transform.position = Scr(p);
        fx.Add((sr, 0.25f, Random.insideUnitCircle * 30));
    }
    void Pop(Sprite s, Vector2 p)
    {
        var sr = Get(s, 46);
        sr.transform.position = Scr(p);
        fx.Add((sr, 0.8f, new Vector2(0, -30)));
    }
    void UpdateFx(float dt)
    {
        for (int i = fx.Count - 1; i >= 0; i--)
        {
            var (sr, life, v) = fx[i];
            life -= dt;
            sr.transform.position += new Vector3(v.x, -v.y, 0) * dt;
            if (life <= 0) { Free(sr); fx.RemoveAt(i); } else fx[i] = (sr, life, v);
        }
    }

    // ------------------------------------------------------------------ 介面
    GUIStyle hud, big, mid;
    void OnGUI()
    {
        if (hud == null)
        {
            DemonUI.Init();
            hud = new GUIStyle(DemonUI.Small);
            big = new GUIStyle(DemonUI.Title) { fontSize = 48, alignment = TextAnchor.MiddleCenter };
            mid = new GUIStyle(DemonUI.Text) { alignment = TextAnchor.MiddleCenter, wordWrap = true };
        }
        var e = Event.current;
        if (e.type == EventType.KeyDown || e.type == EventType.KeyUp)
        {
            bool down = e.type == EventType.KeyDown;
            var k = e.keyCode;
            if (k == KeyCode.LeftArrow || k == KeyCode.A) keyL = down;
            if (k == KeyCode.RightArrow || k == KeyCode.D) keyR = down;
            if (k == KeyCode.UpArrow || k == KeyCode.W) keyU = down;
            if (k == KeyCode.DownArrow || k == KeyCode.S) keyD = down;
            if (down && (k == KeyCode.X || k == KeyCode.Space)) Bomb();
            if (down && k == KeyCode.Escape) Application.Quit();
            if (down && k == KeyCode.M) { Care.Change(d => d.music = !d.music); Music.Refresh(); }
            if (down && over && (k == KeyCode.Return || k == KeyCode.R)) Restart();
        }
        if (e.type == EventType.MouseMove || e.type == EventType.MouseDrag)
        {
            var m = e.mousePosition / Zoom;
            if ((m - mouse).sqrMagnitude > 0.25f) { mouse = m; mouseIdle = 0; }
        }
        if (e.type == EventType.MouseDown && e.button == 1) Bomb();
        focus = e.shift;

        float sw = W * Zoom, sh = H * Zoom;
        DemonUI.Shadow(new Rect(12, 8, 300, 28), "分數 " + score, hud);
        DemonUI.Shadow(new Rect(12, 34, 300, 28), "擦彈 " + graze, hud);
        DemonUI.Shadow(new Rect(sw - 200, 8, 190, 28), "命 " + Mathf.Max(0, lives), hud);
        DemonUI.Shadow(new Rect(sw - 200, 34, 190, 28), "業火 " + bombs, hud);

        if (boss != null)
        {
            DemonUI.Bar(new Rect(12, 64, sw - 24, 28), "魔核", boss.hp / bossMax * 100f);
            if (bossLineT > 0) DemonUI.Glow(new Rect(0, 100, sw, 36), bossLine, mid, new Color(0.35f, 0, 0.05f));
        }
        if (Care.D.bestTrial > 0 && !over) DemonUI.Shadow(new Rect(12, sh - 36, 300, 28), "紀錄 " + Care.D.bestTrial, hud);

        if (!over && t < 3.5f)
        {
            DemonUI.Glow(new Rect(0, sh / 2 - 110, sw, 60), "龍鱗試煉", big, new Color(0.4f, 0, 0.05f));
            DemonUI.Shadow(new Rect(20, sh / 2 - 40, sw - 40, 120), "方向鍵/WASD 或滑鼠移動\nShift 低速看判定\nX或右鍵: 業火清彈\nM: 音樂開關", mid);
        }
        if (over)
        {
            var r = new Rect(30, sh / 2 - 150, sw - 60, 300);
            DemonUI.Box(r);
            DemonUI.Glow(new Rect(r.x, r.y + 24, r.width, 60), cleared ? "試煉通過" : "敗北……", big, new Color(0.4f, 0, 0.05f));
            DemonUI.Shadow(new Rect(r.x, r.y + 96, r.width, 32), "分數 " + score + "　擦彈 " + graze, mid);
            DemonUI.Shadow(new Rect(r.x, r.y + 132, r.width, 32), cleared ? "「……還不錯嘛，凡人。」" : "「這點程度就倒下了？」", mid);
            if (DemonUI.Btn(new Rect(r.x + 30, r.y + 200, 170, 52), "再戰")) Restart();
            if (DemonUI.Btn(new Rect(r.xMax - 200, r.y + 200, 170, 52), "退下")) Application.Quit();
        }
    }

    // ------------------------------------------------------------------ 點陣圖（全部程式繪製）
    static readonly Dictionary<char, Color32> Pal = new Dictionary<char, Color32>
    {
        { 'k', Pix.C(20, 6, 10) }, { 'r', Pix.C(200, 36, 48) }, { 'R', Pix.C(120, 16, 30) }, { 'w', Pix.C(255, 230, 220) },
        { 'o', Pix.C(255, 140, 50) }, { 'y', Pix.C(255, 225, 110) }, { 'Y', Pix.C(255, 250, 200) },
        { 'v', Pix.C(150, 70, 190) }, { 'V', Pix.C(90, 36, 120) }, { 'p', Pix.C(230, 170, 255) },
        { 'd', Pix.C(46, 14, 30) }, { 'D', Pix.C(80, 26, 44) },
    };
    // 黑龍鱗：黑色鱗片、銀灰光澤，外圈一層暗紅火光讓它在深色背景上看得清楚
    static readonly Dictionary<char, Color32> BlackPal = new Dictionary<char, Color32>
    {
        { 'k', Pix.C(255, 96, 60) }, { 'r', Pix.C(30, 26, 36) }, { 'R', Pix.C(10, 8, 14) }, { 'w', Pix.C(150, 144, 170) },
        { 'o', Pix.C(74, 68, 90) }, { 'y', Pix.C(255, 225, 110) }, { 'Y', Pix.C(255, 250, 200) },
    };

    static Texture2D ScaleBullet() => Pix.Pattern(new[]
    {
        "..kk..",
        ".kwrk.",
        "kwrrrk",
        "krrrRk",
        "krrRRk",
        ".kRRk.",
        "..kk..",
    }, BlackPal);

    static Texture2D OrbBullet() => Pix.Pattern(new[]
    {
        ".kkk.",
        "kpvvk",
        "kvvVk",
        "kvVVk",
        ".kkk.",
    }, Pal);

    static Texture2D BigScale() => Pix.Pattern(new[]
    {
        "...kkk...",
        "..kwork..",
        ".kworrrk.",
        "kworrrrRk",
        "korrrrRRk",
        "krrrrRRRk",
        ".krrRRRk.",
        "..kRRRk..",
        "...kkk...",
    }, BlackPal);

    static Texture2D SpearShot() => Pix.Pattern(new[]
    {
        ".Y.",
        "yYy",
        "yYy",
        ".y.",
        ".y.",
        ".o.",
        ".o.",
        ".o.",
        "...",
        ".o.",
    }, Pal);

    static Texture2D HitDot() => Pix.Pattern(new[]
    {
        ".kkk.",
        "kwrwk",
        "krwrk",
        "kwrwk",
        ".kkk.",
    }, Pal);

    static Texture2D SparkTex() => Pix.Pattern(new[]
    {
        ".y.",
        "yYy",
        ".y.",
    }, Pal);

    /// <summary>鱗靈：一片會飛的紅鱗，中間一隻金眼。</summary>
    static Texture2D Spirit() => Pix.Pattern(new[]
    {
        "......kk......",
        ".....kwrk.....",
        "..k.kwrrrk.k..",
        ".kRkwrrrrrkRk.",
        "kRRkrrkkrrkRRk",
        "kRrkrkyykrkrRk",
        ".kRkrkyYkrkRk.",
        "..kkrrkkrrkk..",
        "...krrrrrRk...",
        "...kRrrrRRk...",
        "....kRRRRk....",
        ".....kRRk.....",
        "......kk......",
    }, BlackPal);

    /// <summary>鱗獄魔核：一圈龍鱗包住的黑紫結晶，中央豎瞳。</summary>
    static Texture2D BossCore() => Pix.Canvas(56, 56, set =>
    {
        int cx = 28, cy = 28;
        // 外圈鱗片
        for (int i = 0; i < 12; i++)
        {
            float a = i * Mathf.PI * 2 / 12;
            int sx = cx + Mathf.RoundToInt(Mathf.Cos(a) * 21), sy = cy + Mathf.RoundToInt(Mathf.Sin(a) * 21);
            Pix.Disc(set, sx, sy, 6, BlackPal['k']);
            Pix.Disc(set, sx, sy, 5, BlackPal['R']);
            Pix.Disc(set, sx - 1, sy - 1, 3, BlackPal['r']);
            set(sx - 2, sy - 2, BlackPal['w']); set(sx - 1, sy - 2, BlackPal['o']);
        }
        // 核心
        Pix.Disc(set, cx, cy, 16, Pal['k']);
        Pix.Disc(set, cx, cy, 15, Pal['V']);
        Pix.Disc(set, cx - 2, cy - 2, 11, Pal['v']);
        for (int y = -12; y <= 12; y++) for (int x = -12; x <= 12; x++)
                if (Mathf.Abs(x) + Mathf.Abs(y) == 12 && (x + y) % 3 == 0) set(cx + x, cy + y, Pal['p']);
        // 豎瞳
        for (int y = -9; y <= 9; y++)
        {
            int w = Mathf.RoundToInt(6 * Mathf.Sqrt(1 - (y / 10f) * (y / 10f)));
            for (int x = -w; x <= w; x++) set(cx + x, cy + y, Mathf.Abs(x) == w ? Pal['k'] : Pal['y']);
            set(cx, cy + y, Pal['k']); set(cx + (y % 2 == 0 ? 1 : -1), cy + y, Pal['k']);
        }
        set(cx - 3, cy - 5, Pal['Y']); set(cx - 3, cy - 4, Pal['Y']);
        // 角
        for (int i = 0; i < 8; i++) { set(cx - 10 - i / 2, cy - 14 - i, Pal['k']); set(cx - 9 - i / 2, cy - 14 - i, Pal['V']); set(cx + 10 + i / 2, cy - 14 - i, Pal['k']); set(cx + 9 + i / 2, cy - 14 - i, Pal['V']); }
    });

    /// <summary>煉獄深淵（上下可接續捲動）：黑紅漸層、兩側岩壁、岩漿裂縫。</summary>
    static Texture2D DrawBg() => Pix.Canvas(W, H, set =>
    {
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float cx = Mathf.Abs(x - W / 2f) / (W / 2f);
                float k = Mathf.Floor(cx * 6) / 6f;
                set(x, y, Color.Lerp(new Color32(30, 6, 10, 255), new Color32(10, 2, 6, 255), k));
            }
        float P = Mathf.PI * 2 / H;
        for (int y = 0; y < H; y++)
        {
            int wl = 22 + Mathf.RoundToInt(10 * Mathf.Sin(y * P * 3) + 6 * Mathf.Sin(y * P * 7 + 1));
            int wr = 22 + Mathf.RoundToInt(10 * Mathf.Sin(y * P * 2 + 2) + 6 * Mathf.Sin(y * P * 9));
            for (int x = 0; x < wl; x++) set(x, y, x == wl - 1 ? Pal['D'] : Pal['d']);
            for (int x = W - wr; x < W; x++) set(x, y, x == W - wr ? Pal['D'] : Pal['d']);
            // 岩漿細縫
            int lx = wl - 8 + Mathf.RoundToInt(3 * Mathf.Sin(y * P * 11));
            if (Mathf.Sin(y * P * 5) > 0.3f) set(lx, y, Pix.C(220, 80, 30));
            int rx = W - wr + 6 + Mathf.RoundToInt(3 * Mathf.Sin(y * P * 13 + 1));
            if (Mathf.Sin(y * P * 4 + 2) > 0.4f) set(rx, y, Pix.C(220, 80, 30));
        }
        var rnd = new System.Random(11);
        for (int i = 0; i < 90; i++)
        {
            int x = rnd.Next(30, W - 30), y = rnd.Next(H);
            set(x, y, rnd.Next(3) == 0 ? Pix.C(255, 150, 60, 200) : Pix.C(140, 30, 30, 160));
        }
    });
}
