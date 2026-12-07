using System.Collections.Generic;
using UnityEngine;

/// <summary>小型 RPG 委託板：每日三格刷新，同時只能接一單。</summary>
public static class QuestBoard
{
    public enum Cond { ScheduleTrain, ScheduleStudy, ScheduleWork, BattleWin, TrialClear, TrialScore, SpendGold, GainOre }

    public class Def
    {
        public string id, name, desc;
        public Cond cond;
        public int need;
        public int gold, potion, ward, ore, might, intellect;
    }

    public static readonly Def[] Catalog =
    {
        new Def { id = "q_train", name = "業火特訓", desc = "完成業火修煉 2 次", cond = Cond.ScheduleTrain, need = 2, gold = 40, might = 5 },
        new Def { id = "q_study", name = "禁書抄錄", desc = "完成魔典研讀 2 次", cond = Cond.ScheduleStudy, need = 2, gold = 35, intellect = 6 },
        new Def { id = "q_work", name = "差事加班", desc = "完成魔界差事 2 次", cond = Cond.ScheduleWork, need = 2, gold = 50 },
        new Def { id = "q_hunt", name = "討伐雜兵", desc = "回合戰勝 2 場", cond = Cond.BattleWin, need = 2, gold = 45, potion = 1 },
        new Def { id = "q_trial", name = "龍鱗證明", desc = "通過一次龍鱗試煉", cond = Cond.TrialClear, need = 1, gold = 80, might = 4 },
        new Def { id = "q_score", name = "高分試煉", desc = "試煉單場分數達 1500", cond = Cond.TrialScore, need = 1500, gold = 60, ward = 1 },
        new Def { id = "q_shop", name = "黑市消費", desc = "在黑市消費累計 60 魔幣", cond = Cond.SpendGold, need = 60, gold = 30, potion = 1 },
        new Def { id = "q_ore", name = "礦脈徵收", desc = "取得業火礦 3 塊", cond = Cond.GainOre, need = 3, gold = 55, might = 3 },
    };

    static Def Find(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        foreach (var q in Catalog) if (q.id == id) return q;
        return null;
    }

    public static Def Active => Find(Care.D.activeQuest);

    public static string[] BoardSlots(CareData d)
    {
        EnsureBoard(d);
        return new[] { d.board0, d.board1, d.board2 };
    }

    public static void EnsureBoard(CareData d)
    {
        int stamp = Care.DayStamp;
        if (d.boardStamp == stamp && !string.IsNullOrEmpty(d.board0)) return;
        d.boardStamp = stamp;
        var pool = new List<Def>(Catalog);
        // 洗牌取三
        for (int i = pool.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (pool[i], pool[j]) = (pool[j], pool[i]);
        }
        d.board0 = pool[0].id;
        d.board1 = pool[1].id;
        d.board2 = pool[2].id;
    }

    public static string Accept(CareData d, string id)
    {
        var q = Find(id);
        if (q == null) return "沒有這份委託。";
        if (!string.IsNullOrEmpty(d.activeQuest)) return "本王已有進行中的委託。先完成或放棄。";
        bool onBoard = id == d.board0 || id == d.board1 || id == d.board2;
        if (!onBoard) return "那份委託不在今日板上。";
        d.activeQuest = id;
        d.questProg = 0;
        return $"接取[{q.name}]。\n{q.desc}";
    }

    public static string Abandon(CareData d)
    {
        if (string.IsNullOrEmpty(d.activeQuest)) return "沒有進行中的委託。";
        var q = Find(d.activeQuest);
        d.activeQuest = "";
        d.questProg = 0;
        return $"已撕毀[{q?.name ?? "委託"}]。...浪費時間。";
    }

    /// <summary>在已有的 Care.Change 內呼叫。完成時回傳獎勵句，否則 null。</summary>
    public static string Notify(CareData d, Cond c, int amount = 1)
    {
        var q = Find(d.activeQuest);
        if (q == null || q.cond != c || amount <= 0) return null;

        if (c == Cond.TrialScore)
        {
            if (amount < q.need) return null;
            d.questProg = q.need;
        }
        else
        {
            d.questProg += amount;
            if (d.questProg > q.need) d.questProg = q.need;
        }

        if (d.questProg < q.need) return null;

        d.gold += q.gold;
        if (q.potion > 0) d.potion += q.potion;
        if (q.ward > 0) d.ward += q.ward;
        if (q.ore > 0) d.ore += q.ore;
        d.might += q.might;
        d.intellect += q.intellect;
        d.questsDone++;
        d.activeQuest = "";
        d.questProg = 0;
        string loot = $"完成[{q.name}]！+{q.gold}幣";
        if (q.potion > 0) loot += $" 藥x{q.potion}";
        if (q.ward > 0) loot += $" 符x{q.ward}";
        if (q.ore > 0) loot += $" 礦x{q.ore}";
        if (q.might > 0) loot += $" 戰+{q.might}";
        if (q.intellect > 0) loot += $" 智+{q.intellect}";
        return loot + "。";
    }

    public static string ProgressLine(CareData d)
    {
        var q = Find(d.activeQuest);
        if (q == null) return "進行中: 無";
        return $"進行中: {q.name} ({d.questProg}/{q.need})";
    }
}
