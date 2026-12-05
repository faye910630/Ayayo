using System.Collections.Generic;
using UnityEngine;

/// <summary>地獄之境世界地圖：地區節點、各地怪物池（全部可進、可選怪開戰）。</summary>
public static class WorldMap
{
    public class Loc
    {
        public string id, name, hint;
        public float nx, ny;          // 地圖圖上正規化座標 0~1
        public string tile;           // 格子地圖模板 forge/archive/market
        public string[] foes;         // sprite ids（戰鬥格可選）
        public string elite;          // 精英 sprite（同樣可選，較強）
        public string eliteName;
        public string[] need;         // 舊欄位保留；解鎖已全部開放
        public int yearNeed;          // 舊欄位保留；不再擋戰鬥／進圖
    }

    public class FoeOption
    {
        public string id, name;
        public bool elite;
    }

    public static readonly Loc[] All =
    {
        // need / yearNeed 清空：不再用進度鎖擋地區或怪物
        new Loc { id="capital", name="熔鐵都城", hint="魔王城本營", nx=0.48f, ny=0.40f, tile="market",
            foes=new[]{"imp_trident","candle_fiend","mimic_chest","eye_amulet"}, elite="hell_empress", eliteName="獄炎女皇", need=new string[0], yearNeed=0 },
        new Loc { id="forge", name="鍛造谷", hint="礦與岩魔", nx=0.78f, ny=0.52f, tile="forge",
            foes=new[]{"ore_golem","lava_slime","flame_wisp","cinder_wolf"}, elite="chain_beast", eliteName="鎖縛獸", need=new string[0], yearNeed=0 },
        new Loc { id="crystal", name="晶萃礦洞", hint="結晶與礦傀", nx=0.86f, ny=0.36f, tile="forge",
            foes=new[]{"ore_golem","blood_shard","lava_slime","flame_wisp"}, elite="blood_shard", eliteName="血晶魔核", need=new string[0], yearNeed=0 },
        new Loc { id="lava_sea", name="灼熱熔海", hint="熔岩與雙頭蛇", nx=0.46f, ny=0.78f, tile="forge",
            foes=new[]{"lava_slime","flame_wisp","cinder_wolf","ash_hare","twin_serpent"}, elite="twin_serpent", eliteName="雙頭獄蛇", need=new string[0], yearNeed=0 },
        new Loc { id="prison", name="囚獄深淵", hint="鎖與牢籠", nx=0.18f, ny=0.72f, tile="market",
            foes=new[]{"chain_beast","scythe_wraith","candle_fiend","imp_trident","chain_baphomet"}, elite="chain_baphomet", eliteName="鎖鍊巴風特", need=new string[0], yearNeed=0 },
        new Loc { id="swamp", name="靈魂沼澤", hint="霧與幽影", nx=0.22f, ny=0.52f, tile="archive",
            foes=new[]{"veil_shade","horn_slime","wing_eye","scythe_wraith"}, elite="veil_shade", eliteName="聖環幽影", need=new string[0], yearNeed=0 },
        new Loc { id="ruins", name="腐塵遺跡", hint="崩壞石柱", nx=0.14f, ny=0.36f, tile="archive",
            foes=new[]{"cursed_tome","eye_amulet","veil_shade","bone_hare"}, elite="cursed_tome", eliteName="咒眼禁書", need=new string[0], yearNeed=0 },
        new Loc { id="ossuary", name="遺骨聖堂", hint="白骨聖堂", nx=0.18f, ny=0.16f, tile="archive",
            foes=new[]{"scythe_wraith","veil_shade","bone_hare","pale_wolf","chain_baphomet"}, elite="chain_baphomet", eliteName="鎖鍊巴風特", need=new string[0], yearNeed=0 },
        new Loc { id="rift", name="混沌裂隙", hint="虛空裂縫", nx=0.50f, ny=0.10f, tile="archive",
            foes=new[]{"wing_eye","blood_shard","eye_amulet","horn_slime","hell_empress"}, elite="hell_empress", eliteName="獄炎女皇", need=new string[0], yearNeed=0 },
        new Loc { id="altar", name="墮天祭壇", hint="月下祭壇", nx=0.82f, ny=0.18f, tile="archive",
            foes=new[]{"wing_eye","imp_trident","candle_fiend","blood_shard"}, elite="imp_trident", eliteName="三叉小惡魔", need=new string[0], yearNeed=0 },
        new Loc { id="woods", name="猩紅林地", hint="血色林木", nx=0.64f, ny=0.70f, tile="market",
            foes=new[]{"ash_hare","bone_hare","cinder_wolf","pale_wolf"}, elite="pale_wolf", eliteName="蒼焰狼王", need=new string[0], yearNeed=0 },
        new Loc { id="grave", name="忘卻墓園", hint="十字架墓園", nx=0.86f, ny=0.76f, tile="archive",
            foes=new[]{"scythe_wraith","veil_shade","cursed_tome","mimic_chest","hell_empress"}, elite="hell_empress", eliteName="獄炎女皇", need=new string[0], yearNeed=0 },
    };

