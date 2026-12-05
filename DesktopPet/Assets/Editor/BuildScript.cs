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
        // 圖示：魔王風圓形 Ayayo（Assets/Icons/flame.png = ayayo_icon）
        AssetDatabase.ImportAsset("Assets/Icons/flame.png");
        AssetDatabase.ImportAsset("Assets/Icons/ayayo_icon.png");
        var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Icons/flame.png");
        if (icon == null) icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Icons/ayayo_icon.png");
        if (icon != null) PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Ayayo/Build Windows")]
    public static void Build()
    {
        Setup();
        var opts = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = Path.GetFullPath("Build/AyayoPet.exe"),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
        };
        var report = BuildPipeline.BuildPlayer(opts);
        Debug.Log("AYAYO BUILD RESULT: " + report.summary.result + " -> " + opts.locationPathName);
        if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }
}
