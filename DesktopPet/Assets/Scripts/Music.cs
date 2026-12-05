using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ayayo BGM：僅房間／試煉。
/// 角色向主題——「地獄大小姐」：優雅、帶刺、偏暗但不轟不刺；
/// 可哼的動機、中音域三角＋柔正弦，少低頻與鼓點。
/// </summary>
public class Music : MonoBehaviour
{
    const int Rate = 22050;
    static Music inst;
    AudioSource src;
    bool battleMode;

    public static void Play(bool battle)
    {
        try
        {
            EnsureListener();
            AudioListener.pause = false;
            AudioListener.volume = 1f;
            if (inst != null && inst.battleMode == battle && inst.src != null && inst.src.clip != null)
            {
                ApplyMute();
                if (Care.D.music && !inst.src.isPlaying) inst.src.Play();
                return;
            }
            if (inst != null)
            {
                Object.Destroy(inst.gameObject);
                inst = null;
            }
            var go = new GameObject("BGM");
            Object.DontDestroyOnLoad(go);
            inst = go.AddComponent<Music>();
            inst.battleMode = battle;
            inst.src = go.AddComponent<AudioSource>();
            inst.src.clip = Build(battle);
            inst.src.loop = true;
            inst.src.playOnAwake = false;
            inst.src.spatialBlend = 0f;
            inst.src.priority = 0;
            inst.src.volume = battle ? 0.36f : 0.32f;
            ApplyMute();
            if (Care.D.music) inst.src.Play();
        }
        catch (System.Exception e)
        {
            Debug.LogError("[Ayayo] BGM 失敗：" + e);
        }
    }

    public static void Refresh()
    {
        ApplyMute();
        if (inst == null || inst.src == null) return;
        if (Care.D.music && !inst.src.isPlaying) inst.src.Play();
        else if (!Care.D.music && inst.src.isPlaying) inst.src.Pause();
    }

    public static void Stop()
    {
        if (inst == null) return;
        Object.Destroy(inst.gameObject);
        inst = null;
    }

    static void ApplyMute()
    {
        if (inst == null || inst.src == null) return;
        inst.src.mute = false;
        if (!Care.D.music) inst.src.volume = 0f;
        else inst.src.volume = inst.battleMode ? 0.36f : 0.32f;
    }

