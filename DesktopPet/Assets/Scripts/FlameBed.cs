using UnityEngine;

/// <summary>
/// 火焰床（房間和桌面共用）。圖都是 160×84、同一個原點（左上角），由 Tools/make_bed.py、make_sleep_pose.py 產生：
/// bed（床架）→ sleep_her（躺著的她，床墊以下不畫）→ bed_pillow（紅枕頭，前層）→ bed_blanket（醒著時鋪好的被子）
/// / bed_quilt0..4（睡覺時沿著她身體蓋上的被子）→ bed_fire0..3（火焰動畫）。
/// 睡姿參考朵莉姆的作法：側躺、頭枕在枕頭上，被子從脖子蓋到床尾，只露出頭。
/// </summary>
public class FlameBed
{
    public const int W = 160, H = 84;
    public const int HeadX = 40, HeadY = 6;     // 躺著時頭頂附近（冒 Z 的位置），床圖座標
    readonly SpriteRenderer bed, her, pillow, blanket, quilt, fire;
    readonly Sprite[] fires = new Sprite[4], quilts = new Sprite[5];
    readonly int baseOrder;
    public bool Loaded { get; }
    float left, top;

    public FlameBed(int baseOrder, int fireOrder)
    {
        this.baseOrder = baseOrder;
        var tl = new Vector2(0f, 1f);
        var bedSp = Pix.Load("Ayayo/room/bed", tl);
        Loaded = bedSp != null;
        if (!Loaded) return;
        bed = Pix.Make("Bed", bedSp, baseOrder);
        // 火在床架之上、人／枕頭／被子之下，才不會蓋住臉
        her = Pix.Make("BedHer", Pix.Load("Ayayo/room/sleep_her", tl), baseOrder + 2);
        pillow = Pix.Make("BedPillow", Pix.Load("Ayayo/room/bed_pillow", tl), baseOrder + 3);
        blanket = Pix.Make("BedBlanket", Pix.Load("Ayayo/room/bed_blanket", tl), baseOrder + 4);
        for (int i = 0; i < 5; i++) quilts[i] = Pix.Load("Ayayo/room/bed_quilt" + i, tl);
        quilt = Pix.Make("BedQuilt", quilts[4], baseOrder + 4);
        for (int i = 0; i < 4; i++) fires[i] = Pix.Load("Ayayo/room/bed_fire" + i, tl);
        fire = Pix.Make("BedFire", fires[0], fireOrder);
        SetFireOrder(fireOrder);
        SetLying(false, 0);
    }

    /// <summary>左上角放在 (x, y)（螢幕／畫布座標，y 向下）。flipY：世界 y = flipBase - y。</summary>
    public void SetTopLeft(float x, float y, float flipBase = 0)
    {
        if (!Loaded) return;
        left = Mathf.Round(x); top = Mathf.Round(y);
        var p = new Vector3(left, flipBase - top, 0);
        foreach (var r in All()) r.transform.position = p;
    }

    public bool Contains(Vector2 p) => Loaded && bed.enabled && p.x >= left && p.x < left + W && p.y >= top && p.y < top + H;

    public void Show(bool on)
    {
        if (!Loaded) return;
        bed.enabled = pillow.enabled = fire.enabled = on;
        if (!on) { her.enabled = blanket.enabled = quilt.enabled = false; }
        else SetLying(lying, quiltF);
    }

    bool lying; int quiltF;
    /// <summary>lying：她躺在床上；quiltFrame 0..4 被子拉上來的程度。</summary>
    public void SetLying(bool isLying, int quiltFrame)
    {
        if (!Loaded) return;
        lying = isLying; quiltF = Mathf.Clamp(quiltFrame, 0, 4);
        bool shown = bed.enabled;
        her.enabled = shown && lying;
        blanket.enabled = shown && !lying;
        // quiltF==0 是空被／尚未拉上；>0 才蓋住身體（必須比 her 高一層）
        quilt.enabled = shown && lying && quiltF > 0 && quilts[quiltF] != null;
        if (quilts[quiltF] != null) quilt.sprite = quilts[quiltF];
        ApplySleepStack();
    }

    public void Tick(float t)
    {
        if (!Loaded) return;
        fire.sprite = fires[(int)(t * 8) % 4];
    }

    /// <summary>
    /// 設定火的 sortingOrder。
    /// 醒來：床堆維持在長槍(8)／站姿(10+)之下；睡覺：火可抬高，但被子永遠蓋在身體上。
    /// </summary>
    public void SetFireOrder(int order)
    {
        if (!Loaded) return;
        if (order >= 30)
        {
            // 睡覺（房間夜色）：火蓋過 dim，人→枕→被
            fire.sortingOrder = order;
            her.sortingOrder = order + 1;
            pillow.sortingOrder = order + 2;
            blanket.sortingOrder = order + 3;
            quilt.sortingOrder = order + 3;
        }
        else
        {
            // 桌寵／房間醒著：bed → fire → her → pillow → quilt（被子一定在人上面）
            fire.sortingOrder = baseOrder + 1;
            her.sortingOrder = baseOrder + 2;
            pillow.sortingOrder = baseOrder + 3;
            blanket.sortingOrder = baseOrder + 3;
            quilt.sortingOrder = baseOrder + 4;
        }
        ApplySleepStack();
    }

    /// <summary>睡覺時強制：火在人下、枕頭與被子在人上，避免被子沉到身體下面。</summary>
    void ApplySleepStack()
    {
        if (!Loaded || !lying) return;
        int body = her.sortingOrder;
        // 火若曾被抬到人上面，拉回身體底下（床緣火焰仍看得到，但不蓋住被子）
        if (fire.sortingOrder >= body) fire.sortingOrder = body - 1;
        pillow.sortingOrder = body + 1;
        quilt.sortingOrder = body + 2;
        blanket.sortingOrder = body + 2;
    }

    SpriteRenderer[] All() => new[] { bed, her, pillow, blanket, quilt, fire };
}
