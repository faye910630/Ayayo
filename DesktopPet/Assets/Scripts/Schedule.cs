using UnityEngine;

/// <summary>
/// 魔王曆養成：本週先排七天，再「執行今日」。
/// 執行 → 改數值 → AdvanceDay；試煉類先開遊戲，結算後再過一天。
/// </summary>
public static class Schedule
{
    public enum Id
    {
        Train = 0,   // 業火修煉
        Study = 1,   // 魔典研讀
        Etiquette = 2, // 儀態調教
        Work = 3,    // 魔界差事
        Party = 4,   // 魔宴交際
        Trial = 5,   // 龍鱗試煉
        Rest = 6,    // 沉眠休養
    }

    public struct Info
    {
        public Id id;
        public string label;
        public string hint;
    }

    public static readonly string[] WeekdayNames = { "週一", "週二", "週三", "週四", "週五", "週六", "週日" };

    public static readonly Info[] All =
    {
        // hint 只用點陣字有的字；短，避免行程面板破框
        new Info { id = Id.Train, label = "業火修煉", hint = "戰+ 威+  耗魔壓" },
        new Info { id = Id.Study, label = "魔典研讀", hint = "智+  耗魔" },
        new Info { id = Id.Etiquette, label = "儀態調教", hint = "氣+ 魅+  耗幣" },
        new Info { id = Id.Work, label = "魔界差事", hint = "幣+  壓+" },
        new Info { id = Id.Party, label = "魔宴交際", hint = "魅+ 愉+  耗幣" },
        new Info { id = Id.Trial, label = "龍鱗試煉", hint = "開戰，結算後過一天" },
        new Info { id = Id.Rest, label = "沉眠休養", hint = "壓- 魔+  過一天" },
    };

    /// <summary>0=週一 … 6=週日（依魔王曆日序）。</summary>
    public static int Weekday => Mathf.Abs((Care.DayStamp - 1) % 7);

    public static string WeekdayLabel => WeekdayNames[Weekday];

    public static Info InfoOf(Id id)
    {
        foreach (var i in All) if (i.id == id) return i;
        return All[All.Length - 1];
    }

    public static Id GetPlan(CareData d, int day)
    {
        int v = day switch
        {
            0 => d.w0, 1 => d.w1, 2 => d.w2, 3 => d.w3,
            4 => d.w4, 5 => d.w5, _ => d.w6
        };
        if (v < 0 || v > (int)Id.Rest) v = (int)Id.Rest;
        return (Id)v;
    }

    public static void SetPlan(CareData d, int day, Id id)
    {
        int v = (int)id;
        switch (day)
        {
            case 0: d.w0 = v; break;
            case 1: d.w1 = v; break;
            case 2: d.w2 = v; break;
            case 3: d.w3 = v; break;
            case 4: d.w4 = v; break;
            case 5: d.w5 = v; break;
            default: d.w6 = v; break;
        }
    }

    public static Id CyclePlan(Id cur)
    {
        int n = ((int)cur + 1) % All.Length;
        return (Id)n;
    }

    public static Id TodayId
    {
        get
        {
            var id = GetPlan(Care.D, Weekday);
            if (Care.ForceRest) return Id.Rest;
            return id;
        }
    }

    /// <summary>執行本週安排的「今天」那一格。</summary>
    public static string DoToday(out bool needTrial) => Do(TodayId, out needTrial);

    public static bool Locked(Id id, out string reason)
    {
        reason = null;
        var d = Care.D;
        if (d.sleeping) { reason = "……先把本王叫醒。沉眠中無法排行程。"; return true; }
        if (Care.ForceRest && id != Id.Rest)
        {
            reason = d.stress >= 90 ? "壓力爆表。今日只准休養，否則本王會炸掉桌面。"
                : d.hunger < 15 ? "血食見底。先獻祭品，或選沉眠休養。"
                : "魔力見底。今日強制休養。";
            return true;
        }
        switch (id)
        {
            case Id.Train:
                if (d.energy < 20) { reason = "魔力不足，修煉不了。去休養或吃祭品。"; return true; }
                break;
            case Id.Study:
                if (d.energy < 15) { reason = "唸不動魔典。……本王不是承認自己累。"; return true; }
                break;
            case Id.Etiquette:
                if (d.gold < 15) { reason = "儀態調教要繳學費。魔幣不夠，寒酸。"; return true; }
                break;
            case Id.Party:
                if (d.gold < 20) { reason = "魔宴沒有魔幣？被門房趕出去哦。"; return true; }
                if (d.energy < 12) { reason = "虛到赴宴？想當屍體裝飾嗎。"; return true; }
                break;
            case Id.Work:
                if (d.stress >= 85) { reason = "再差事本王就要叛逃……去休養。"; return true; }
                break;
            case Id.Trial:
                if (d.energy < 18) { reason = "這個狀態去試煉，是去給龍鱗加餐。"; return true; }
                break;
        }
        return false;
    }

