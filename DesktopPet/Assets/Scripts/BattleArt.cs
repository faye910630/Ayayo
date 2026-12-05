using System.Collections.Generic;
using UnityEngine;

/// <summary>回合戰圖：優先 Resources/Ayayo/battle，缺圖再用程式繪製。</summary>
public static class BattleArt
{
    static Texture2D bg, hero;
    static readonly Dictionary<string, Texture2D> foes = new Dictionary<string, Texture2D>();

    /// <summary>換圖後清快取，避免舊破圖／暈影殘留。</summary>
    public static void ClearCache()
    {
        bg = null; hero = null;
        foes.Clear();
    }

    static Texture2D LoadPoint(string path)
    {
        var t = Resources.Load<Texture2D>(path);
        if (t != null) t.filterMode = FilterMode.Point;
        return t;
    }

    public static Texture2D Bg()
    {
        if (bg != null) return bg;
        // 純戰場（無人物）
        bg = LoadPoint("Ayayo/battle/stage");
        if (bg != null && bg.width >= 80 && bg.height >= 45)
        {
            bg.filterMode = FilterMode.Point;
            return bg;
        }
        bg = Pix.Canvas(160, 90, set =>
        {
            var deep = Pix.Hex("#090100");
            var rock = Pix.Hex("#1f0e20");
            var rock2 = Pix.Hex("#3d1d35");
            var lava = Pix.Hex("#e05018");
            var lavaH = Pix.Hex("#ffc850");
            var ember = Pix.Hex("#9a3b39");
            for (int y = 0; y < 90; y++)
                for (int x = 0; x < 160; x++)
                {
                    Color32 c = deep;
                    if (y < 22)
                    {
                        bool spike = ((x + y * 3) % 15) < 3 && y > 3 + (x * 3) % 7;
                        c = spike ? rock2 : (y < 8 ? deep : rock);
                    }
                    else if (y > 68)
                    {
                        c = ((x + y) & 3) == 0 ? rock2 : rock;
                        if (y > 80) c = deep;
                    }
                    else
                    {
                        float cx = (x - 80) / 55f;
                        float cy = (y - 50) / 18f;
                        float d = cx * cx + cy * cy;
                        if (d < 0.4f) c = lavaH;
                        else if (d < 0.9f) c = lava;
                        else if (d < 1.35f) c = ember;
                        else c = ((x ^ y) & 7) == 0 ? rock2 : rock;
                    }
                    if (x < 8 || x > 151) c = ((y & 2) == 0) ? rock2 : deep;
                    if ((x < 16 || x > 143) && y > 18 && y < 70 && ((x + y / 2) % 4) < 2) c = rock2;
                    set(x, y, c);
                }
            // 結晶點綴
            set(40, 55, lavaH); set(41, 54, lava); set(118, 52, lavaH); set(119, 51, lava);
        });
        return bg;
    }

    public static Texture2D Hero()
    {
        if (hero != null) return hero;
        hero = LoadPoint("Ayayo/battle/hero");
        if (hero != null) { hero.filterMode = FilterMode.Point; return hero; }
        hero = Pix.Pattern(new[]
        {
            "......hhhh......",
            ".....hhhhhh.....",
            "....hhsssshh....",
            "....hseesseh....",
            "....hssssssh....",
            ".....ssssss.....",
            "....cccccccc....",
            "...ccCccccCcc...",
            "...cccccccccc...",
            "...cc......cc...",
            "...cc......cc...",
            "....c......c....",
            "....ll......ll..",
            "...lll......lll.",
            "................",
            "................",
        }, new Dictionary<char, Color32>
        {
            { 'h', Pix.Hex("#e8e8ec") },
            { 's', Pix.Hex("#f0e0d8") },
            { 'e', Pix.Hex("#c0283a") },
            { 'c', Pix.Hex("#1a1018") },
            { 'C', Pix.Hex("#5a2030") },
            { 'l', Pix.Hex("#2a1820") },
        });
        return hero;
    }

    /// <summary>地圖用小人（16×16）。</summary>
    public static Texture2D MapPlayer()
    {
        var t = LoadPoint("Ayayo/map/player");
        return t != null ? t : Hero();
    }

