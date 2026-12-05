using UnityEngine;

/// <summary>
/// 回合戰鬥 UI（對齊魔王風參考：戰場圖＋雙 HP＋日誌＋四指令含圖示）。
/// </summary>
public static class BattleView
{
    public enum Cmd { None, Attack, Guard, Bolt, Potion, End }

    static Texture2D icoAtk, icoGrd, icoBolt, icoPot, frameGlow, checkBg;

    static Texture2D LoadIco(string path)
    {
        var t = Resources.Load<Texture2D>(path);
        if (t != null) t.filterMode = FilterMode.Point;
        return t;
    }

    static void EnsureIcons()
    {
        if (icoAtk != null) return;
        icoAtk = LoadIco("Ayayo/ui/battle_ico_atk");
        if (icoAtk == null)
            icoAtk = Pix.Pattern(new[]
            {
                "................",
                "..........ww....",
                ".........wRRw...",
                "........wRwwRw..",
                ".......wRw..wRw.",
                "......wRw....wR.",
                ".....wRw......w.",
                "....wRw.........",
                "...wRw..........",
                "..wRw...........",
                ".wRw............",
                "wRw.............",
                "Rw..............",
                "................",
                "................",
                "................",
            }, new System.Collections.Generic.Dictionary<char, Color32>
            {
                { 'w', Pix.Hex("#e8d8c8") }, { 'R', Pix.Hex("#c0283a") },
            });
        icoGrd = LoadIco("Ayayo/ui/battle_ico_grd");
        if (icoGrd == null)
            icoGrd = Pix.Pattern(new[]
            {
                "................",
                "....wwwwwwww....",
                "...wSSSSSSSSw...",
                "...wSwwwwwwSw...",
                "...wSw....wSw...",
                "...wSw.gg.wSw...",
                "...wSw.gg.wSw...",
                "...wSw....wSw...",
                "...wSwwwwwwSw...",
                "...wSSSSSSSSw...",
                "....wwwwwwww....",
                "......wSSw......",
                "......wSSw......",
                ".......ww.......",
                "................",
                "................",
            }, new System.Collections.Generic.Dictionary<char, Color32>
            {
                { 'w', Pix.Hex("#d0c0b0") }, { 'S', Pix.Hex("#6a4050") }, { 'g', Pix.Hex("#e07040") },
            });
        icoBolt = LoadIco("Ayayo/ui/battle_ico_bolt");
        if (icoBolt == null)
            icoBolt = Pix.Pattern(new[]
            {
                "................",
                "......oooo......",
                "....ooPPPPoo....",
                "...oPPvvvvPPo...",
                "...oPv....vPo...",
                "...oPv.xx.vPo...",
                "...oPv.xx.vPo...",
                "...oPv....vPo...",
                "...oPPvvvvPPo...",
                "....ooPPPPoo....",
                "......oooo......",
                ".......xx.......",
                "......xxxx......",
                ".......xx.......",
                "................",
                "................",
            }, new System.Collections.Generic.Dictionary<char, Color32>
            {
                { 'o', Pix.Hex("#c04050") }, { 'P', Pix.Hex("#301018") },
                { 'v', Pix.Hex("#a03040") }, { 'x', Pix.Hex("#ff8040") },
            });
        icoPot = LoadIco("Ayayo/ui/battle_ico_pot");
        if (icoPot == null)
            icoPot = Pix.Pattern(new[]
            {
                "................",
                "......wwww......",
                "......wSSw......",
                ".....wwSSww.....",
                "....wSSSSSSw....",
                "...wSSrrrrSSw...",
                "...wSrrrrrrSw...",
                "...wSrrrrrrSw...",
                "...wSSrrrrSSw...",
                "....wSSSSSSw....",
                ".....wwwwww.....",
                "......wSSw......",
                "......wwww......",
                "................",
                "................",
                "................",
            }, new System.Collections.Generic.Dictionary<char, Color32>
            {
                { 'w', Pix.Hex("#e8d8c8") }, { 'S', Pix.Hex("#705060") }, { 'r', Pix.Hex("#e03040") },
            });
        checkBg = Pix.Canvas(8, 8, set =>
        {
            var a = Pix.Hex("#1a080c"); var b = Pix.Hex("#220c12");
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 8; x++)
                    set(x, y, ((x / 4 + y / 4) & 1) == 0 ? a : b);
        });
        frameGlow = Texture2D.whiteTexture;
    }

    public static Cmd Draw(TurnBattle.State s, float sw, float sh)
    {
        if (s == null) return Cmd.None;
        DemonUI.Init();
        EnsureIcons();

        var old = GUI.color;
        GUI.color = new Color(0, 0, 0, 0.72f);
        GUI.DrawTexture(new Rect(0, 0, sw, sh), Texture2D.whiteTexture);
        GUI.color = old;

        float panelW = Mathf.Min(620f, sw - 20f);
        float panelH = Mathf.Min(460f, sh - 16f);
        var p = new Rect((sw - panelW) * 0.5f, (sh - panelH) * 0.5f, panelW, panelH);

        // 菱格底
        GUI.DrawTextureWithTexCoords(p, checkBg, new Rect(0, 0, panelW / 16f, panelH / 16f));
        DemonUI.Box(p);
        // 外框熔岩光
        GUI.color = new Color(0.85f, 0.25f, 0.12f, 0.35f);
        GUI.DrawTexture(new Rect(p.x + 2, p.y + 2, p.width - 4, 3), frameGlow);
        GUI.DrawTexture(new Rect(p.x + 2, p.yMax - 5, p.width - 4, 3), frameGlow);
        GUI.color = old;

        // 標題列
        DemonUI.Glow(new Rect(p.x + 18, p.y + 10, 200, 26),
            s.over ? (s.won ? "勝利" : "敗北") : "回合戰鬥",
            DemonUI.BarLabel, new Color(0.4f, 0f, 0.04f, 0.95f));
        DemonUI.Box(new Rect(p.xMax - 200, p.y + 10, 180, 28));
        DemonUI.Shadow(new Rect(p.xMax - 188, p.y + 16, 160, 18), s.foe.name, DemonUI.Meta);

        // 戰場：鋪滿舞台框 → 角色站在場景上（透明疊圖）
        float stageY = p.y + 44;
        float stageH = 200f;
        var stage = new Rect(p.x + 14, stageY, panelW - 28, stageH);
        // 內框底色
        GUI.color = new Color(0.04f, 0.01f, 0.03f, 1f);
        GUI.DrawTexture(stage, Texture2D.whiteTexture);
        GUI.color = old;
        DemonUI.Box(new Rect(stage.x - 2, stage.y - 2, stage.width + 4, stage.height + 4));

        var arena = BattleArt.Bg();
        // 背景用雙線性略糊，壓掉點陣硬邊的「AI 感」
        arena.filterMode = FilterMode.Bilinear;
        GUI.DrawTexture(stage, arena, ScaleMode.StretchToFill, false);
        // 再蓋一層暗幕，讓前景人物跳出來
        GUI.color = new Color(0.04f, 0.01f, 0.03f, 0.38f);
        GUI.DrawTexture(stage, Texture2D.whiteTexture);
        GUI.color = old;
        // 輕 vignette
        GUI.color = new Color(0f, 0f, 0f, 0.28f);
        GUI.DrawTexture(new Rect(stage.x, stage.y, stage.width, 18), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(stage.x, stage.yMax - 22, stage.width, 22), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(stage.x, stage.y, 16, stage.height), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(stage.xMax - 16, stage.y, 16, stage.height), Texture2D.whiteTexture);
        GUI.color = old;
        float pulse = 0.5f + 0.3f * Mathf.Sin(Time.realtimeSinceStartup * 2.8f);
        GUI.color = new Color(1f, 0.35f, 0.1f, 0.06f * pulse);
        GUI.DrawTexture(new Rect(stage.x + stage.width * 0.15f, stage.y + stage.height * 0.55f, stage.width * 0.7f, stage.height * 0.28f), frameGlow);
        GUI.color = old;

        var heroTex = BattleArt.Hero();
        string foeKey = !string.IsNullOrEmpty(s.foe.sprite) ? s.foe.sprite : s.siteId;
        var foeTex = BattleArt.Foe(foeKey);
        if (heroTex != null) heroTex.filterMode = FilterMode.Point;
        if (foeTex != null) foeTex.filterMode = FilterMode.Point;

        // 人物更大、銳利點陣；腳貼地
        float ground = stage.yMax - 8f;
        float maxH = stage.height * 0.88f;
        float maxW = stage.width * 0.42f;
        float bob = Mathf.Sin(Time.realtimeSinceStartup * 2.1f) * 2f;
        float foeBob = Mathf.Sin(Time.realtimeSinceStartup * 2.1f + 1.3f) * 2f;

        Rect Stand(Texture2D tex, float cx, float yOff, float scaleMul = 1f)
        {
            float tw = Mathf.Max(1, tex.width), th = Mathf.Max(1, tex.height);
            float sc = Mathf.Min(maxW / tw, maxH / th) * scaleMul;
            float px = Mathf.Max(1f, Mathf.Floor(sc));
            if (px * tw > maxW * scaleMul || px * th > maxH * scaleMul) px = sc;
            float dw = tw * px, dh = th * px;
            return new Rect(Mathf.Round(cx - dw * 0.5f), Mathf.Round(ground - dh + yOff), dw, dh);
        }

        void DrawActor(Texture2D tex, float cx, float yOff, float scaleMul = 1f)
        {
            if (tex == null) return;
            var r = Stand(tex, cx, yOff, scaleMul);
            // 深色投影／輪廓，暗背景上更清楚
            GUI.color = new Color(0f, 0f, 0f, 0.32f);
            GUI.DrawTexture(new Rect(r.x + 2, r.y + 3, r.width, r.height), tex, ScaleMode.StretchToFill, true);
            GUI.color = old;
            GUI.DrawTexture(r, tex, ScaleMode.StretchToFill, true);
        }

        float heroCx = stage.x + stage.width * 0.22f;
        float foeCx = stage.x + stage.width * 0.78f;
        if (heroTex != null && !(s.over && !s.won))
            DrawActor(heroTex, heroCx, bob, 1.05f);
        if (foeTex != null && !(s.over && s.won))
            DrawActor(foeTex, foeCx, foeBob, 1f);
        else if (foeTex != null)
        {
            GUI.color = new Color(1, 1, 1, 0.22f);
            GUI.DrawTexture(Stand(foeTex, foeCx, 0f), foeTex, ScaleMode.StretchToFill, true);
            GUI.color = old;
        }

        // HP
        float barY = stage.yMax + 10;
        int maxPhp = 40 + (int)Care.D.might / 2 + (int)Care.D.morale / 5;
        DrawHp(new Rect(p.x + 22, barY, panelW * 0.42f, 22), "Ayayo", s.php, maxPhp, new Color(0.9f, 0.3f, 0.45f));
        DrawHp(new Rect(p.x + panelW * 0.52f, barY, panelW * 0.42f - 10, 22), s.foe.name, Mathf.Max(0, s.ehp), s.foe.hp, new Color(1f, 0.6f, 0.25f));

        // 日誌框
        float logY = barY + 34;
        DemonUI.Box(new Rect(p.x + 16, logY, panelW - 32, 52));
        string logLine = "✦ " + (s.log ?? "").Replace("\n", "  ");
        DemonUI.Shadow(new Rect(p.x + 28, logY + 10, panelW - 56, 36), logLine, DemonUI.Meta);

        // 四指令（圖示＋文字）
        float by = logY + 64;
        float bw = (panelW - 48) / 4f;
        float bh = 56f;
        if (by + bh > p.yMax - 14) by = p.yMax - bh - 14;

        if (!s.over)
        {
            if (CmdBtn(new Rect(p.x + 16, by, bw, bh), icoAtk, "攻擊", true)) return Cmd.Attack;
            if (CmdBtn(new Rect(p.x + 16 + bw + 4, by, bw, bh), icoGrd, "防衛", false)) return Cmd.Guard;
            if (CmdBtn(new Rect(p.x + 16 + (bw + 4) * 2, by, bw, bh), icoBolt, "魔彈", false)) return Cmd.Bolt;
            if (CmdBtn(new Rect(p.x + 16 + (bw + 4) * 3, by, bw, bh), icoPot, $"傷藥x{Care.D.potion}", false)) return Cmd.Potion;
        }
        else if (DemonUI.Btn(new Rect(p.x + 16, by, 220, bh), "結束"))
            return Cmd.End;

        return Cmd.None;
    }

    static bool CmdBtn(Rect r, Texture2D icon, string label, bool hot)
    {
        if (hot)
        {
            var o = GUI.color;
            GUI.color = new Color(0.9f, 0.2f, 0.15f, 0.35f);
            GUI.DrawTexture(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), Texture2D.whiteTexture);
            GUI.color = o;
        }
        bool hit = DemonUI.Btn(r, "");
        float isz = 28f;
        GUI.DrawTexture(new Rect(r.x + 10, r.y + (r.height - isz) * 0.5f, isz, isz), icon, ScaleMode.ScaleToFit, true);
        DemonUI.Shadow(new Rect(r.x + 42, r.y + (r.height - 18) * 0.5f, r.width - 50, 18), label, DemonUI.Line);
        return hit;
    }

    static void DrawHp(Rect r, string name, int cur, int max, Color fill)
    {
        max = Mathf.Max(1, max);
        cur = Mathf.Clamp(cur, 0, max);
        DemonUI.Shadow(new Rect(r.x, r.y - 2, r.width, 14), $"{name}  {cur}/{max}", DemonUI.Meta);
        var br = new Rect(r.x, r.y + 14, r.width, 10);
        var old = GUI.color;
        GUI.color = new Color(0.06f, 0.02f, 0.03f, 0.95f);
        GUI.DrawTexture(br, Texture2D.whiteTexture);
        float t = cur / (float)max;
        GUI.color = fill;
        GUI.DrawTexture(new Rect(br.x + 1, br.y + 1, (br.width - 2) * t, br.height - 2), Texture2D.whiteTexture);
        GUI.color = new Color(1f, 1f, 1f, 0.22f);
        GUI.DrawTexture(new Rect(br.x + 1, br.y + 1, (br.width - 2) * t, 2), Texture2D.whiteTexture);
        GUI.color = old;
    }
}
