using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 一鍵建置：建立只有 Boot 物件的場景、套用透明視窗需要的設定，輸出 Build/AyayoPet.exe。
/// 選單：Ayayo > Build Windows
/// 批次：Unity.exe -batchmode -quit -projectPath DesktopPet -executeMethod BuildScript.Build -logFile build.log
/// </summary>
public static class BuildScript
{
    const string ScenePath = "Assets/Scenes/Main.unity";

    [MenuItem("Ayayo/Setup Project")]
    public static void Setup()
    {
        AssetDatabase.Refresh();
        Directory.CreateDirectory("Assets/Scenes");
        if (!File.Exists(ScenePath))
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("Boot").AddComponent<Boot>();
            EditorSceneManager.SaveScene(scene, ScenePath);
        }
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

        PlayerSettings.companyName = "Faye";
        PlayerSettings.productName = "Ayayo";
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 120;
        PlayerSettings.defaultScreenHeight = 120;
        PlayerSettings.resizableWindow = false;
        PlayerSettings.usePlayerLog = true;
        PlayerSettings.allowFullscreenSwitch = false;
        PlayerSettings.runInBackground = true;
        PlayerSettings.visibleInBackground = true;
        PlayerSettings.forceSingleInstance = false;   // 房間、小遊戲是另外開的同一個 exe
        PlayerSettings.SplashScreen.show = false;
        // 透明視窗需要：DX11、關掉 DXGI flip model
        PlayerSettings.useFlipModelSwapchain = false;
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11 });
        PlayerSettings.colorSpace = ColorSpace.Gamma;
        // 圖示：火種點陣圖（Assets/Icons/flame.png = ember_seed）
        ApplyEmberIcon();
        AssetDatabase.SaveAssets();
    }

    static void ApplyEmberIcon()
    {
        const string path = "Assets/Icons/flame.png";
        AssetDatabase.ImportAsset(path);
        var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (icon == null)
        {
            AssetDatabase.ImportAsset("Assets/Icons/ember_seed.png");
            icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Icons/ember_seed.png");
        }
        if (icon == null) { Debug.LogWarning("[Ayayo] 找不到火種圖示"); return; }

        var standalone = UnityEditor.Build.NamedBuildTarget.Standalone;
        int[] sizes = PlayerSettings.GetIconSizes(standalone, IconKind.Application);
        if (sizes == null || sizes.Length == 0) sizes = new[] { 256, 128, 64, 48, 32, 16 };
        var icons = new Texture2D[sizes.Length];
        for (int i = 0; i < sizes.Length; i++) icons[i] = icon;
        PlayerSettings.SetIcons(standalone, icons, IconKind.Application);
        // 舊 API 備援（部分 Unity 版本 Explorer 仍看這個）
        PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
        Debug.Log("[Ayayo] EXE icon = 火種點陣 " + path + " x" + sizes.Length);
    }

    [MenuItem("Ayayo/Build Windows")]
    public static void Build()
    {
        Setup();
        var outExe = Path.GetFullPath("Build/AyayoPet.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(outExe));
        var opts = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = outExe,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
        };
        var report = BuildPipeline.BuildPlayer(opts);
        Debug.Log("AYAYO BUILD RESULT: " + report.summary.result + " -> " + opts.locationPathName);
        if (report.summary.result == BuildResult.Succeeded)
            TryStampIco(outExe);
        if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }

    /// <summary>建置後用 rcedit 再蓋一次 ICO，確保檔案總管顯示火種圖。</summary>
    static void TryStampIco(string exePath)
    {
        var ico = Path.GetFullPath("Assets/Icons/ember_seed.ico");
        if (!File.Exists(ico)) ico = Path.GetFullPath("../ember_seed.ico");
        if (!File.Exists(ico)) return;
        var rcedit = Path.GetFullPath("Tools/rcedit-x64.exe");
        if (!File.Exists(rcedit)) rcedit = Path.GetFullPath("../Tools/rcedit-x64.exe");
        if (!File.Exists(rcedit))
        {
            Debug.Log("[Ayayo] 無 rcedit，略過外部 ICO 烙印（仍使用 PlayerSettings 圖示）");
            return;
        }
        try
        {
            var p = new System.Diagnostics.Process();
            p.StartInfo.FileName = rcedit;
            p.StartInfo.Arguments = "\"" + exePath + "\" --set-icon \"" + ico + "\"";
            p.StartInfo.UseShellExecute = false;
            p.StartInfo.CreateNoWindow = true;
            p.Start();
            p.WaitForExit(30000);
            Debug.Log("[Ayayo] rcedit icon exit=" + p.ExitCode + " ico=" + ico);
        }
        catch (System.Exception e) { Debug.LogWarning("[Ayayo] rcedit 失敗：" + e.Message); }
    }
}
