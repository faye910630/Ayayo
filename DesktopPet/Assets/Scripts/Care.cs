using System;
using System.IO;
using UnityEngine;

/// <summary>
/// 養成存檔：生活狀態（現實時間衰減）＋魔王曆養成屬性（只靠行程／試煉改變）。
/// 桌寵、房間、小遊戲共用 persistentDataPath/care.json。
/// </summary>
[Serializable]
public class CareData
{
    // 生活狀態 0~100（現實時間 Decay）
    public float hunger = 80, clean = 80, mood = 70, energy = 80;
    public bool sleeping;
    public long last;            // 上次存檔（unix 秒）
    public int bestCatch;        // 舊版接糖果紀錄（保留相容）
    public int bestTrial;        // 龍鱗試煉最佳分數
    public string say = "";      // 最近說的話（房間顯示用）
    public bool spear = true;    // 有沒有背著業火鐮（舊欄位名 spear）
    public bool music = true;    // BGM 開關
    public bool autostart;       // Windows 開機自動啟動桌寵
    public bool allowWander;     // 允許自行遊蕩（預設 false＝站著；舊存檔缺欄位也是 false）
    public bool menuRestore;     // 選單攀爬時，全放大窗才丟鐮。預設關
    public bool wanderRestore;   // 遊蕩抽到爬窗時，全放大窗才丟鐮。預設關
    public bool lockMonitor;     // 自己走路不跨螢幕；拖曳仍可換螢幕。預設開
    public int settingsVer;      // 0＝舊存檔，載入時補上鎖定螢幕預設

    // 放大窗丟鐮還原：縮窗比例與座標（care.json 可改）
    public float restoreShrink = 0.70f;  // 縮小後寬高占該螢幕工作區的比例
    public int restoreX = -1, restoreY = -1;  // restoreX=-1＝水平置中；縮小後底邊固定觸底，restoreY 保留不用
    public int restoreBtnDx, restoreBtnDy;    // 還原鈕相對窗框右上角；0＝自動推算

    // 魔王曆養成（行程推進）
    public int year = 1, month = 1, day = 1;   // 統治第 year 年
    public int gold = 100;                     // 魔幣
    public float stress;                       // 壓力 0~100
    public float might = 20, intellect = 20, grace = 20, charm = 20, morale = 20; // 0~999
    public bool pendingTrialDay;               // 今日行程選了試煉，結算後再過一天
    public bool endingSeen;                    // 已看過終焉評定

    // 本週安排（0=週一 … 6=週日；值 = Schedule.Id，預設混搭）
    public int w0 = 0, w1 = 1, w2 = 3, w3 = 6, w4 = 0, w5 = 4, w6 = 6;

    // —— 小型 RPG ——
    public int potion = 2;                     // 傷藥
    public int ward;                           // 護符（戰鬥減傷一次）
    public int ore;                            // 業火礦
    public string activeQuest = "";            // 進行中委託 id
    public int questProg;                      // 委託進度
    public string board0 = "", board1 = "", board2 = ""; // 今日委託板三格
    public int boardStamp = -1;                // 上次刷新的曆日序號
    public int battlesWon;                     // 回合戰勝場
    public int questsDone;                     // 完成委託數
    public string visitedMaps = "";            // 已探索地區 id，逗號分隔
    public string worldAt = "capital";         // 世界地圖目前位置
    public bool cg1Seen;                       // 第一章 CG（開戰前）已看
    public bool cg2Seen;                       // 第二章 CG（沉眠前）已看
}

public static class Care
{
    const float HungerPerHour = 8f, CleanPerHour = 5f, MoodPerHour = 6f, EnergyPerHour = 6f;
    const float SleepEnergyPerHour = 60f;
    public const int DaysPerMonth = 30, MonthsPerYear = 12, EndingYear = 3;

    public static CareData D = new CareData();
    static string PathFile => Path.Combine(Application.persistentDataPath, "care.json");
    static DateTime lastWriteSeen;

    public static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    public static string DateText => $"第{D.year}年 {D.month}月{D.day}日";
    public static int DayStamp => (D.year - 1) * (MonthsPerYear * DaysPerMonth) + (D.month - 1) * DaysPerMonth + D.day;

