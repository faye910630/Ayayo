using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;

/// <summary>列出桌面上可以爬的視窗（看得見、沒縮小、頂端沒被蓋住）。</summary>
public static class WindowScanner
{
    public struct Win { public IntPtr hwnd; public Win32.RECT rect; }

    static readonly List<Win> found = new List<Win>();
    static readonly Win32.EnumWindowsProc proc = OnWindow;   // 保留委派，避免被回收
    static uint myPid;
    static readonly StringBuilder cls = new StringBuilder(64);

    /// <summary>視窗目前的外框（不含陰影）。不能爬就回傳 null。</summary>
    public static Win32.RECT? GetRect(IntPtr h)
    {
        if (h == IntPtr.Zero || !Win32.IsWindow(h) || !Win32.IsWindowVisible(h) || Win32.IsIconic(h)) return null;
        if (Win32.DwmGetWindowAttribute(h, Win32.DWMWA_CLOAKED, out int cloaked, 4) == 0 && cloaked != 0) return null;
        if (Win32.DwmGetWindowAttribute(h, Win32.DWMWA_EXTENDED_FRAME_BOUNDS, out Win32.RECT r, 16) != 0)
            Win32.GetWindowRect(h, out r);
        return r;
    }

    public static List<Win> List()
    {
        found.Clear();
        if (myPid == 0) myPid = (uint)Process.GetCurrentProcess().Id;
        Win32.EnumWindows(proc, IntPtr.Zero);
        return new List<Win>(found);
    }

    [AOT.MonoPInvokeCallback(typeof(Win32.EnumWindowsProc))]
    static bool OnWindow(IntPtr h, IntPtr _)
    {
        if (Win32.GetWindowTextLengthW(h) == 0) return true;
        Win32.GetWindowThreadProcessId(h, out uint pid);
        if (pid == myPid) return true;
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
        if (TopVisible(h, rr)) found.Add(new Win { hwnd = h, rect = rr });
        return true;
    }

    /// <summary>視窗頂端是不是看得到（沒被別的視窗擋住）。</summary>
    public static bool TopVisible(IntPtr h, Win32.RECT r)
    {
        int y = r.t + 4;
        foreach (int x in new[] { (r.l + r.r) / 2, r.l + 24, r.r - 24 })
        {
            var hit = Win32.WindowFromPoint(new Win32.POINT { x = x, y = y });
            if (hit == IntPtr.Zero) continue;
            var root = Win32.GetAncestor(hit, 2 /* GA_ROOT */);
            if (root == h || root == DesktopWindow.Hwnd) return true;
        }
        return false;
    }
}