    /// <summary>執行行程。試煉回傳 needTrial=true，呼叫端開彈幕；其餘當場過一天。</summary>
    public static string Do(Id id, out bool needTrial)
    {
        needTrial = false;
        if (Locked(id, out var why)) return why;

        string msg = null;
        bool launchTrial = id == Id.Trial;
        Care.Change(d =>
        {
            switch (id)
            {
                case Id.Train:
                    d.might += Rand(8, 14);
                    d.morale += Rand(3, 6);
                    d.energy -= Rand(12, 18);
                    d.stress += Rand(6, 10);
                    d.hunger -= Rand(4, 8);
                    d.clean -= 2;
                    msg = Lines.Pick(
                        "業火修煉結束。肌肉……不，是龍鱗在發熱。",
                        "今日的修煉讓戰力又攀升了。凡人，鼓掌。",
                        "汗水？那是蒸騰的魔力。本王才沒有很努力。");
                    AppendQuest(ref msg, QuestBoard.Notify(d, QuestBoard.Cond.ScheduleTrain, 1));
                    break;
                case Id.Study:
                    d.intellect += Rand(9, 15);
                    d.energy -= Rand(8, 14);
                    d.mood -= Rand(1, 3);
                    d.stress += Rand(2, 5);
                    msg = Lines.Pick(
                        "魔典研讀完畢。你的智商相對下降了。",
                        "禁書的邊注寫著：眷屬很吵。本王同意。",
                        "知識就是力量。力量就是本王。同義反覆。");
                    AppendQuest(ref msg, QuestBoard.Notify(d, QuestBoard.Cond.ScheduleStudy, 1));
                    break;
                case Id.Etiquette:
                    d.gold -= 15;
                    d.grace += Rand(7, 12);
                    d.charm += Rand(4, 8);
                    d.stress += Rand(2, 4);
                    d.energy -= 4;
                    msg = Lines.Pick(
                        "儀態調教結束。站姿、毒舌角度、帽沿傾角，全部完美。",
                        "氣質上升了。你還是那麼沒氣質。平衡。",
                        "魔王的優雅不是天生的……好吧有一點是。");
                    break;
                case Id.Work:
                    int pay = Rand(25, 45);
                    d.gold += pay;
                    d.might += Rand(1, 3);
                    d.stress += Rand(8, 14);
                    d.clean -= Rand(4, 8);
                    d.energy -= Rand(6, 10);
                    d.morale += 1;
                    msg = Lines.Pick(
                        $"魔界差事完畢。賺了 {pay} 魔幣。勞力活配得上本王嗎？勉強。",
                        $"收工。錢包+{pay}。脊背的詛咒+一點點。",
                        $"差事結束。錢進帳了，尊嚴暫時典當。");
                    AppendQuest(ref msg, QuestBoard.Notify(d, QuestBoard.Cond.ScheduleWork, 1));
                    break;
                case Id.Party:
                    d.gold -= 20;
                    d.charm += Rand(8, 13);
                    d.mood += Rand(8, 14);
                    d.energy -= Rand(8, 12);
                    d.hunger -= 3;
                    d.stress = Mathf.Max(0, d.stress - 2);
                    msg = Lines.Pick(
                        "魔宴結束。社交值上升，肝指數……魔王沒有肝。",
                        "交際場上本王最耀眼。你負責拍手。",
                        "酒？本王喝的是業火特調。你不准學。");
                    break;
                case Id.Trial:
                    d.pendingTrialDay = true;
                    msg = Lines.Pick(
                        "龍鱗試煉，出發。別死得太難看。",
                        "去證明你不是廢物。……本王在旁觀。",
                        "試煉開始。回來再給你過一天的曆法戳記。");
                    break;
                case Id.Rest:
                    d.stress = Mathf.Max(0, d.stress - Rand(18, 28));
                    d.energy = Mathf.Min(100, d.energy + Rand(25, 40));
                    d.mood += Rand(2, 6);
                    d.hunger -= 2;
                    msg = Lines.Pick(
                        "沉眠休養完畢。壓力散去，毒舌能量回充。",
                        "睡了一覺。世界還沒被別人統治掉，及格。",
                        "休養結束。准許你繼續煩本王。");
                    break;
            }

            if (!launchTrial)
            {
                if (Random.value < 0.22f) msg += "\n" + RandomEvent(d);
                Care.AdvanceDay();
                msg += $"\n-- {Care.DateText}  魔幣 {d.gold}  壓力 {(int)d.stress}。";
            }
            d.say = msg;
            d.sleeping = false;
        });
        needTrial = launchTrial;
        return msg;
    }

    static string RandomEvent(CareData d)
    {
        int r = Random.Range(0, 8);
        switch (r)
        {
            case 0:
                d.gold += 12; d.mood += 3;
                return "[事件] 路邊撿到遺失的魔幣袋。...本王不是小偷, 是拾荒魔王。";
            case 1:
                d.stress += 5; d.morale += 2;
                return "[事件] 有使者來挑釁。本王用眼神殺死了他的勇氣。";
            case 2:
                d.intellect += 3; d.energy -= 2;
                return "[事件] 夜讀禁書到太晚。知識+, 黑眼圈也+。";
            case 3:
                d.charm += 4; d.gold -= 5;
                return "[事件] 強制參加茶會。魅力上升, 錢包流血。";
            case 4:
                d.might += 3; d.clean -= 4;
                return "[事件] 與流浪惡靈比武。贏了, 衣服髒了。";
            case 5:
                d.stress = Mathf.Max(0, d.stress - 6); d.mood += 4;
                return "[事件] 眷屬默默放了點心。本王...不道謝。心領了。";
            case 6:
                d.grace += 3;
                return "[事件] 鏡子裡的自己太帥, 氣質被迫上升。";
            default:
                d.morale += 3; d.stress += 3;
                return "[事件] 深淵低語: 再強一點。本王回: 吵死了。";
        }
    }

    static void AppendQuest(ref string msg, string q)
    {
        if (!string.IsNullOrEmpty(q)) msg += "\n" + q;
    }

    static int Rand(int a, int b) => Random.Range(a, b + 1);
}