    public static void Load()
    {
        try
        {
            if (File.Exists(PathFile))
            {
                D = JsonUtility.FromJson<CareData>(File.ReadAllText(PathFile)) ?? new CareData();
                lastWriteSeen = File.GetLastWriteTimeUtc(PathFile);
            }
        }
        catch (Exception e) { Debug.LogWarning("[Ayayo] care.json 讀取失敗：" + e.Message); }
        if (D.year < 1) D.year = 1;
        if (D.month < 1) D.month = 1;
        if (D.day < 1) D.day = 1;
        if (D.last == 0) D.last = Now;
        NormalizeRestore();
        NormalizeSwitches();
        Decay(Mathf.Min(Now - D.last, 12 * 3600));
        D.last = Now;
    }

    /// <summary>舊存檔缺欄位時 JsonUtility 會給 0；補上縮窗預設值。</summary>
    static void NormalizeRestore()
    {
        if (D.restoreShrink <= 0.01f)
        {
            D.restoreShrink = 0.70f;
            if (D.restoreX == 0 && D.restoreY == 0) { D.restoreX = -1; D.restoreY = -1; }
        }
        D.restoreShrink = Mathf.Clamp(D.restoreShrink, 0.35f, 0.95f);
    }

    /// <summary>舊存檔缺欄位時布林會是 false。鎖定螢幕預設要開，只在第一次升級時補上。</summary>
    static void NormalizeSwitches()
    {
        if (D.settingsVer >= 1) return;
        D.lockMonitor = true;
        D.menuRestore = false;
        D.wanderRestore = false;
        D.settingsVer = 1;
    }

    public static void Save()
    {
        D.last = Now;
        try
        {
            File.WriteAllText(PathFile, JsonUtility.ToJson(D, true));
            lastWriteSeen = File.GetLastWriteTimeUtc(PathFile);
        }
        catch (Exception e) { Debug.LogWarning("[Ayayo] care.json 存檔失敗：" + e.Message); }
    }

    public static bool ChangedOnDisk()
    {
        try { return File.Exists(PathFile) && File.GetLastWriteTimeUtc(PathFile) != lastWriteSeen; }
        catch { return false; }
    }

    /// <summary>現實時間只動生活狀態，不動養成屬性。</summary>
    static void Decay(float sec)
    {
        if (sec <= 0) return;
        float h = sec / 3600f;
        D.hunger -= HungerPerHour * h;
        D.clean -= CleanPerHour * h;
        D.mood -= MoodPerHour * h * (D.hunger < 20 || D.clean < 20 ? 2f : 1f);
        if (D.sleeping) D.energy += SleepEnergyPerHour * h;
        else D.energy -= EnergyPerHour * h;
        if (D.sleeping && D.energy >= 100) D.sleeping = false;
        Clamp();
    }

    public static void Clamp()
    {
        D.hunger = Mathf.Clamp(D.hunger, 0, 100);
        D.clean = Mathf.Clamp(D.clean, 0, 100);
        D.mood = Mathf.Clamp(D.mood, 0, 100);
        D.energy = Mathf.Clamp(D.energy, 0, 100);
        D.stress = Mathf.Clamp(D.stress, 0, 100);
        D.might = Mathf.Clamp(D.might, 0, 999);
        D.intellect = Mathf.Clamp(D.intellect, 0, 999);
        D.grace = Mathf.Clamp(D.grace, 0, 999);
        D.charm = Mathf.Clamp(D.charm, 0, 999);
        D.morale = Mathf.Clamp(D.morale, 0, 999);
        if (D.gold < 0) D.gold = 0;
        if (D.potion < 0) D.potion = 0;
        if (D.ward < 0) D.ward = 0;
        if (D.ore < 0) D.ore = 0;
    }

    public static void Change(Action<CareData> f)
    {
        Load();
        f(D);
        Clamp();
        Save();
    }

    /// <summary>魔王曆推進一天（30 日→月，12 月→年）。跨入滿三年時提示終焉。</summary>
    public static void AdvanceDay()
    {
        int y0 = D.year;
        D.day++;
        if (D.day > DaysPerMonth) { D.day = 1; D.month++; }
        if (D.month > MonthsPerYear) { D.month = 1; D.year++; }
        if (D.year >= EndingYear && y0 < EndingYear && !D.endingSeen)
            D.say = "統治滿三年了。可以打開「終焉評定」看稱號。……或繼續當暴君。";
    }

    public static bool ForceRest => D.hunger < 15 || D.stress >= 90 || D.energy < 8;

