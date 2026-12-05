using System;
using System.Diagnostics;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>
/// 進入點。同一個 AyayoPet.exe 依命令列參數開不同的視窗：
///   （沒有參數）   桌寵：透明、無邊框、置頂
///   -room          Ayayo 的房間（照顧、對話）
///   -game trial    試煉「龍鱗彈幕」
///   -map forge|archive|market   格子探險地圖
/// </summary>
public class Boot : MonoBehaviour
{
    public static string Mode = "pet";
    public static string Game = "catch";
    public static string MapId = "forge";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoCreate()
    {
        if (FindFirstObjectByType<Boot>() == null) new GameObject("Boot").AddComponent<Boot>();
    }

    void Awake()
    {
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "-room") Mode = "room";
            else if (args[i] == "-game") { Mode = "game"; if (i + 1 < args.Length) Game = args[i + 1]; }
            else if (args[i] == "-map")
            {
                Mode = "map";
                if (i + 1 < args.Length && !args[i + 1].StartsWith("-")) MapId = args[i + 1];
            }
        }

        Application.targetFrameRate = 60;
        QualitySettings.vSyncCount = 0;
        Application.runInBackground = true;
        Care.Load();
        Care.Save();
        if (Mode == "pet") AutoStart.SyncFromCare();

        if (Mode == "room") { gameObject.AddComponent<RoomScene>(); return; }
        if (Mode == "game") { gameObject.AddComponent<DanmakuGame>(); return; }
        if (Mode == "map")
        {
            RoomScene.PendingMapId = MapId;
            gameObject.AddComponent<RoomScene>();
            return;
        }

        gameObject.AddComponent<DesktopWindow>();
        MakeCamera(DesktopWindow.Canvas, DesktopWindow.Canvas, new Vector2(0, DesktopWindow.Canvas / 2f), new Color(0, 0, 0, 0));
        var pet = new GameObject("Ayayo");
        pet.AddComponent<PetRig>();
        pet.AddComponent<Pet>();
    }

    /// <summary>正交相機：1 world unit = 1 點陣格。</summary>
    public static Camera MakeCamera(int w, int h, Vector2 center, Color bg)
    {
        var camGo = new GameObject("Camera") { tag = "MainCamera" };
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = h / 2f;
        cam.transform.position = new Vector3(center.x, center.y, -10f);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = bg;
        cam.allowHDR = false;
        cam.allowMSAA = false;
        if (camGo.GetComponent<AudioListener>() == null) camGo.AddComponent<AudioListener>();
        return cam;
    }
}

/// <summary>開其他視窗（房間、小遊戲）：再啟動一次自己這個 exe，帶不同參數。</summary>
public static class Launcher
{
    public const string RoomTitle = "永劫焚獄";
    public const string TrialTitle = "龍鱗試煉";
    public const string MapTitle = "魔界探險";

    public static void Open(string args, string title)
    {
        // 已經開著就叫到前面
        var h = Win32.FindWindowW(null, title);
        if (h != IntPtr.Zero) { Win32.ShowWindow(h, 9 /* SW_RESTORE */); Win32.SetForegroundWindow(h); return; }
#if UNITY_EDITOR
        Debug.Log("[Ayayo] 編輯器裡不開新視窗：" + args);
#else
        try
        {
            string exe = Process.GetCurrentProcess().MainModule.FileName;
            Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false });
        }
        catch (Exception e) { Debug.LogError("[Ayayo] 開啟失敗：" + e); }
#endif
    }

    public static void Room() => Open("-room", RoomTitle);
    public static void Trial() => Open("-game trial", TrialTitle);
    /// <summary>同窗探險：若房間已開就聚焦；否則開房間並帶入地圖。</summary>
    public static void Map(string site)
    {
        RoomScene.PendingMapId = site;
        Open("-room", RoomTitle);
    }
}

/// <summary>一般（有邊框）視窗的共用設定：大小、標題。</summary>
public static class AppWindow
{
    public static void Setup(int w, int h, int zoom, string title, MonoBehaviour host)
    {
        Screen.SetResolution(w * zoom, h * zoom, FullScreenMode.Windowed);
        host.StartCoroutine(SetTitle(title));
    }

    static System.Collections.IEnumerator SetTitle(string title)
    {
        yield return null;
        yield return null;
#if !UNITY_EDITOR
        var h = DesktopWindow.FindMyWindow();
        if (h != IntPtr.Zero) Win32.SetWindowTextW(h, title);
#endif
    }
}
