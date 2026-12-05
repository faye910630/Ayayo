using UnityEngine;

/// <summary>簡易回合戰：攻擊／防衛／魔彈／傷藥。結果寫入 CareData。</summary>
public static class TurnBattle
{
    public class Enemy
    {
        public string name;
        public string sprite;   // Resources/Ayayo/battle/foes/{sprite}
        public int hp, atk, def;
        public int gold, potion, ore;
        public int mightXp, moodDelta;
    }

    public class State
    {
        public Enemy foe;
        public int php, ehp;
        public int pAtk, pDef;
        public bool defending;
        public bool wardReady;
        public string log;
        public bool over;
        public bool won;
        public string siteId;
    }

    /// <summary>依地點＋指定怪組敵。不靠統治年鎖怪；年數只微調數值，精英另有加成。</summary>
    public static Enemy Make(string site, string foeId = null)
    {
        int y = Mathf.Clamp(Care.D.year, 0, 3); // 軟上限，不因高年把怪鎖成打不了／或過強到無法嘗試
        int intel = Mathf.Max(1, (int)Care.D.intellect);
        var loc = WorldMap.Get(site);
        string id, name;
        if (!string.IsNullOrEmpty(foeId))
        {
            id = foeId;
            name = WorldMap.FoeNameOnSite(site, foeId);
        }
        else
        {
            var pick = WorldMap.PickFoe(site);
            id = pick.id;
            name = pick.name;
        }
        bool elite = WorldMap.IsEliteFoe(site, id);
        int tier = elite ? 2 : FoeTier(id);
        string tile = loc.tile;

        if (tile == "forge")
            return new Enemy
            {
                name = name, sprite = id,
                hp = 26 + tier * 10 + y * 3 + Random.Range(0, 6),
                atk = 6 + tier * 2 + y,
                def = 2 + tier + y / 2,
                gold = 16 + tier * 8 + y * 2,
                ore = Random.Range(0, 100) < 50 + tier * 10 ? 1 : 0,
                potion = Random.Range(0, 100) < 18 ? 1 : 0,
                mightXp = 2 + tier, moodDelta = 4
            };
        if (tile == "archive")
            return new Enemy
            {
                name = name, sprite = id,
                hp = 22 + tier * 9 + y * 2 + Random.Range(0, 5),
                atk = 5 + tier * 2 + y + intel / 25,
                def = 1 + tier + y / 2,
                gold = 14 + tier * 7 + y * 2,
                potion = Random.Range(0, 100) < 30 + tier * 5 ? 1 : 0,
                ore = 0,
                mightXp = 1 + tier, moodDelta = 3
            };
        return new Enemy
        {
            name = name, sprite = id,
            hp = 24 + tier * 10 + y * 2 + Random.Range(0, 8),
            atk = 6 + tier * 2 + y,
            def = 1 + tier + y / 2,
            gold = 18 + tier * 8 + y * 3,
            potion = Random.Range(0, 100) < 22 ? 1 : 0,
            ore = Random.Range(0, 100) < 12 + tier * 5 ? 1 : 0,
            mightXp = 2 + tier, moodDelta = 2
        };
    }

    /// <summary>固定怪種強度差（仍可開戰），不依解鎖年鎖死。</summary>
    static int FoeTier(string id)
    {
        if (string.IsNullOrEmpty(id)) return 0;
        switch (id)
        {
            case "twin_serpent":
            case "chain_baphomet":
            case "hell_empress":
                return 2;
            case "scythe_wraith":
            case "cursed_tome":
            case "ore_golem":
            case "chain_beast":
            case "pale_wolf":
            case "blood_shard":
                return 1;
            default:
                return 0;
        }
    }

    public static State Start(string site, string foeId = null)
    {
        var foe = Make(site, foeId);
        int php = 40 + (int)Care.D.might / 2 + (int)Care.D.morale / 5;
        return new State
        {
            foe = foe,
            php = php,
            ehp = foe.hp,
            pAtk = 8 + (int)Care.D.might / 8,
            pDef = 2 + (int)Care.D.might / 20,
            defending = false,
            wardReady = Care.D.ward > 0,
            log = $"挑戰[{foe.name}]! HP {foe.hp}",
            over = false,
            won = false,
            siteId = site
        };
    }