    // ---------------------------------------------------------------- 照顧動作
    public static string Feed() { string s = null; Change(d => { if (d.hunger > 95) { s = Lines.Full(); return; } d.hunger += 30; d.mood += 5; d.stress = Mathf.Max(0, d.stress - 2); s = Lines.Feed(); d.say = s; }); return s; }

    /// <summary>快速回魔：花少量魔幣瞬回魔力（不佔行程）。</summary>
    public static string QuickMana()
    {
        string s = null;
        Change(d =>
        {
            if (d.energy >= 98) { s = "魔力已滿。別浪費魔幣。"; d.say = s; return; }
            const int cost = 15;
            if (d.gold < cost) { s = $"魔幣不夠。回魔需要 {cost}。"; d.say = s; return; }
            d.gold -= cost;
            float before = d.energy;
            d.energy = Mathf.Min(100, d.energy + 35);
            s = $"注入業火精華。魔力 {(int)before}→{(int)d.energy}  (-{cost}幣)。";
            d.say = s;
        });
        return s;
    }
    public static string Bath() { string s = null; Change(d => { d.clean = 100; d.mood += 3; d.stress = Mathf.Max(0, d.stress - 3); s = Lines.Bath(); d.say = s; }); return s; }
    public static string Play() { string s = null; Change(d => { if (d.energy < 10) { s = Lines.Tired(); return; } d.mood += 15; d.energy -= 8; d.hunger -= 4; d.charm += 1; s = Lines.Play(); d.say = s; }); return s; }
    public static string ToggleSleep() { string s = null; Change(d => { d.sleeping = !d.sleeping; s = d.sleeping ? Lines.Sleep() : Lines.Wake(); d.say = s; }); return s; }

    public static void TrialResult(int score, bool cleared)
    {
        Change(d =>
        {
            d.mood += Mathf.Min(30, score / 400f) + (cleared ? 10 : 0);
            d.hunger -= 6; d.energy -= 10;
            d.stress += cleared ? 4 : 8;
            d.might += Mathf.Clamp(score / 200f, 2, 18) + (cleared ? 8 : 2);
            d.morale += cleared ? 6 : 2;
            if (score > d.bestTrial) d.bestTrial = score;
            d.say = Lines.Trial(cleared);
            string q1 = cleared ? QuestBoard.Notify(d, QuestBoard.Cond.TrialClear, 1) : null;
            string q2 = QuestBoard.Notify(d, QuestBoard.Cond.TrialScore, score);
            if (!string.IsNullOrEmpty(q1)) d.say += "\n" + q1;
            if (!string.IsNullOrEmpty(q2)) d.say += "\n" + q2;
            if (d.pendingTrialDay)
            {
                d.pendingTrialDay = false;
                AdvanceDay();
                d.say += "\n(魔王曆推進: " + DateText + ")";
            }
        });
    }

    public static void GameResult(int score)
    {
        Change(d =>
        {
            d.mood += Mathf.Min(30, score / 2f);
            d.hunger -= 5; d.energy -= 6;
            if (score > d.bestCatch) d.bestCatch = score;
            d.say = score > 20 ? "接到好多！" : "……再玩一次。";
        });
    }

    /// <summary>終焉後再開新局：養成歸零，保留試煉紀錄與設定。</summary>
    public static void NewReign()
    {
        Change(d =>
        {
            d.year = 1; d.month = 1; d.day = 1;
            d.gold = 100; d.stress = 0;
            d.might = d.intellect = d.grace = d.charm = d.morale = 20;
            d.endingSeen = false;
            d.pendingTrialDay = false;
            d.hunger = 80; d.clean = 80; d.mood = 70; d.energy = 80;
            d.sleeping = false;
            d.w0 = 0; d.w1 = 1; d.w2 = 3; d.w3 = 6; d.w4 = 0; d.w5 = 4; d.w6 = 6;
            d.potion = 2; d.ward = 0; d.ore = 0;
            d.activeQuest = ""; d.questProg = 0;
            d.board0 = d.board1 = d.board2 = ""; d.boardStamp = -1;
            d.battlesWon = 0; d.questsDone = 0;
            d.say = "新的統治開始了。……別讓本王失望。";
        });
    }

    public static int ItemCount(string id) =>
        id == "potion" ? D.potion : id == "ward" ? D.ward : id == "ore" ? D.ore : 0;

    public static void AddItem(string id, int n)
    {
        if (id == "potion") D.potion += n;
        else if (id == "ward") D.ward += n;
        else if (id == "ore") D.ore += n;
    }

    public static string Mutter() => Lines.Mutter(D);
}
