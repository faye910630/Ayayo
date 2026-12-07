using System;
using UnityEngine;

/// <summary>
/// 透明、無邊框、置頂的桌寵視窗。
/// 重點：平常固定解析度、移動用 NOZORDER，禁止每幀 SetResolution／SHOWWINDOW，否則會閃爍。
/// </summary>
public class DesktopWindow : MonoBehaviour
{
    public const int Canvas = 120;
    public const int Zoom = 1;
    public const int DefaultW = 320, DefaultH = 320;   // 固定常用大小（人＋背槍＋短泡泡）
    public static int Size => Canvas * Zoom;
    public static IntPtr Hwnd;
    static int curW = DefaultW, curH = DefaultH;
    static int lastX = int.MinValue, lastY = int.MinValue;
    static bool clickThrough = true;
    static bool wantClickThrough = true;
    public static bool ClickThrough => wantClickThrough;
    static int reapply;
    static float topmostT;
    float guardT;

    void LateUpdate()
    {
#if !UNITY_EDITOR
        if (Hwnd == IntPtr.Zero)
        {
            Hwnd = FindMyWindow();
            if (Hwnd == IntPtr.Zero) return;
            // 視窗一出現就先穿透。啟動瞬間若還不能點穿，WindowFromPoint 只會打到自己，爬窗會判定不到。
            Win32.SetWindowTextW(Hwnd, "Ayayo");
            ApplyStylesOnly();
            ApplyClickThrough();
        }
        if (reapply > 0)
        {
            reapply--;
            clickThrough = wantClickThrough;
            // 改解析度後只把窗釘回預定座標，避免每幀改樣式造成閃爍
            if (lastX != int.MinValue)
                Win32.SetWindowPos(Hwnd, IntPtr.Zero, lastX, lastY, curW, curH,
                    Win32.SWP_NOACTIVATE | Win32.SWP_NOZORDER | Win32.SWP_NOSENDCHANGING);
            if (reapply == 0) ApplyClickThrough();
            return;
        }
        // 偶爾確認置頂（不動位置／大小、不 FRAMECHANGED）
        topmostT -= Time.unscaledDeltaTime;
        if (topmostT <= 0f)
        {
            topmostT = 8f;
            Win32.SetWindowPos(Hwnd, Win32.HWND_TOPMOST, 0, 0, 0, 0,
                Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE | Win32.SWP_NOSENDCHANGING);
        }
        guardT -= Time.unscaledDeltaTime;
        if (guardT > 0) return;
        guardT = 2.5f;
        long st = Win32.GetWindowLongPtr(Hwnd, Win32.GWL_STYLE).ToInt64();
        long ex = Win32.GetWindowLongPtr(Hwnd, Win32.GWL_EXSTYLE).ToInt64();
        if ((st & 0x00C40000L) != 0 || (ex & Win32.WS_EX_LAYERED) == 0)
            ApplyStylesOnly();
#endif
    }

    void Awake()
    {
        var desk = DesktopBounds();
        int w = Mathf.Max(DefaultW, desk.W), h = Mathf.Max(DefaultH, desk.H);
        Screen.SetResolution(w, h, FullScreenMode.Windowed);
        curW = w; curH = h;
    }

    System.Collections.IEnumerator Start()
    {
        yield return null;
#if !UNITY_EDITOR
        for (int i = 0; i < 600 && Hwnd == IntPtr.Zero; i++)
        {
            Hwnd = FindMyWindow();
            if (Hwnd == IntPtr.Zero) yield return null;
        }
        // LateUpdate 可能已經先找到並套過穿透樣式
        if (Hwnd == IntPtr.Zero) { Debug.LogError("[Ayayo] 找不到自己的視窗"); yield break; }
        Debug.Log("[Ayayo] hwnd = " + Hwnd);
        Win32.SetWindowTextW(Hwnd, "Ayayo");
        ApplyStylesOnly();
        ApplyClickThrough();
        Win32.SetWindowPos(Hwnd, Win32.HWND_TOPMOST, lastX == int.MinValue ? 100 : lastX, lastY == int.MinValue ? 100 : lastY,
            curW, curH, Win32.SWP_NOACTIVATE | Win32.SWP_SHOWWINDOW | Win32.SWP_FRAMECHANGED);
        for (int i = 0; i < 8; i++)
        {
            yield return new WaitForSeconds(0.25f);
            long st = Win32.GetWindowLongPtr(Hwnd, Win32.GWL_STYLE).ToInt64();
            if ((st & 0x00C00000L) != 0) ApplyStylesOnly();
        }
#endif
    }

    static IntPtr foundHwnd;
    static uint findPid;
    static readonly System.Text.StringBuilder clsBuf = new System.Text.StringBuilder(64);
    static readonly Win32.EnumWindowsProc findProc = FindProc;

    public static IntPtr FindMyWindow()
    {
        foundHwnd = IntPtr.Zero;
        findPid = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
        Win32.EnumWindows(findProc, IntPtr.Zero);
        return foundHwnd;
    }

    [AOT.MonoPInvokeCallback(typeof(Win32.EnumWindowsProc))]
    static bool FindProc(IntPtr h, IntPtr _)
    {
        Win32.GetWindowThreadProcessId(h, out uint pid);
        if (pid != findPid) return true;
        clsBuf.Clear();
        Win32.GetClassNameW(h, clsBuf, clsBuf.Capacity);
        if (clsBuf.ToString() != "UnityWndClass") return true;
        foundHwnd = h;
        return false;
    }