    public enum Act { Attack, Guard, Bolt, Potion }

    public static void Step(State s, Act act, CareData d)
    {
        if (s.over) return;
        s.defending = false;
        string line = "";

        switch (act)
        {
            case Act.Attack:
            {
                int dmg = Mathf.Max(1, s.pAtk - s.foe.def / 2 + Random.Range(-2, 3));
                s.ehp -= dmg;
                line = $"斬擊！造成 {dmg} 傷。";
                break;
            }
            case Act.Guard:
                s.defending = true;
                line = "舉起龍鱗護甲。……來吧。";
                break;
            case Act.Bolt:
            {
                int costMood = 6;
                if (d.mood < costMood)
                {
                    line = "魔氣不足，魔彈熄滅。";
                    break;
                }
                d.mood -= costMood;
                int dmg = Mathf.Max(2, s.pAtk + (int)Care.D.intellect / 10 + Random.Range(0, 4) - s.foe.def / 3);
                s.ehp -= dmg;
                line = $"魔彈轟擊! {dmg} 傷 (心情 -{costMood})。";
                break;
            }
            case Act.Potion:
                if (d.potion <= 0)
                {
                    line = "傷藥空了。";
                    break;
                }
                d.potion--;
                int heal = 18 + Random.Range(0, 6);
                s.php = Mathf.Min(40 + (int)d.might / 2 + (int)d.morale / 5, s.php + heal);
                line = $"灌下傷藥，恢復 {heal}。";
                break;
        }

        if (s.ehp <= 0)
        {
            FinishWin(s, d, line);
            return;
        }

        // 敵方回合
        int edmg = Mathf.Max(1, s.foe.atk - s.pDef + Random.Range(-1, 3));
        if (s.defending) edmg = Mathf.Max(1, edmg / 2);
        if (s.wardReady && edmg >= 8 && d.ward > 0)
        {
            d.ward--;
            s.wardReady = d.ward > 0;
            edmg = Mathf.Max(1, edmg / 3);
            line += $"\n護符碎裂，擋下重擊！敵方 {edmg} 傷。";
        }
        else
            line += $"\n{s.foe.name} 反擊 {edmg}！";

        s.php -= edmg;
        if (s.php <= 0)
        {
            s.php = 0;
            s.over = true;
            s.won = false;
            d.mood = Mathf.Max(0, d.mood - 8);
            d.energy = Mathf.Max(0, d.energy - 12);
            s.log = line + "\n……敗北。本王記住你的無能。";
            return;
        }

        s.log = line + $"\n(你 {s.php} / 敵 {s.ehp})";
    }

    static void FinishWin(State s, CareData d, string line)
    {
        s.ehp = 0;
        s.over = true;
        s.won = true;
        var f = s.foe;
        d.gold += f.gold;
        if (f.potion > 0) d.potion += f.potion;
        if (f.ore > 0) d.ore += f.ore;
        d.might += f.mightXp;
        d.mood = Mathf.Min(100, d.mood + f.moodDelta);
        d.energy = Mathf.Max(0, d.energy - 8);
        d.battlesWon++;

        string loot = $"+{f.gold}幣";
        if (f.potion > 0) loot += $" 藥x{f.potion}";
        if (f.ore > 0) loot += $" 礦x{f.ore}";
        loot += $" 戰+{f.mightXp}";
        s.log = line + $"\n擊破[{f.name}]! {loot}";
        if (f.ore > 0) AppendQ(ref s.log, QuestBoard.Notify(d, QuestBoard.Cond.GainOre, f.ore));
        AppendQ(ref s.log, QuestBoard.Notify(d, QuestBoard.Cond.BattleWin, 1));
        d.say = s.log;
    }

    static void AppendQ(ref string log, string q)
    {
        if (!string.IsNullOrEmpty(q)) log += "\n" + q;
    }
}
