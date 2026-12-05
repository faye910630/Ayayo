using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>點陣繪圖小工具：用程式畫背景、道具（全部原創，不用外部素材）。</summary>
public static class Pix
{
    public static Color32 C(int r, int g, int b, int a = 255) => new Color32((byte)r, (byte)g, (byte)b, (byte)a);
    public static Color32 Hex(string h)
    {
        ColorUtility.TryParseHtmlString(h, out var c);
        return c;
    }

    /// <summary>建一張 w×h 的點陣畫布，draw(set) 裡用 set(x, y, color) 畫（左上原點）。</summary>
    public static Texture2D Canvas(int w, int h, Action<Action<int, int, Color32>> draw)
    {
        var px = new Color32[w * h];
        void Set(int x, int y, Color32 c)
        {
            if (x < 0 || y < 0 || x >= w || y >= h) return;
            if (c.a == 0) return;
            int i = (h - 1 - y) * w + x;
            if (c.a < 255)
            {
                var d = px[i]; float a = c.a / 255f;
                c = new Color32((byte)(d.r + (c.r - d.r) * a), (byte)(d.g + (c.g - d.g) * a), (byte)(d.b + (c.b - d.b) * a), (byte)Mathf.Max(d.a, c.a));
            }
            px[i] = c;
        }
        draw(Set);
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        t.SetPixels32(px);
        t.Apply();
        return t;
    }

    public static void Rect(Action<int, int, Color32> set, int x, int y, int w, int h, Color32 c)
    {
        for (int j = 0; j < h; j++) for (int i = 0; i < w; i++) set(x + i, y + j, c);
    }

    public static void Disc(Action<int, int, Color32> set, int cx, int cy, int r, Color32 c)
    {
        for (int j = -r; j <= r; j++) for (int i = -r; i <= r; i++) if (i * i + j * j <= r * r + r) set(cx + i, cy + j, c);
    }

    /// <summary>用字元圖案畫小道具，key 對應顏色，'.' 透明。</summary>
    public static Texture2D Pattern(string[] rows, Dictionary<char, Color32> pal)
    {
        int h = rows.Length, w = rows[0].Length;
        return Canvas(w, h, set =>
        {
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (pal.TryGetValue(rows[y][x], out var c)) set(x, y, c);
        });
    }

    public static Sprite Sprite(Texture2D t, Vector2 pivot) =>
        UnityEngine.Sprite.Create(t, new UnityEngine.Rect(0, 0, t.width, t.height), pivot, 1f);

    public static SpriteRenderer Make(string name, Sprite s, int order, Transform parent = null)
    {
        var go = new GameObject(name);
        if (parent) go.transform.SetParent(parent, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s;
        sr.sortingOrder = order;
        return sr;
    }

    public static Sprite Load(string path, Vector2 pivot)
    {
        var t = Resources.Load<Texture2D>(path);
        if (t == null) return null;
        t.filterMode = FilterMode.Point;
        return Sprite(t, pivot);
    }

    // ---------------------------------------------------------------- 共用道具
    static readonly Dictionary<char, Color32> ItemPal = new Dictionary<char, Color32>
    {
        { 'k', C(28, 22, 34) }, { 'p', C(240, 150, 175) }, { 'P', C(205, 95, 130) }, { 'w', C(250, 240, 245) },
        { 'r', C(190, 40, 52) }, { 'R', C(120, 24, 36) }, { 'y', C(250, 215, 120) }, { 'v', C(80, 58, 100) },
        { 'V', C(50, 36, 66) }, { 'b', C(150, 200, 235) }, { 'B', C(220, 240, 252) }, { 'c', C(120, 70, 50) }, { 'C', C(170, 110, 70) },
    };

    /// <summary>包裝糖果</summary>
    public static Texture2D Candy() => Pattern(new[]
    {
        "..k.......k..",
        ".kPk.kkk.kPk.",
        ".kppkpwppkpk.",
        ".kPpkppppkpPk",
        ".kppkpppPkpk.",
        ".kPk.kkk.kPk.",
        "..k.......k..",
    }, ItemPal);

    /// <summary>紅色龍鱗（高分）</summary>
    public static Texture2D Scale() => Pattern(new[]
    {
        "...kk...",
        "..krwk..",
        ".krrrRk.",
        "krrrrrRk",
        "krrrrRRk",
        ".kRrRRk.",
        "..kRRk..",
        "...kk...",
    }, ItemPal);

    /// <summary>荊棘球（要躲開）</summary>
    public static Texture2D Thorn() => Pattern(new[]
    {
        "...k..k...",
        "..kvk.kk..",
        ".kvvvkvvk.",
        "kkvVvvvvkk",
        ".kvvVvwvk.",
        ".kvVvvvvk.",
        "kkvvvVvvkk",
        ".kvvkvvvk.",
        "..kk.kvk..",
        "...k..k...",
    }, ItemPal);

    /// <summary>小蛋糕（餵食）</summary>
    public static Texture2D Cake() => Pattern(new[]
    {
        "....kk....",
        "...krrk...",
        "..kkkkkk..",
        ".kwwwwwwk.",
        ".kpwpwwpk.",
        ".kCCCCCCk.",
        ".kccccccck",
        ".kkkkkkkk.",
    }, ItemPal);

    /// <summary>泡泡</summary>
    public static Texture2D Bubble() => Pattern(new[]
    {
        ".bbb.",
        "bBB.b",
        "bB..b",
        "b...b",
        ".bbb.",
    }, ItemPal);

    /// <summary>愛心</summary>
    public static Texture2D Heart() => Pattern(new[]
    {
        ".kk.kk.",
        "kppkppk",
        "kpwpppk",
        ".kpppk.",
        "..kpk..",
        "...k...",
    }, ItemPal);

    /// <summary>Z（睡覺）</summary>
    public static Texture2D Zzz() => Pattern(new[]
    {
        "BBBBB",
        "...B.",
        "..B..",
        ".B...",
        "BBBBB",
    }, ItemPal);
}