    /// <summary>只改樣式／DWM，不強制 SHOWWINDOW 搬窗。</summary>
    public static void ApplyStylesOnly()
    {
        if (Hwnd == IntPtr.Zero) return;
        var m = new Win32.MARGINS { left = -1, right = -1, top = -1, bottom = -1 };
        Win32.DwmExtendFrameIntoClientArea(Hwnd, ref m);
        Win32.SetWindowLongPtr(Hwnd, Win32.GWL_STYLE, new IntPtr(unchecked((long)(Win32.WS_POPUP | Win32.WS_VISIBLE))));
        uint ex = Win32.WS_EX_LAYERED | (clickThrough ? Win32.WS_EX_TRANSPARENT : 0);
        Win32.SetWindowLongPtr(Hwnd, Win32.GWL_EXSTYLE, new IntPtr(ex));
        Win32.DwmExtendFrameIntoClientArea(Hwnd, ref m);
        Win32.SetWindowPos(Hwnd, Win32.HWND_TOPMOST, 0, 0, 0, 0,
            Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE | Win32.SWP_NOSENDCHANGING);
    }

    [System.Obsolete("用 ApplyStylesOnly")]
    public static void Apply() => ApplyStylesOnly();

    public static void SetClickThrough(bool on)
    {
        wantClickThrough = on;
        if (Hwnd == IntPtr.Zero || on == clickThrough) return;
        // reapply 期間先記著，結束再套，避免跟 Apply 搶 EXSTYLE 閃爍
        if (reapply > 0) return;
        ApplyClickThrough();
    }

    /// <summary>掃窗前強制穿透。啟動初期或選單關掉穿透時，否則只會打到桌寵自己。</summary>
    public static void PrepareHitTest()
    {
#if !UNITY_EDITOR
        if (Hwnd == IntPtr.Zero) Hwnd = FindMyWindow();
        if (Hwnd == IntPtr.Zero) return;
        uint ex = Win32.WS_EX_LAYERED | Win32.WS_EX_TRANSPARENT;
        Win32.SetWindowLongPtr(Hwnd, Win32.GWL_EXSTYLE, new IntPtr(ex));
#endif
    }

    /// <summary>掃窗結束，把穿透狀態還原成目前想要的設定。</summary>
    public static void FinishHitTest()
    {
#if !UNITY_EDITOR
        ApplyClickThrough();
#endif
    }

    static void ApplyClickThrough()
    {
        if (Hwnd == IntPtr.Zero) return;
        clickThrough = wantClickThrough;
        uint ex = Win32.WS_EX_LAYERED | (clickThrough ? Win32.WS_EX_TRANSPARENT : 0);
        Win32.SetWindowLongPtr(Hwnd, Win32.GWL_EXSTYLE, new IntPtr(ex));
    }

    /// <summary>放置視窗。移動不改 Z／不 SHOW；唯有大小變才 SetResolution。</summary>
    public static void Place(int x, int y, int w, int h)
    {
        bool sizeChanged = w != curW || h != curH;
        bool moved = x != lastX || y != lastY;
        if (!sizeChanged && !moved && Hwnd != IntPtr.Zero)
        {
            Win32.GetWindowRect(Hwnd, out var now);
            if (now.l == x && now.t == y) return;
            moved = true;
        }
        else if (!sizeChanged && !moved) return;

        lastX = x; lastY = y;

        if (sizeChanged)
        {
            curW = w; curH = h;
            Screen.SetResolution(w, h, FullScreenMode.Windowed);
            reapply = 4;
            if (Hwnd != IntPtr.Zero)
            {
                // 改大小只搬位置與尺寸，不 SHOW、不 FRAMECHANGED，減少閃一下
                Win32.SetWindowPos(Hwnd, IntPtr.Zero, x, y, w, h,
                    Win32.SWP_NOACTIVATE | Win32.SWP_NOZORDER | Win32.SWP_NOSENDCHANGING);
            }
            return;
        }

        // 純移動：不改大小、不改 Z、不 SHOW、不 FRAMECHANGED → 走路不閃框
        if (Hwnd == IntPtr.Zero) return;
        Win32.SetWindowPos(Hwnd, IntPtr.Zero, x, y, 0, 0,
            Win32.SWP_NOACTIVATE | Win32.SWP_NOSIZE | Win32.SWP_NOZORDER | Win32.SWP_NOSENDCHANGING);
    }

    public static void MoveTo(int x, int y) => Place(x, y, curW, curH);

    public static Vector2 Cursor()
    {
        Win32.GetCursorPos(out var p);
        return new Vector2(p.x, p.y);
    }

    public static Win32.RECT WorkArea(Vector2 at)
    {
        var r = Win32.WorkAreaAt((int)at.x, (int)at.y);
        if (r.W <= 0) r = new Win32.RECT { l = 0, t = 0, r = 1920, b = 1040 };
        return r;
    }

    public static Win32.RECT DesktopBounds()
    {
        var r = Win32.VirtualScreen();
        if (r.W <= 0 || r.H <= 0) r = new Win32.RECT { l = 0, t = 0, r = 1920, b = 1080 };
        return r;
    }
}
