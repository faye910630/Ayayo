using System;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>
/// Windows 開機自動啟動：在使用者「啟動」資料夾放一個小 .cmd，登入後會開桌寵。
/// 不需要系統管理員權限；開關存在 care.json 的 autostart，並以實際檔案為準。
/// </summary>
public static class AutoStart
{
    const string FileName = "Ayayo.cmd";

    static string StartupDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup));

    static string CmdPath => Path.Combine(StartupDir, FileName);

    public static bool IsEnabled
    {
        get
        {
            try { return File.Exists(CmdPath); }
            catch { return false; }
        }
    }

    /// <summary>寫入或刪除啟動腳本；成功回傳 true。</summary>
    public static bool Set(bool on)
    {
#if UNITY_EDITOR
        Debug.Log("[Ayayo] 編輯器不改開機啟動：" + on);
        return true;
#else
        try
        {
            if (on)
            {
                string exe = Process.GetCurrentProcess().MainModule?.FileName;
                if (string.IsNullOrEmpty(exe) || !File.Exists(exe))
                {
                    Debug.LogWarning("[Ayayo] 找不到 exe，無法設定開機啟動");
                    return false;
                }
                Directory.CreateDirectory(StartupDir);
                // start "" 避免路徑空白被當成視窗標題
                File.WriteAllText(CmdPath,
                    "@echo off\r\n" +
                    "if exist \"" + exe + "\" start \"\" \"" + exe + "\"\r\n");
            }
            else if (File.Exists(CmdPath))
            {
                File.Delete(CmdPath);
            }
            return IsEnabled == on;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Ayayo] 開機啟動設定失敗：" + e.Message);
            return false;
        }
#endif
    }

    /// <summary>依 care.json 偏好同步實際啟動檔（exe 搬過路徑時可重寫）。</summary>
    public static void SyncFromCare()
    {
        if (Care.D.autostart != IsEnabled) Set(Care.D.autostart);
        else if (Care.D.autostart) Set(true);   // 已開著也重寫一次，路徑才正確
    }
}
