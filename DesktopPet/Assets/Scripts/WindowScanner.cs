using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using UnityEngine;

/// <summary>列出桌面上可以爬的視窗（看得見、沒縮小、頂端沒被蓋住）。</summary>
public static class WindowScanner
{
    public struct Win { public IntPtr hwnd; public Win32.RECT rect; public bool zoomed; }

    static readonly List<Win> found = new List<Win>();
    static readonly List<Win> visible = new List<Win>();
    static readonly Dictionary<IntPtr, uint> lastPid = new Dictionary<IntPtr, uint>();
    static readonly Win32.EnumWindowsProc proc = OnWindow;   // 保留委派，避免被回收
    static uint myPid;
    static readonly StringBuilder cls = new StringBuilder(64);

    /// <summary>視窗目前的外框（不含陰影）。不能爬就回傳 null。</summary>
    public static Win32.RECT? GetRect(IntPtr h)
    {
        if (h == IntPtr.Zero || !Win32.IsWindow(h) || !Win32.IsWindowVisible(h) || Win32.IsIconic(h)) return null;
        if (Win32.DwmGetWindowAttribute(h, Win32.DWMWA_CLOAKED, out int cloaked, 4) == 0 && cloaked != 0) return null;
        // 跟滑鼠、虛擬桌面同一套座標。DWM 外框在縮放螢幕上會變成另一套像素，爬窗判定會全部失敗。
        Win32.GetWindowRect(h, out Win32.RECT r);
        return r;
    }

    public static List<Win> List()
    {
        Scan();
        found.Clear();
        found.AddRange(visible);
        return new List<Win>(found);
    }

    /// <summary>可見真實視窗，含放大窗。順序與 EnumWindows 相同，越前面越上層。</summary>
    public static List<Win> ListVisible()
    {
        Scan();
        return new List<Win>(visible);
    }

    /// <summary>至少有一個可見窗，且全部都是放大。homeOnly 時只看桌寵所在螢幕。</summary>
    public static bool AllVisibleMaximized(int petX = 0, int petY = 0, bool homeOnly = false)
    {
        var wins = ListVisible();
        IntPtr petMon = homeOnly ? Win32.MonitorFromPoint(new Win32.POINT { x = petX, y = petY }, 2) : IntPtr.Zero;
        int n = 0;
        foreach (var w in wins)
        {
            if (homeOnly && Win32.MonitorFromWindow(w.hwnd, 2) != petMon) continue;
            n++;
            if (!w.zoomed) return false;
        }
        return n > 0;
    }

    /// <summary>目標放大窗：先找桌寵所在螢幕的最上層放大窗。allowOther 時該螢幕沒有才看其他螢幕。</summary>
    public static bool TryTopMaximized(int petX, int petY, out Win win, bool allowOther = true)
    {
        win = default;
        var wins = ListVisible();
        IntPtr petMon = Win32.MonitorFromPoint(new Win32.POINT { x = petX, y = petY }, 2);
        foreach (var w in wins)
        {
            if (!w.zoomed) continue;
            if (Win32.MonitorFromWindow(w.hwnd, 2) != petMon) continue;
            win = w;
            return true;
        }
        if (!allowOther) return false;
        foreach (var w in wins)
        {
            if (!w.zoomed) continue;
            win = w;
            return true;
        }
        return false;
    }

    public static bool SameMonitor(IntPtr hwnd, int x, int y)
    {
        if (hwnd == IntPtr.Zero) return false;
        IntPtr petMon = Win32.MonitorFromPoint(new Win32.POINT { x = x, y = y }, 2);
        return Win32.MonitorFromWindow(hwnd, 2) == petMon;
    }

    /// <summary>視窗所屬程式名，不含 .exe，例如 Cursor。</summary>
    public static string ExeName(IntPtr h)
    {
        uint pid = 0;
        if (!lastPid.TryGetValue(h, out pid))
            Win32.GetWindowThreadProcessId(h, out pid);
        try
        {
            string n = Process.GetProcessById((int)pid).ProcessName;
            if (string.IsNullOrEmpty(n)) return "unknown";
            if (n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) n = n.Substring(0, n.Length - 4);
            return n;
        }
        catch { return "unknown"; }
    }

    /// <summary>還原鈕中心。care.json 的 restoreBtnDx／Dy 非 0 時覆寫自動推算。</summary>
    public static Vector2 RestoreButton(Win32.RECT r)
    {
        int dx = Care.D.restoreBtnDx;
        int dy = Care.D.restoreBtnDy;
        if (dx == 0)
        {
            int btnW = Mathf.Max(28, Win32.GetSystemMetrics(Win32.SM_CXSIZE));
            int pad = Mathf.Max(0, Win32.GetSystemMetrics(Win32.SM_CXPADDEDBORDER));
            dx = pad + btnW + btnW / 2;   // 略過最右側關閉鈕，取中間還原鈕中心
        }
        if (dy == 0)
        {
            int cap = Mathf.Max(22, Win32.GetSystemMetrics(Win32.SM_CYCAPTION));
            int frame = Mathf.Max(0, Win32.GetSystemMetrics(Win32.SM_CYFRAME));
            dy = Mathf.Max(8, frame + cap / 2);
        }
        return new Vector2(r.r - dx, r.t + dy);
    }