    static readonly Dictionary<string, string> FoeNames = new Dictionary<string, string>
    {
        {"lava_slime","業火黏漿"},{"horn_slime","角刺黏漿"},{"wing_eye","翼眼魔"},{"flame_wisp","業火精靈"},
        {"veil_shade","聖環幽影"},{"candle_fiend","燭台惡靈"},{"ash_hare","灰燼魔兔"},{"bone_hare","角炎魔兔"},
        {"cinder_wolf","餘燼狼"},{"pale_wolf","蒼焰狼"},{"chain_beast","鎖縛獸"},{"ore_golem","晶岩礦傀"},
        {"mimic_chest","噬金寶箱"},{"cursed_tome","咒眼禁書"},{"scythe_wraith","鐮影使者"},{"blood_shard","血晶魔核"},
        {"eye_amulet","邪眼護符"},{"imp_trident","三叉小惡魔"},{"twin_serpent","雙頭獄蛇"},
        {"chain_baphomet","鎖鍊巴風特"},{"hell_empress","獄炎女皇"},
    };

    public static Loc Get(string id)
    {
        foreach (var l in All) if (l.id == id) return l;
        return All[0];
    }

    public static string FoeDisplay(string spriteId)
    {
        return FoeNames.TryGetValue(spriteId, out var n) ? n : spriteId;
    }

    public static bool Visited(CareData d, string id)
    {
        if (string.IsNullOrEmpty(d.visitedMaps)) return false;
        return ("," + d.visitedMaps + ",").Contains("," + id + ",");
    }

    public static void MarkVisited(CareData d, string id)
    {
        if (Visited(d, id)) return;
        d.visitedMaps = string.IsNullOrEmpty(d.visitedMaps) ? id : d.visitedMaps + "," + id;
        d.worldAt = id;
    }

    public static bool Unlocked(CareData d, Loc loc) => true; // 全部開放，不鎖地圖／年數

    /// <summary>該地可開戰名冊（一般＋精英，去重）。戰鬥格用此清單讓玩家選怪。</summary>
    public static List<FoeOption> Roster(string site)
    {
        var loc = Get(site);
        var list = new List<FoeOption>();
        var seen = new HashSet<string>();
        if (loc.foes != null)
        {
            foreach (var id in loc.foes)
            {
                if (string.IsNullOrEmpty(id) || !seen.Add(id)) continue;
                bool elite = id == loc.elite;
                string name = elite && !string.IsNullOrEmpty(loc.eliteName) ? loc.eliteName : FoeDisplay(id);
                list.Add(new FoeOption { id = id, name = name, elite = elite });
            }
        }
        if (!string.IsNullOrEmpty(loc.elite) && seen.Add(loc.elite))
        {
            list.Add(new FoeOption
            {
                id = loc.elite,
                name = string.IsNullOrEmpty(loc.eliteName) ? FoeDisplay(loc.elite) : loc.eliteName,
                elite = true
            });
        }
        return list;
    }

    public static bool IsEliteFoe(string site, string foeId)
    {
        if (string.IsNullOrEmpty(foeId)) return false;
        var loc = Get(site);
        return foeId == loc.elite;
    }

    public static string FoeNameOnSite(string site, string foeId)
    {
        var loc = Get(site);
        if (!string.IsNullOrEmpty(foeId) && foeId == loc.elite && !string.IsNullOrEmpty(loc.eliteName))
            return loc.eliteName;
        return FoeDisplay(foeId);
    }

    /// <summary>後備：無指定怪時從名冊抽一隻（不再偏稀有精英伏擊）。</summary>
    public static (string id, string name) PickFoe(string site)
    {
        var roster = Roster(site);
        if (roster.Count == 0) return ("imp_trident", FoeDisplay("imp_trident"));
        var opt = roster[Random.Range(0, roster.Count)];
        return (opt.id, opt.name);
    }

    static Texture2D texWorld;

    public static Texture2D Bg()
    {
        if (texWorld != null) return texWorld;
        // 用低解析粗點陣（不要高清 x3）
        texWorld = Resources.Load<Texture2D>("Ayayo/map/world");
        if (texWorld == null) texWorld = Resources.Load<Texture2D>("Ayayo/map/world_x2");
        if (texWorld != null) texWorld.filterMode = FilterMode.Point;
        return texWorld;
    }

    /// <summary>地圖地點標記（16×16 點陣，黑邊清楚）。</summary>
    public static Texture2D Marker(bool here, bool seen)
    {
        if (here) return MarkHere ??= MakeMark("#ff7030", "#ffe080");
        if (seen) return MarkSeen ??= MakeMark("#9060c0", "#d0b0ff");
        return MarkOpen ??= MakeMark("#e0c040", "#fff0a0");
    }

    static Texture2D MarkHere, MarkSeen, MarkOpen;

    static Texture2D MakeMark(string fillHex, string hiHex) => Pix.Pattern(new[]
    {
        "................",
        "......kkkk......",
        ".....kFFFFk.....",
        "....kFHHHHFk....",
        "...kFHYYYYHFk...",
        "...kFHYYkYHFk...",
        "...kFHYYYYHFk...",
        "....kFHHHHFk....",
        ".....kFFFFk.....",
        "......kFFk......",
        ".......kk.......",
        "......kFFk......",
        ".....kkkkkk.....",
        "................",
        "................",
        "................",
    }, new Dictionary<char, Color32>
    {
        { 'k', Pix.Hex("#000000") },
        { 'F', Pix.Hex(fillHex) },
        { 'H', Pix.Hex(hiHex) },
        { 'Y', Pix.Hex("#ffffff") },
    });
}
