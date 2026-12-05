using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ayayo 的分層點陣圖（Resources/Ayayo/視角/圖層.png，120×120，由 Tools/make_sprites.py 產生）。
/// 圖層由下到上：頭描邊、身體、頭、眼珠、眼皮、閉眼、前髮。頭部各層可整體位移 1px，眼珠有 9 個方向。
/// 原點在畫布底部中央，1 world unit = 1 點陣格。
/// </summary>
public class PetRig : MonoBehaviour
{
    public static readonly string[] Views = { "front", "right45", "right", "back", "left", "left45" };   // 轉圈順序
    public static readonly Dictionary<string, Vector2Int> EyePos = new Dictionary<string, Vector2Int>
    {   // 眼睛在畫布上的位置（左上原點），拿來算視線方向
        { "front", new Vector2Int(58, 40) }, { "right45", new Vector2Int(64, 40) }, { "right", new Vector2Int(72, 40) },
        { "back", new Vector2Int(60, 30) }, { "left", new Vector2Int(48, 40) }, { "left45", new Vector2Int(53, 39) },
    };
    public const int FeetPad = 3;   // 腳底到畫布底部的透明格數

    // 目前要顯示的姿勢（Pet 每格設定）
    public string View = "front";
    public string Body = "body_idle";
    public Vector2Int Head;   // 頭部位移（x 向右、y 向下），-1~1
    public Vector2Int Iris;   // 眼珠方向，-1~1
    public bool ForceClosed;
    public bool Hidden;              // 躺進床裡時整隻藏起來（改畫床上的睡姿圖）
    public bool HeadOnly;            // 只畫頭（躺在床上、身體被被子蓋住時用）：身體圖層只留上面 56 列（後髮）
    const int HeadKeep = 49;   // 去掉衣領，只留後髮
    readonly Dictionary<Sprite, Sprite> topCrop = new Dictionary<Sprite, Sprite>();
    public int Lift;          // 整隻往上抬幾格（跳躍）
    public bool ShowZ;        // 睡覺時頭上的 Z
    public bool Blush;        // 被摸頭時臉紅（只有正面）

    readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
    SpriteRenderer headOutline, body, head, iris, lids, closed, hair, zzz, blush;
    Transform headRoot, root;
    float blinkT, nextBlink = 2f;

    void Awake()
    {
        root = new GameObject("Root").transform;
        root.SetParent(transform, false);
        headRoot = new GameObject("Head").transform;
        headRoot.SetParent(root, false);
        headOutline = Make("HeadOutline", 0, headRoot);
        body = Make("Body", 1, root);
        head = Make("Head", 2, headRoot);
        iris = Make("Iris", 3, headRoot);
        lids = Make("Lids", 4, headRoot);
        closed = Make("Closed", 5, headRoot);
        hair = Make("Hair", 6, headRoot);
        blush = Make("Blush", 5, headRoot);
        blush.sprite = Pix.Sprite(Pix.Canvas(120, 120, set =>
        {
            var pk = Pix.C(240, 118, 150); var pk2 = Pix.C(250, 160, 185);
            foreach (int cx in new[] { 47, 67 })
                for (int i = 0; i < 6; i++) { set(cx + i, 47, i % 2 == 0 ? pk : pk2); if (i > 0 && i < 5) set(cx + i, 48, pk); }
        }), new Vector2(0.5f, 0f));
        zzz = Make("Zzz", 7, root);
        zzz.sprite = Pix.Sprite(Pix.Zzz(), new Vector2(0.5f, 0.5f));
    }

    SpriteRenderer Make(string n, int order, Transform parent)
    {
        var go = new GameObject(n);
        go.transform.SetParent(parent, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sortingOrder = order;
        return sr;
    }

    public Sprite Get(string view, string layer)
    {
        string key = view + "/" + layer;
        if (cache.TryGetValue(key, out var s)) return s;
        var tex = Resources.Load<Texture2D>("Ayayo/" + key);
        if (tex != null)
        {
            tex.filterMode = FilterMode.Point;
            s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0f), 1f);
        }
        cache[key] = s;
        return s;
    }

    public bool HasLayer(string view, string layer) => Get(view, layer) != null;

    void LateUpdate()
    {
        if (root.gameObject.activeSelf == Hidden) root.gameObject.SetActive(!Hidden);
        if (Hidden) return;
        blinkT += Time.deltaTime;
        bool blink = false;
        if (blinkT > nextBlink)
        {
            blink = true;
            if (blinkT > nextBlink + 0.12f) { blinkT = 0; nextBlink = Random.Range(2f, 5.5f); }
        }
        bool shut = (blink || ForceClosed) && HasLayer(View, "closed");

        string b = HasLayer(View, Body) ? Body : "body_idle";
        var bs = Get(View, b);
        if (HeadOnly && bs != null)
        {
            if (!topCrop.TryGetValue(bs, out var cs))
            {
                var tx = bs.texture;
                cs = Sprite.Create(tx, new Rect(0, tx.height - HeadKeep, tx.width, HeadKeep), new Vector2(0.5f, 0f), 1f);
                topCrop[bs] = cs;
            }
            body.sprite = cs;
            body.transform.localPosition = new Vector3(0, 120 - HeadKeep, 0);
        }
        else { body.sprite = bs; body.transform.localPosition = Vector3.zero; }
        head.sprite = Get(View, "head");
        headOutline.sprite = Get(View, "head_outline");
        hair.sprite = Get(View, "hair");
        iris.sprite = Get(View, $"iris_{Iris.x + 1}{Iris.y + 1}");
        lids.sprite = Get(View, "lids");
        closed.sprite = Get(View, "closed");
        iris.enabled = !shut;
        lids.enabled = !shut;
        closed.enabled = shut;
        root.localPosition = new Vector3(0, Lift, 0);
        zzz.enabled = ShowZ;
        blush.enabled = Blush && View == "front";
        zzz.transform.localPosition = new Vector3(40, 104 + Mathf.Round(Mathf.Sin(Time.time * 2f) * 2f), 0);
        headRoot.localPosition = new Vector3(Head.x, -Head.y, 0);
    }

    /// <summary>畫布上 (x, y)（左上原點）是不是她身上不透明的格子。</summary>
    public bool HitTest(int x, int y)
    {
        y += Lift;
        if (Opaque(body.sprite, x, y)) return true;
        int hx = x - Head.x, hy = y - Head.y;
        return Opaque(head.sprite, hx, hy) || Opaque(hair.sprite, hx, hy) || Opaque(headOutline.sprite, hx, hy);
    }

    static bool Opaque(Sprite s, int x, int y)
    {
        if (s == null || x < 0 || y < 0 || x >= 120 || y >= 120) return false;
        var t = s.texture;
        if (!t.isReadable) return x > 28 && x < 92 && y > 0;
        return t.GetPixel(x, 119 - y).a > 0.5f;
    }
}
