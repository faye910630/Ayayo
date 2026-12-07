using UnityEngine;

/// <summary>
/// 惡魔風的點陣介面：黑曜石底、血紅雙框、角落尖刺、火焰漸層的分段狀態條、標楷體標題。
/// 字型是點陣字 Cubic 11。全部用程式畫（每個點陣格放大 2 倍），GUIStyle 用 9 宮格縮放，保持銳利。
/// </summary>
public static class DemonUI
{
    public const int S = 2;   // 一個點陣格 = 2 螢幕像素
    static Texture2D panel, btn, btnHover, btnDown, white, barBack;
    public static GUIStyle Panel, Button, Text, Small, Title, NamePlate, BarLabel, ItemStyle, Field;
    public static GUIStyle MiniPanel, MiniItem, MiniText;   // 小尺寸（右鍵選單用）：1 點陣格 = 1 像素、12px 字
    public static GUIStyle Meta;   // 房間狀態列用：12px，不換行擠爆
    public static GUIStyle Line;   // 面板列標題（委託名等）
    static Font kai;
    public static Font PixelFont => kai;

    static readonly Color32 Clear = new Color32(0, 0, 0, 0);
    static readonly Color32 Black = new Color32(14, 5, 8, 235);
    static readonly Color32 Obs = new Color32(24, 10, 14, 235);
    static readonly Color32 Blood = new Color32(138, 22, 36, 255);
    static readonly Color32 BloodD = new Color32(70, 8, 18, 255);
    static readonly Color32 Ember = new Color32(232, 72, 26, 255);
    static readonly Color32 Gold = new Color32(214, 150, 70, 255);
    static readonly Color32 Bone = new Color32(236, 222, 206, 255);

