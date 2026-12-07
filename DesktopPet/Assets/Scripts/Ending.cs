using UnityEngine;

/// <summary>
/// 魔王評價／終焉短結局。約 10 個稱號，簡單優先規則。
/// </summary>
public static class Ending
{
    public struct Title
    {
        public string name;
        public string blurb;
    }

    /// <summary>依目前屬性給稱號（隨時可看）。</summary>
    public static Title Evaluate()
    {
        var d = Care.D;
        float mi = d.might, iq = d.intellect, gr = d.grace, ch = d.charm, mo = d.morale;
        float st = d.stress, sum = mi + iq + gr + ch + mo;

        // 廢柴／崩潰優先
        if (st >= 85 && sum < 180)
            return T("沉眠廢柴魔王", "壓力把野心壓扁了。永劫焚獄的床倒是很軟。……你害的。");
        if (d.gold < 20 && sum < 160 && d.year >= 2)
            return T("破產魔王", "威嚴還在，錢包空了。統治靠賒帳維繫。丟臉。");

        // 極端專精
        if (mi >= iq + 40 && mi >= gr + 40 && mi >= 80)
            return T("暴虐戰魔", "業火鐮與業火開路。談判？不存在的。只有收割。");
        if (iq >= mi + 35 && iq >= ch + 30 && iq >= 80)
            return T("深淵魔導", "禁書堆成王座。毒舌改用學術格式輸出。");
        if (gr >= ch && gr >= mi + 25 && gr >= 75)
            return T("優雅女王", "一舉手一投足都是降咒。帽沿角度即法律。");
        if (ch >= gr + 15 && ch >= mo + 10 && ch >= 75)
            return T("魅惑魅魔", "笑一下敵軍投降。你也是受害者之一。……別否認。");
        if (mo >= mi && mo >= iq && mo >= 85)
            return T("絕對暴君", "威嚴溢出来把空氣壓彎。反對票會自燃。");

        // 組合
        if (mi >= 60 && iq >= 60)
            return T("戰術惡龍", "腦子與拳頭雙修。試煉成績單可當武器。");
        if (gr >= 55 && ch >= 55)
            return T("晚宴支配者", "儀態與魅惑齊飛。魔宴即戰場。");
        if (d.bestTrial >= 5000 && mi >= 50)
            return T("龍鱗獵人", "彈幕雨裡跳舞的那種。黑鱗成為收藏。");

        // 均衡／預設
        if (sum >= 280 && Mathf.Abs(mi - iq) < 25 && Mathf.Abs(gr - ch) < 25)
            return T("均衡魔王", "五維不偏科。無聊？那叫完美。");
        if (sum < 120)
            return T("見習魔王", "野心很大，數值很小。路還長，眷屬別偷懶。");

        return T("永劫焚獄之主", "不算巔峰，也不算失敗。焚獄的火，仍為你燃著。");
    }

    /// <summary>終焉評定全文（統治滿 3 年或手動召開）。</summary>
    public static string Finale(bool manual)
    {
        var t = Evaluate();
        var d = Care.D;
        string head = manual ? "[終焉評定 - 臨時]" : "[終焉評定 - 滿三年]";
        return head + "\n"
            + $"稱號: {t.name}\n"
            + t.blurb + "\n"
            + $"曆法 {Care.DateText}  魔幣 {d.gold}  壓力 {(int)d.stress}\n"
            + $"戰{(int)d.might} 智{(int)d.intellect} 氣{(int)d.grace} 魅{(int)d.charm} 威{(int)d.morale}\n"
            + "可繼續統治, 或再開新局。";
    }

    public static bool CanFinale => Care.D.year > Care.EndingYear
        || (Care.D.year == Care.EndingYear && Care.D.month >= 12 && Care.D.day >= Care.DaysPerMonth)
        || Care.D.year >= Care.EndingYear;

    /// <summary>year>=3 即可召開（簡化：進入第 3 年後隨時可終焉）。</summary>
    public static bool YearGate => Care.D.year >= Care.EndingYear;

    static Title T(string n, string b) => new Title { name = n, blurb = b };
}