    /// <summary>把放大窗還原後縮成設定比例。回傳縮完的外框；失敗回傳 null。</summary>
    public static Win32.RECT? ShrinkMaximized(IntPtr h)
    {
        if (h == IntPtr.Zero || !Win32.IsWindow(h)) return null;
        var before = GetRect(h);
        Win32.ShowWindow(h, Win32.SW_RESTORE);

        float pct = Care.D.restoreShrink;
        if (pct <= 0.01f) pct = 0.70f;
        pct = Mathf.Clamp(pct, 0.35f, 0.95f);

        int cx = before != null ? (before.Value.l + before.Value.r) / 2 : 0;
        int cy = before != null ? (before.Value.t + before.Value.b) / 2 : 0;
        var work = Win32.WorkAreaAt(cx, cy);
        int w = Mathf.Max(240, Mathf.RoundToInt(work.W * pct));
        int hgt = Mathf.Max(160, Mathf.RoundToInt(work.H * pct));
        w = Mathf.Min(w, work.W - 16);
        hgt = Mathf.Min(hgt, work.H - 16);

        int x = Care.D.restoreX;
        if (x < 0) x = work.l + (work.W - w) / 2;

        // 留出頭，縮小後她才爬得上去；底邊一定貼齊工作區底部
        int topMin = work.t + Mathf.RoundToInt(112f * 1.05f) + 8;
        int y = work.b - hgt;
        if (y < topMin)
        {
            y = topMin;
            hgt = Mathf.Max(160, work.b - y);
        }
        x = Mathf.Clamp(x, work.l + 8, work.r - w - 8);

        Win32.SetWindowPos(h, IntPtr.Zero, x, y, w, hgt, Win32.SWP_NOZORDER | Win32.SWP_NOACTIVATE);
        var after = GetRect(h);
        if (after != null)
        {
            int dy = work.b - after.Value.b;
            if (dy != 0)
            {
                y += dy;
                Win32.SetWindowPos(h, IntPtr.Zero, x, y, w, hgt, Win32.SWP_NOZORDER | Win32.SWP_NOACTIVATE);
                after = GetRect(h);
            }
        }
        if (after == null) return null;
        if (Win32.IsZoomed(h)) return null;
        if (before != null && after.Value.W > before.Value.W * 0.92f && after.Value.H > before.Value.H * 0.92f)
            return null;
        return after;
    }

    static void Scan()
    {
        visible.Clear();
        lastPid.Clear();
        if (myPid == 0) myPid = (uint)Process.GetCurrentProcess().Id;
        // 桌寵視窗罩住整個桌面。剛啟動時樣式可能還沒穿透，先強制穿透再掃。
        DesktopWindow.PrepareHitTest();
        try { Win32.EnumWindows(proc, IntPtr.Zero); }
        finally { DesktopWindow.FinishHitTest(); }
    }

    [AOT.MonoPInvokeCallback(typeof(Win32.EnumWindowsProc))]
    static bool OnWindow(IntPtr h, IntPtr _)
    {
        if (Win32.GetWindowTextLengthW(h) == 0) return true;
        Win32.GetWindowThreadProcessId(h, out uint pid);
        if (pid == myPid) return true;
        lastPid[h] = pid;
        long ex = Win32.GetWindowLongPtr(h, Win32.GWL_EXSTYLE).ToInt64();
        if ((ex & Win32.WS_EX_TOOLWINDOW) != 0) return true;
        cls.Clear();
        Win32.GetClassNameW(h, cls, cls.Capacity);
        string c = cls.ToString();
        if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd") return true;
        var r = GetRect(h);
        if (r == null) return true;
        var rr = r.Value;
        if (rr.W < 120 || rr.H < 60) return true;
        bool zoomed = Win32.IsZoomed(h);
        // 放大窗頂邊常貼齊螢幕，副螢幕也要算進去；一般窗仍要頂端看得到才爬
        if (zoomed || TopVisible(h, rr)) visible.Add(new Win { hwnd = h, rect = rr, zoomed = zoomed });
        return true;
    }

    /// <summary>視窗頂端是不是看得到（沒被別的視窗擋住）。</summary>
    public static bool TopVisible(IntPtr h, Win32.RECT r)
    {
        int[] ys = { r.t + 4, r.t + 12, r.t + 22 };
        int[] xs = { (r.l + r.r) / 2, r.l + 24, r.r - 24 };
        foreach (int y in ys)
        foreach (int x in xs)
        {
            var hit = Win32.WindowFromPoint(new Win32.POINT { x = x, y = y });
            if (hit == IntPtr.Zero) continue;
            var root = Win32.GetAncestor(hit, 2 /* GA_ROOT */);
            if (root == IntPtr.Zero) continue;
            Win32.GetWindowThreadProcessId(root, out uint pid);
            // 自己的桌寵窗、啟動時還沒記入 Hwnd 的 Unity 窗，都不算擋住
            if (pid == myPid || root == DesktopWindow.Hwnd) continue;
            if (root == h) return true;
        }
        return false;
    }
}