    public static void Init()
    {
        if (Panel != null) return;
        // 點陣字：俐方體11號（Cubic 11，SIL OFL 授權，Resources/Fonts），12 的倍數最清楚
        kai = Resources.Load<Font>("Fonts/Cubic_11");
        if (kai == null) kai = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft JhengHei", "Arial" }, 24);
        white = Texture2D.whiteTexture;
        panel = Frame(16, Obs, Blood, BloodD, Gold, true);
        btn = Frame(12, new Color32(46, 12, 18, 245), Blood, BloodD, Gold, false);
        btnHover = Frame(12, new Color32(110, 24, 20, 250), Ember, Blood, new Color32(255, 200, 90, 255), false);
        btnDown = Frame(12, new Color32(20, 4, 8, 250), BloodD, Black, Gold, false);
        barBack = Frame(6, new Color32(20, 6, 10, 255), BloodD, Black, BloodD, false);

        int b = 8 * S;
        Panel = new GUIStyle { border = new RectOffset(b, b, b, b), padding = new RectOffset(b + 4, b + 4, b + 2, b + 2) };
        Panel.normal.background = panel;

        int bb = 6 * S;
        Button = new GUIStyle { border = new RectOffset(bb, bb, bb, bb), alignment = TextAnchor.MiddleCenter, font = kai, fontSize = 24 };
        Button.normal.background = btn; Button.normal.textColor = Bone;
        Button.hover.background = btnHover; Button.hover.textColor = new Color(1f, 0.92f, 0.6f);
        Button.active.background = btnDown; Button.active.textColor = new Color(1f, 0.6f, 0.4f);

        // 選單項目：細框、靠左
        var it = Frame(5, new Color32(22, 7, 11, 230), BloodD, Black, BloodD, false);
        var itH = Frame(5, new Color32(90, 18, 18, 245), Ember, Blood, Gold, false);
        int ib = 4 * S;
        ItemStyle = new GUIStyle { border = new RectOffset(ib, ib, ib, ib), alignment = TextAnchor.MiddleLeft, padding = new RectOffset(14, 6, 0, 0), font = kai, fontSize = 24 };
        ItemStyle.normal.background = it; ItemStyle.normal.textColor = Bone;
        ItemStyle.hover.background = itH; ItemStyle.hover.textColor = new Color(1f, 0.92f, 0.6f);
        ItemStyle.active.background = btnDown; ItemStyle.active.textColor = new Color(1f, 0.6f, 0.4f);
        Field = new GUIStyle { border = new RectOffset(ib, ib, ib, ib), alignment = TextAnchor.MiddleLeft, padding = new RectOffset(8, 6, 0, 0), font = kai, fontSize = 24, clipping = TextClipping.Clip };
        Field.normal.background = Frame(5, new Color32(8, 2, 4, 250), BloodD, Black, BloodD, false);
        Field.focused.background = Frame(5, new Color32(14, 4, 6, 250), Blood, Black, Blood, false);
        Field.normal.textColor = Field.focused.textColor = Bone;

        Text = new GUIStyle { font = kai, fontSize = 24, wordWrap = true, richText = true, clipping = TextClipping.Clip };
        Text.normal.textColor = Bone;
        Small = new GUIStyle(Text) { fontSize = 24, wordWrap = true, clipping = TextClipping.Overflow };
        Small.normal.textColor = new Color(0.95f, 0.75f, 0.6f);
        // Cubic 11 在過矮的 Rect + Clip 會把漢字切成橫條；標題勿 Clip
        BarLabel = new GUIStyle(Small) { fontSize = 24, clipping = TextClipping.Overflow, wordWrap = false };
        BarLabel.normal.textColor = new Color(1f, 0.82f, 0.7f);
        Title = new GUIStyle(Text) { fontSize = 36, alignment = TextAnchor.UpperCenter, wordWrap = false, clipping = TextClipping.Overflow };
        Title.normal.textColor = new Color(1f, 0.72f, 0.35f);
        NamePlate = new GUIStyle(Title) { fontSize = 24, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow };
        NamePlate.normal.textColor = new Color(1f, 0.55f, 0.55f);

        MiniPanel = new GUIStyle { border = new RectOffset(8, 8, 8, 8) };
        MiniPanel.normal.background = Frame(16, Obs, Blood, BloodD, Gold, true, 1);
        MiniItem = new GUIStyle { border = new RectOffset(4, 4, 4, 4), alignment = TextAnchor.MiddleLeft, padding = new RectOffset(6, 2, 0, 0), font = kai, fontSize = 12 };
        MiniItem.normal.background = Frame(5, new Color32(22, 7, 11, 230), BloodD, Black, BloodD, false, 1); MiniItem.normal.textColor = Bone;
        MiniItem.hover.background = Frame(5, new Color32(90, 18, 18, 245), Ember, Blood, Gold, false, 1); MiniItem.hover.textColor = new Color(1f, 0.92f, 0.6f);
        MiniItem.active.background = Frame(5, new Color32(20, 4, 8, 250), BloodD, Black, Gold, false, 1); MiniItem.active.textColor = new Color(1f, 0.6f, 0.4f);
        MiniText = new GUIStyle { font = kai, fontSize = 12, alignment = TextAnchor.UpperLeft, wordWrap = true, clipping = TextClipping.Clip };
        MiniText.normal.textColor = Bone;
        Meta = new GUIStyle { font = kai, fontSize = 12, alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Overflow };
        Meta.normal.textColor = new Color(0.95f, 0.78f, 0.65f);
        // 面板列標題：12px 點陣最清楚，避免 24px 塞進矮列
        Line = new GUIStyle(Meta) { fontSize = 12, alignment = TextAnchor.MiddleLeft };
        Line.normal.textColor = Bone;
    }

    /// <summary>依文字量算對話框內容區高度（含換行），不小於 minH、不大於 maxH。</summary>
    public static float TextBlockHeight(string s, GUIStyle st, float width, float minH, float maxH)
    {
        if (string.IsNullOrEmpty(s)) s = " ";
        s = UiText.Clean(s);
        float h = st.CalcHeight(new GUIContent(s), Mathf.Max(8f, width));
        return Mathf.Clamp(h, minH, maxH);
    }

    static GUIStyle bubbleMeasure;