    /// <summary>優先 foes/{sprite}，否則 foe_{site}，再退回程式圖。</summary>
    public static Texture2D Foe(string siteOrSprite)
    {
        if (string.IsNullOrEmpty(siteOrSprite)) siteOrSprite = "market";
        if (foes.TryGetValue(siteOrSprite, out var t) && t != null) return t;

        // 戰鬥用粗點陣原圖（勿載入高清 _x4）
        t = LoadPoint("Ayayo/battle/foes/" + siteOrSprite);
        if (t == null) t = LoadPoint("Ayayo/battle/foe_" + siteOrSprite);
        if (t == null)
        {
            // 站點預設
            if (siteOrSprite == "forge") t = LoadPoint("Ayayo/battle/foes/ore_golem");
            else if (siteOrSprite == "archive") t = LoadPoint("Ayayo/battle/foes/cursed_tome");
            else if (siteOrSprite == "market" || siteOrSprite == "capital") t = LoadPoint("Ayayo/battle/foes/mimic_chest");
            if (t == null && (siteOrSprite == "market" || siteOrSprite == "capital"))
                t = LoadPoint("Ayayo/battle/foes/imp_trident");
        }
        if (t == null)
            t = siteOrSprite == "forge" || siteOrSprite == "ore_golem" ? RockDemon()
                : siteOrSprite == "archive" || siteOrSprite == "cursed_tome" ? PaperSpirit()
                : StreetThug();
        foes[siteOrSprite] = t;
        return t;
    }

    static Texture2D RockDemon() => Pix.Pattern(new[]
    {
        "......RRRR......",
        ".....RRRRRR.....",
        "....RRyyRRRR....",
        "...RRyeeeyRRR...",
        "...RRyyyyyRRR...",
        "..RRRRmmRRRRRR..",
        ".RRRRmmmmmmRRRR.",
        ".RRRRmmLLmmRRRR.",
        "RRRRRmmmmmmRRRRR",
        "RRRRRRRRRRRRRRRR",
        ".RR..RRRRRR..RR.",
        ".RR..RRRRRR..RR.",
        "..R...RRRR...R..",
        "......R..R......",
        ".....RR..RR.....",
        "....RRR..RRR....",
    }, new Dictionary<char, Color32>
    {
        { 'R', Pix.Hex("#5a3840") },
        { 'y', Pix.Hex("#3a2028") },
        { 'e', Pix.Hex("#ff6a20") },
        { 'm', Pix.Hex("#8a4a38") },
        { 'L', Pix.Hex("#ffda68") },
    });

    static Texture2D PaperSpirit() => Pix.Pattern(new[]
    {
        "......wwww......",
        ".....wwPPww.....",
        "....wwPPPPww....",
        "...wwPPvvPPww...",
        "...wwPPPPPPPw...",
        "..wwwwPPPPwwww..",
        ".ww..wwPPww..ww.",
        "ww....wPPw....ww",
        "w......ww......w",
        ".......ss.......",
        "......ssss......",
        ".....ss..ss.....",
        "....ss....ss....",
        "...ss......ss...",
        "..ww........ww..",
        ".w............w.",
    }, new Dictionary<char, Color32>
    {
        { 'w', Pix.Hex("#e8e0f0") },
        { 'P', Pix.Hex("#c8b8d8") },
        { 'v', Pix.Hex("#6020a0") },
        { 's', Pix.Hex("#9080a8") },
    });

    static Texture2D StreetThug() => Pix.Pattern(new[]
    {
        "......bbbb......",
        ".....bbbbbb.....",
        "....bbssssbb....",
        "....bseesseb....",
        "....bssssssb....",
        ".....sskkss.....",
        "....kkkkkkkk....",
        "...kkKKkkKKkk...",
        "...kkkkkkkkkk...",
        "...kk......kk...",
        "...dd......dd...",
        "...dd......dd...",
        "....d......d....",
        "....pp......pp..",
        "...ppp......ppp.",
        "................",
    }, new Dictionary<char, Color32>
    {
        { 'b', Pix.Hex("#2a1810") },
        { 's', Pix.Hex("#d8b090") },
        { 'e', Pix.Hex("#c0283a") },
        { 'k', Pix.Hex("#4a2030") },
        { 'K', Pix.Hex("#8a3040") },
        { 'd', Pix.Hex("#3a2820") },
        { 'p', Pix.Hex("#1a1010") },
    });
}