    static void EnsureListener()
    {
        var listeners = Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None);
        if (listeners != null && listeners.Length > 1)
        {
            for (int i = 1; i < listeners.Length; i++) Object.Destroy(listeners[i]);
        }
        if (listeners != null && listeners.Length >= 1) return;
        var cam = Camera.main;
        if (cam != null) cam.gameObject.AddComponent<AudioListener>();
        else new GameObject("AudioListener").AddComponent<AudioListener>();
    }

    // ------------------------------------------------------------------
    // 房間主題「永劫的帽沿」：Am 漂浮；每小節必須剛好 8 個 token
    // ------------------------------------------------------------------
    static readonly string[] Melody =
    {
        // A：宣言（傲）
        "E4 - G4 A4 - B4 A4 -", "G4 E4 - C5 - B4 A4 -", "G4 - A4 - E4 - D4 -", "C4 - E4 - A3 - . .",
        // B：別扭（軟）
        "A4 - C5 B4 A4 G4 E4 -", "F4 - A4 G4 F4 E4 D4 -", "E4 - G4 A4 - C5 B4 -", "A4 - - - E4 - . .",
        // A'：再抬頭
        "E4 G4 A4 B4 C5 - B4 A4", "G4 - E4 - A4 - C5 -", "B4 A4 G4 E4 G4 A4 B4 C5", "A4 - - - . . . .",
        // C：收束
        "C5 - B4 - A4 G4 E4 -", "F4 - E4 D4 C4 - A3 -", "B3 - D4 E4 - G4 F4 -", "E4 - - - A3 - . .",
    };
    static readonly string[] Chords =
    {
        "Am", "Em", "F", "Am", "Dm", "G", "C", "Am",
        "Am", "Em", "F", "C", "Dm", "Em", "Am", "Am",
    };

    // 戰鬥「血月儀式」：暗、催、帶業火脈動（回合戰專用）
    static readonly string[] BattleMelody =
    {
        "A3 - E4 - A3 E4 G4 A4", "B4 A4 G4 E4 A4 - E4 -", "C5 - B4 A4 G4 E4 D4 -", "E4 - A3 - E4 - A4 -",
        "A4 A4 G4 E4 F4 - E4 D4", "E4 - G4 A4 B4 - C5 B4", "A4 G4 E4 - D4 E4 F4 G4", "A4 - - - E4 - A3 -",
        "E4 G4 A4 B4 C5 B4 A4 G4", "A4 - E4 - C5 - A4 -", "F4 E4 D4 C4 B3 - A3 -", "E4 - A4 - E4 - - -",
        "A4 E4 A4 E4 G4 A4 B4 C5", "B4 A4 G4 E4 A4 - . .", "C5 B4 A4 G4 F4 E4 D4 E4", "A4 - E4 - A4 - - -",
    };
    static readonly string[] BattleChords =
    {
        "Am", "Em", "Dm", "Am", "F", "Em", "Dm", "Am",
        "Am", "C", "Dm", "Em", "F", "G", "Em", "Am",
    };

    // 根音約 A2～E3 以上，避免胸腔轟鳴；多放三度／五度給墊底
    static readonly Dictionary<string, int[]> ChordNotes = new Dictionary<string, int[]>
    {
        { "Am", new[] { 45, 52, 57, 60 } }, // A2 E3 A3 C4
        { "Em", new[] { 40, 47, 52, 55 } }, // E2 B2 E3 G3
        { "F",  new[] { 41, 48, 53, 57 } }, // F2 C3 F3 A3
        { "Dm", new[] { 50, 57, 62, 65 } }, // D3 A3 D4 F4
        { "G",  new[] { 43, 50, 55, 59 } }, // G2 D3 G3 B3
        { "C",  new[] { 48, 55, 60, 64 } }, // C3 G3 C4 E4
    };

    static int Midi(string n)
    {
        string[] names = { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };
        string name = n.Substring(0, n.Length - 1);
        int oct = n[n.Length - 1] - '0';
        return System.Array.IndexOf(names, name) + (oct + 1) * 12;
    }
    static float Hz(int midi) => 440f * Mathf.Pow(2, (midi - 69) / 12f);

    static AudioClip Build(bool battle)
    {
        float bpm = battle ? 128 : 78;   // 戰鬥偏急、房間偏慢
        float eighth = 60f / bpm / 2f;
        var mel = battle ? BattleMelody : Melody;
        var chords = battle ? BattleChords : Chords;
        int bars = mel.Length;
        int total = Mathf.CeilToInt(bars * 8 * eighth * Rate);
        var buf = new float[total];
        var rnd = new System.Random(battle ? 13 : 7);

        for (int bar = 0; bar < bars; bar++)
        {
            float barT = bar * 8 * eighth;
            var ch = ChordNotes[chords[bar]];

            // 墊音
            Note(buf, barT, 8 * eighth * 0.98f, Hz(ch[1]), 2, battle ? 0.055f : 0.055f, 0, false);
            Note(buf, barT, 8 * eighth * 0.98f, Hz(ch[2]), 2, battle ? 0.045f : 0.04f, 0, false);
            if (battle)
                Note(buf, barT, 8 * eighth * 0.98f, Hz(ch[0]), 2, 0.05f, 0, false); // 低鳴根音

            // 主旋律
            var tok = mel[bar].Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < 8; i++)
            {
                if (i >= tok.Length) break;
                if (tok[i] == "-" || tok[i] == ".") continue;
                int len = 1;
                while (i + len < 8 && i + len < tok.Length && tok[i + len] == "-") len++;
                float vol = battle ? 0.17f : 0.145f;
                int wave = battle ? 0 : 1; // 戰鬥方波更銳
                Note(buf, barT + i * eighth, len * eighth * (battle ? 0.82f : 0.9f), Hz(Midi(tok[i])), wave, vol, battle ? 0.28f : 0f, !battle);
                if (!battle && len >= 2)
                    Note(buf, barT + i * eighth, len * eighth * 0.5f, Hz(Midi(tok[i]) + 12), 2, 0.025f, 0, false);
                if (battle && i % 2 == 0)
                    Note(buf, barT + i * eighth, eighth * 0.35f, Hz(Midi(tok[i]) - 12), 2, 0.04f, 0, false);
            }

            // 低音步伐
            for (int i = 0; i < 8; i += (battle ? 2 : 4))
            {
                Note(buf, barT + i * eighth, eighth * (battle ? 1.1f : 1.6f), Hz(ch[0] + (battle ? 0 : 12)), 2, battle ? 0.09f : 0.045f, 0, false);
            }

            if (!battle && bar % 4 == 3)
            {
                Note(buf, barT + 4 * eighth, eighth * 1.2f, Hz(ch[3]), 1, 0.04f, 0, false);
                Note(buf, barT + 6 * eighth, eighth * 0.8f, Hz(ch[2]), 1, 0.03f, 0, false);
            }

            // 鼓：戰鬥四拍踢＋弱拍點
            if (battle)
            {
                for (int i = 0; i < 8; i++)
                {
                    float tt = barT + i * eighth;
                    if (i % 2 == 0) Kick(buf, tt, i % 4 == 0 ? 0.14f : 0.08f);
                    if (i % 2 == 1) SoftTick(buf, tt, rnd);
                }
            }
            else if (bar % 2 == 0)
                Kick(buf, barT, 0.05f);
        }

        SoftLowpass(buf, battle ? 0 : 2);

        float peak = 0.001f;
        foreach (var v in buf) peak = Mathf.Max(peak, Mathf.Abs(v));
        float g = 0.72f / peak;
        for (int i = 0; i < buf.Length; i++) buf[i] *= g;

        var clip = AudioClip.Create(battle ? "Ayayo_Trial" : "Ayayo_Theme", total, 1, Rate, false);
        clip.SetData(buf, 0);
        return clip;
    }

    static void Note(float[] buf, float start, float dur, float hz, int wave, float vol, float duty, bool vibrato)
    {
        int s0 = (int)(start * Rate), n = (int)((dur + 0.05f) * Rate);
        double ph = 0;
        for (int i = 0; i < n && s0 + i < buf.Length; i++)
        {
            float t = i / (float)Rate;
            float atk = 0.02f, rel = 0.06f;
            float env = t < atk ? t / atk : 1f;
            if (t > dur) env *= Mathf.Clamp01(1 - (t - dur) / rel);
            else env *= Mathf.Lerp(1f, 0.78f, Mathf.Clamp01((t - atk) / Mathf.Max(0.01f, dur - atk)));
            float f = hz * (vibrato && t > 0.15f ? 1 + 0.0025f * Mathf.Sin(t * 2 * Mathf.PI * 3.5f) : 1);
            ph += f / Rate; ph -= System.Math.Floor(ph);
            float v;
            if (wave == 2) v = Mathf.Sin((float)(ph * 2 * Mathf.PI));
            else if (wave == 1) v = (float)(ph < 0.5 ? ph * 4 - 1 : 3 - ph * 4);
            else v = ph < (duty <= 0 ? 0.5f : duty) ? 1f : -1f;
            buf[s0 + i] += v * vol * env;
        }
    }

    static void SoftLowpass(float[] buf, int taps)
    {
        if (taps < 1) return;
        var tmp = new float[buf.Length];
        for (int i = 0; i < buf.Length; i++)
        {
            float s = 0; int c = 0;
            for (int k = -taps; k <= taps; k++)
            {
                int j = i + k;
                if (j < 0 || j >= buf.Length) continue;
                s += buf[j]; c++;
            }
            tmp[i] = s / c;
        }
        System.Array.Copy(tmp, buf, buf.Length);
    }

    static void Kick(float[] buf, float start, float vol)
    {
        int s0 = (int)(start * Rate), n = (int)(0.1f * Rate);
        double ph = 0;
        for (int i = 0; i < n && s0 + i < buf.Length; i++)
        {
            float t = i / (float)Rate;
            ph += Mathf.Lerp(100, 58, t / 0.1f) / Rate;
            buf[s0 + i] += Mathf.Sin((float)(ph * 2 * Mathf.PI)) * vol * (1 - t / 0.1f);
        }
    }

    static void SoftTick(float[] buf, float start, System.Random rnd)
    {
        int s0 = (int)(start * Rate), n = (int)(0.04f * Rate);
        for (int i = 0; i < n && s0 + i < buf.Length; i++)
            buf[s0 + i] += ((float)rnd.NextDouble() * 2 - 1) * 0.028f * (1 - i / (float)n);
    }
}