    /// <summary>氣泡寬高跟著文字走：短句收窄，長句加寬；超過上限才折行並加高。</summary>
    public static Vector2 BubbleSize(string s, GUIStyle st, float maxW, float padX, float padY, float minW, float minH)
    {
        if (string.IsNullOrEmpty(s)) s = " ";
        s = UiText.Clean(s);
        if (bubbleMeasure == null || bubbleMeasure.font != st.font || bubbleMeasure.fontSize != st.fontSize)
            bubbleMeasure = new GUIStyle(st) { wordWrap = false, clipping = TextClipping.Overflow };

        float innerMax = Mathf.Max(8f, maxW - padX);
        float lineH = Mathf.Max(12f, bubbleMeasure.CalcSize(new GUIContent("字")).y);
        float longest = 0f;
        int rows = 0;
        var lines = s.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i] ?? "";
            float lw = line.Length == 0 ? 0f : bubbleMeasure.CalcSize(new GUIContent(line)).x;
            longest = Mathf.Max(longest, lw);
            rows += RowsForWidth(bubbleMeasure, line, innerMax);
        }
        if (rows < 1) rows = 1;

        // 多留 4px，避免點陣字量寬偏短時最後一字被折到下一行
        float w = Mathf.Clamp(Mathf.Min(longest, innerMax) + padX + 4f, minW, maxW);
        float h = Mathf.Max(minH, rows * lineH + padY);
        return new Vector2(Mathf.Ceil(w), Mathf.Ceil(h));
    }

    static int RowsForWidth(GUIStyle st, string line, float maxW)
    {
        if (string.IsNullOrEmpty(line)) return 1;
        if (st.CalcSize(new GUIContent(line)).x <= maxW) return 1;
        int rows = 1, start = 0;
        for (int i = 1; i <= line.Length; i++)
        {
            float w = st.CalcSize(new GUIContent(line.Substring(start, i - start))).x;
            if (w > maxW && i - start > 1)
            {
                rows++;
                start = i - 1;
            }
        }
        return rows;
    }

    /// <summary>畫一個框的 9 宮格貼圖：n×n 點陣格，外圈血紅雙線、角落尖刺（spikes = true）。</summary>
    static Texture2D Frame(int n, Color32 fill, Color32 edge, Color32 edgeD, Color32 accent, bool spikes, int scale = S)
    {
        int S = scale;   // 這張貼圖的放大倍率
        int m = n * 2 + 1;   // 中間 1 格給 9 宮格拉伸
        var cells = new Color32[m, m];
        for (int y = 0; y < m; y++)
            for (int x = 0; x < m; x++)
            {
                int d = Mathf.Min(Mathf.Min(x, y), Mathf.Min(m - 1 - x, m - 1 - y));   // 離外框幾格
                Color32 c = fill;
                if (d == 0) c = edgeD;
                else if (d == 1) c = edge;
                else if (d == 2) c = edgeD;
                else if (d == 3 && n >= 10) c = new Color32(fill.r, fill.g, fill.b, fill.a);
                // 切掉四個角，做成尖角形
                int cx = Mathf.Min(x, m - 1 - x), cy = Mathf.Min(y, m - 1 - y);
                if (cx + cy < 2) c = Clear;
                else if (cx + cy == 2) c = edgeD;
                cells[x, y] = c;
            }
        if (spikes)
        {
            // 角落的小尖角（往外斜的惡魔角）和金色鉚釘
            for (int k = 0; k < 4; k++)
            {
                int sx = (k & 1) == 0 ? 0 : m - 1, sy = (k & 2) == 0 ? 0 : m - 1;
                int dx = sx == 0 ? 1 : -1, dy = sy == 0 ? 1 : -1;
                for (int i = 0; i < 5; i++) { Put(cells, sx + dx * i, sy + dy * (i / 2 + 1), edge); Put(cells, sx + dx * (i / 2 + 1), sy + dy * i, edge); }
                Put(cells, sx + dx * 4, sy + dy * 4, accent);
                Put(cells, sx + dx * 5, sy + dy * 4, BloodD); Put(cells, sx + dx * 4, sy + dy * 5, BloodD);
            }
            // 上下邊中間的倒刺紋
            for (int x = 6; x < m - 6; x += 4) { Put(cells, x, 3, BloodD); Put(cells, x, m - 4, BloodD); }
        }
        else
        {
            for (int k = 0; k < 4; k++)
            {
                int sx = (k & 1) == 0 ? 3 : m - 4, sy = (k & 2) == 0 ? 3 : m - 4;
                Put(cells, sx, sy, accent);
            }
        }
        var t = new Texture2D(m * S, m * S, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[m * S * m * S];
        for (int y = 0; y < m; y++)
            for (int x = 0; x < m; x++)
                for (int j = 0; j < S; j++)
                    for (int i = 0; i < S; i++)
                        px[((m - 1 - y) * S + j) * m * S + x * S + i] = cells[x, y];
        t.SetPixels32(px);
        t.Apply();
        return t;
    }

    static void Put(Color32[,] c, int x, int y, Color32 v)
    {
        if (x >= 0 && y >= 0 && x < c.GetLength(0) && y < c.GetLength(1)) c[x, y] = v;
    }

    // ---------------------------------------------------------------- 元件
    public static void Box(Rect r) => GUI.Box(r, GUIContent.none, Panel);

    public static bool Btn(Rect r, string s) => GUI.Button(r, UiText.Clean(s), Button);
    public static bool Item(Rect r, string s) => GUI.Button(r, UiText.Clean(s), ItemStyle);

    /// <summary>有黑邊和血色光暈的字。</summary>
    public static void Glow(Rect r, string s, GUIStyle st, Color glow)
    {
        s = UiText.Clean(s);
        var c = st.normal.textColor;
        st.normal.textColor = glow;
        for (int dy = -2; dy <= 2; dy += 2) for (int dx = -2; dx <= 2; dx += 2) if (dx != 0 || dy != 0) GUI.Label(new Rect(r.x + dx, r.y + dy, r.width, r.height), s, st);
        st.normal.textColor = c;
        GUI.Label(r, s, st);
    }

    public static void Shadow(Rect r, string s, GUIStyle st)
    {
        s = UiText.Clean(s);
        // 矮列只偏 1px，避免陰影把點陣字疊糊／看起來像橫切
        float d = st.fontSize <= 12 ? 1f : 2f;
        var c = st.normal.textColor;
        st.normal.textColor = new Color(0, 0, 0, 0.85f);
        GUI.Label(new Rect(r.x + d, r.y + d, r.width, r.height), s, st);
        st.normal.textColor = c;
        GUI.Label(r, s, st);
    }

    /// <summary>分段的火焰狀態條（10 格），低於 25 會閃爍。</summary>
    public static void Bar(Rect r, string name, float v)
    {
        float labelW = 52f;
        Shadow(new Rect(r.x, r.y, labelW, r.height), name, Meta);
        var br = new Rect(r.x + labelW, r.y + 1, r.width - labelW, r.height - 2);
        GUI.DrawTexture(br, barBack);
        int seg = 10;
        float w = (br.width - 10) / seg;
        int lit = Mathf.CeilToInt(v / 100f * seg - 0.001f);
        bool blink = v < 25 && Mathf.Repeat(Time.time, 0.8f) < 0.4f;
        var old = GUI.color;
        for (int i = 0; i < seg; i++)
        {
            float k = i / (float)(seg - 1);
            Color c = i < lit ? Color.Lerp(new Color(0.55f, 0.05f, 0.1f), new Color(1f, 0.62f, 0.15f), k) : new Color(0.16f, 0.05f, 0.08f);
            if (i < lit && blink) c = Color.Lerp(c, Color.white, 0.35f);
            GUI.color = c;
            float bh = Mathf.Max(6f, br.height - 8f);
            GUI.DrawTexture(new Rect(br.x + 5 + i * w, br.y + (br.height - bh) * 0.5f, w - 2, bh), white);
        }
        GUI.color = old;
    }
}
