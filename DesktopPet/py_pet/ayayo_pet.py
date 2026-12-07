# -*- coding: utf-8 -*-
"""
Ayayo 桌寵（Python / Win32 透明窗）
房間／戰鬥仍用 Unity：Build/AyayoPet.exe -room
"""
from __future__ import annotations

import random
import subprocess
import sys
import time
from ctypes import (
    POINTER,
    Structure,
    WINFUNCTYPE,
    byref,
    c_int,
    c_ssize_t,
    c_ubyte,
    c_uint,
    c_void_p,
    c_wchar_p,
    cast,
    create_unicode_buffer,
    memmove,
    sizeof,
    windll,
)
from ctypes.wintypes import BOOL, BYTE, DWORD, HDC, HWND, LONG, POINT, RECT, UINT
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parent
CACHE = ROOT / "cache"
UNITY_EXE = ROOT.parent / "Build" / "AyayoPet.exe"
ROOM_TITLE = "永劫焚獄"
SCALE = 2
FPS = 30
WALK_SPEED = 70.0

user32 = windll.user32
gdi32 = windll.gdi32
kernel32 = windll.kernel32

WS_POPUP = 0x80000000
WS_VISIBLE = 0x10000000
WS_EX_LAYERED = 0x80000
WS_EX_TOPMOST = 0x8
WS_EX_TOOLWINDOW = 0x80
WS_EX_TRANSPARENT = 0x20
HWND_TOPMOST = -1
SWP_NOSIZE = 0x0001
SWP_NOACTIVATE = 0x0010
ULW_ALPHA = 2
AC_SRC_OVER = 0
AC_SRC_ALPHA = 1
PM_REMOVE = 1
VK_LBUTTON, VK_RBUTTON = 0x01, 0x02
GWL_EXSTYLE = -20
SM_CXVIRTUALSCREEN, SM_CYVIRTUALSCREEN = 78, 79
SM_XVIRTUALSCREEN, SM_YVIRTUALSCREEN = 76, 77
SM_CXSCREEN, SM_CYSCREEN = 0, 1

user32.DefWindowProcW.argtypes = [HWND, c_uint, c_ssize_t, c_ssize_t]
user32.DefWindowProcW.restype = c_ssize_t


class SIZE(Structure):
    _fields_ = [("cx", LONG), ("cy", LONG)]


class BLENDFUNCTION(Structure):
    _fields_ = [("BlendOp", BYTE), ("BlendFlags", BYTE), ("SourceConstantAlpha", BYTE), ("AlphaFormat", BYTE)]


class BITMAPINFOHEADER(Structure):
    _fields_ = [
        ("biSize", DWORD), ("biWidth", LONG), ("biHeight", LONG), ("biPlanes", UINT), ("biBitCount", UINT),
        ("biCompression", DWORD), ("biSizeImage", DWORD), ("biXPelsPerMeter", LONG), ("biYPelsPerMeter", LONG),
        ("biClrUsed", DWORD), ("biClrImportant", DWORD),
    ]


class BITMAPINFO(Structure):
    _fields_ = [("bmiHeader", BITMAPINFOHEADER), ("bmiColors", DWORD * 3)]


class MSG(Structure):
    _fields_ = [("hwnd", HWND), ("message", UINT), ("wParam", c_ssize_t), ("lParam", c_ssize_t), ("time", DWORD), ("pt", POINT)]


WNDPROC = WINFUNCTYPE(c_ssize_t, HWND, c_uint, c_ssize_t, c_ssize_t)


class WNDCLASS(Structure):
    _fields_ = [
        ("style", UINT), ("lpfnWndProc", WNDPROC), ("cbClsExtra", c_int), ("cbWndExtra", c_int),
        ("hInstance", c_void_p), ("hIcon", c_void_p), ("hCursor", c_void_p), ("hbrBackground", c_void_p),
        ("lpszMenuName", c_wchar_p), ("lpszClassName", c_wchar_p),
    ]


def ensure_sprites():
    if not (CACHE / "right_body_walk0.png").exists():
        from bake_sprites import main as bake
        bake()


def load_frame(view: str, body: str) -> Image.Image:
    p = CACHE / f"{view}_{body}.png"
    if not p.exists():
        p = CACHE / f"{view}_body_idle.png"
    im = Image.open(p).convert("RGBA")
    if SCALE != 1:
        im = im.resize((im.width * SCALE, im.height * SCALE), Image.NEAREST)
    return im


class LayeredPet:
    def __init__(self):
        ensure_sprites()
        self.w = 120 * SCALE
        self.h = 120 * SCALE
        self.vx = user32.GetSystemMetrics(SM_XVIRTUALSCREEN)
        self.vy = user32.GetSystemMetrics(SM_YVIRTUALSCREEN)
        sw = user32.GetSystemMetrics(SM_CXVIRTUALSCREEN) or user32.GetSystemMetrics(SM_CXSCREEN)
        sh = user32.GetSystemMetrics(SM_CYVIRTUALSCREEN) or user32.GetSystemMetrics(SM_CYSCREEN)
        self.work = (self.vx + 40, self.vy + 40, self.vx + sw - 40, self.vy + sh - 80)
        self.x = (self.work[0] + self.work[2]) / 2
        self.y = float(self.work[3])
        self.view = "front"
        self.body = "body_idle"
        self.phase = 0.0
        self.stay_still = False
        self.kind = "idle"
        self.dir = 1
        self.walk_left = 0.0
        self.idle_left = random.uniform(1.5, 3.5)
        self.running = True
        self.l_was = self.r_was = False
        self.click_through = True
        self._frames = {}
        for v in ("front", "left", "right", "back"):
            for b in ["body_idle"] + [f"body_walk{i}" for i in range(4)]:
                self._frames[(v, b)] = load_frame(v, b)
        self._create_window()

    def _create_window(self):
        hinst = kernel32.GetModuleHandleW(None)
        self._classname = "AyayoPyPet"

        @WNDPROC
        def wndproc(hwnd, msg, wparam, lparam):
            if msg == 0x0002:
                user32.PostQuitMessage(0)
                return 0
            return user32.DefWindowProcW(hwnd, msg, wparam, lparam)

        self._wndproc = wndproc
        wc = WNDCLASS()
        wc.lpfnWndProc = wndproc
        wc.hInstance = hinst
        wc.hCursor = user32.LoadCursorW(None, 32512)
        wc.lpszClassName = self._classname
        user32.RegisterClassW(byref(wc))

        ex = WS_EX_LAYERED | WS_EX_TOPMOST | WS_EX_TOOLWINDOW
        self.hwnd = user32.CreateWindowExW(
            ex, self._classname, "Ayayo", WS_POPUP | WS_VISIBLE,
            int(self.x - self.w / 2), int(self.y - self.h + 6), self.w, self.h,
            None, None, hinst, None,
        )
        if not self.hwnd:
            raise RuntimeError(f"CreateWindowEx failed err={kernel32.GetLastError()}")

        self.hdc_screen = user32.GetDC(None)
        self.hdc_mem = gdi32.CreateCompatibleDC(self.hdc_screen)
        bmi = BITMAPINFO()
        bmi.bmiHeader.biSize = sizeof(BITMAPINFOHEADER)
        bmi.bmiHeader.biWidth = self.w
        bmi.bmiHeader.biHeight = -self.h
        bmi.bmiHeader.biPlanes = 1
        bmi.bmiHeader.biBitCount = 32
        bmi.bmiHeader.biCompression = 0
        bits = c_void_p()
        gdi32.CreateDIBSection.argtypes = [c_void_p, POINTER(BITMAPINFO), c_uint, POINTER(c_void_p), c_void_p, DWORD]
        gdi32.CreateDIBSection.restype = c_void_p
        self.hbmp = gdi32.CreateDIBSection(self.hdc_mem, byref(bmi), 0, byref(bits), None, 0)
        if not self.hbmp or not bits:
            # fallback
            self.hbmp = gdi32.CreateCompatibleBitmap(self.hdc_screen, self.w, self.h)
            self.bits = None
            self._buf = (c_ubyte * (self.w * self.h * 4))()
        else:
            self.bits = bits
            self._buf = None
        gdi32.SelectObject(self.hdc_mem, self.hbmp)
        self._paint()

    def win_pos(self):
        return int(self.x - self.w / 2), int(self.y - self.h + 6 * SCALE)

    def set_click_through(self, on: bool):
        if on == self.click_through:
            return
        self.click_through = on
        ex = WS_EX_LAYERED | WS_EX_TOPMOST | WS_EX_TOOLWINDOW | (WS_EX_TRANSPARENT if on else 0)
        user32.SetWindowLongW(self.hwnd, GWL_EXSTYLE, ex)

    def _paint(self):
        im = self._frames.get((self.view, self.body), self._frames[("front", "body_idle")])
        raw = im.tobytes("raw", "BGRA")
        if self.bits:
            memmove(self.bits, raw, len(raw))
        else:
            memmove(self._buf, raw, len(raw))
            gdi32.SetBitmapBits(self.hbmp, len(raw), self._buf)
        wx, wy = self.win_pos()
        size = SIZE(self.w, self.h)
        pt_dst = POINT(wx, wy)
        pt_src = POINT(0, 0)
        blend = BLENDFUNCTION(AC_SRC_OVER, 0, 255, AC_SRC_ALPHA)
        ok = user32.UpdateLayeredWindow(
            self.hwnd, self.hdc_screen, byref(pt_dst), byref(size),
            self.hdc_mem, byref(pt_src), 0, byref(blend), ULW_ALPHA,
        )
        if not ok and not getattr(self, "_warned_ulw", False):
            self._warned_ulw = True
            print("UpdateLayeredWindow failed", kernel32.GetLastError())

    def cursor(self):
        pt = POINT()
        user32.GetCursorPos(byref(pt))
        return pt.x, pt.y

    def over_pet(self, cx, cy):
        wx, wy = self.win_pos()
        lx, ly = cx - wx, cy - wy
        if lx < 0 or ly < 0 or lx >= self.w or ly >= self.h:
            return False
        im = self._frames.get((self.view, self.body), self._frames[("front", "body_idle")])
        return im.getpixel((lx, ly))[3] > 40

    def list_climbable(self) -> bool:
        found = []
        EnumProc = WINFUNCTYPE(BOOL, HWND, c_void_p)
        me, my_pid = self.hwnd, kernel32.GetCurrentProcessId()

        def cb(hwnd, _):
            if hwnd == me or not user32.IsWindowVisible(hwnd) or user32.IsIconic(hwnd):
                return True
            if user32.GetWindowTextLengthW(hwnd) == 0:
                return True
            pid = DWORD()
            user32.GetWindowThreadProcessId(hwnd, byref(pid))
            if pid.value == my_pid:
                return True
            if user32.GetWindowLongW(hwnd, GWL_EXSTYLE) & WS_EX_TOOLWINDOW:
                return True
            cbuf = create_unicode_buffer(64)
            user32.GetClassNameW(hwnd, cbuf, 64)
            if cbuf.value in ("Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "AyayoPyPet"):
                return True
            rc = RECT()
            try:
                if windll.dwmapi.DwmGetWindowAttribute(hwnd, 9, byref(rc), sizeof(RECT)) != 0:
                    user32.GetWindowRect(hwnd, byref(rc))
            except Exception:
                user32.GetWindowRect(hwnd, byref(rc))
            if rc.right - rc.left < 160 or rc.bottom - rc.top < 80:
                return True
            if rc.top < self.work[1] + 40 or rc.top > self.work[3] - 80:
                return True
            found.append(hwnd)
            return True

        self._enum_cb = EnumProc(cb)
        user32.EnumWindows(self._enum_cb, None)
        return len(found) > 0

    def open_room(self):
        h = user32.FindWindowW(None, ROOM_TITLE)
        if h:
            user32.ShowWindow(h, 9)
            user32.SetForegroundWindow(h)
            return
        if UNITY_EXE.exists():
            subprocess.Popen([str(UNITY_EXE), "-room"], cwd=str(UNITY_EXE.parent))
        else:
            print("找不到", UNITY_EXE)

    def open_trial(self):
        if UNITY_EXE.exists():
            subprocess.Popen([str(UNITY_EXE), "-game", "trial"], cwd=str(UNITY_EXE.parent))
        else:
            print("找不到", UNITY_EXE)

    def show_menu(self, cx, cy):
        items = [
            ("前往永劫焚獄", self.open_room),
            ("試煉：龍鱗彈幕", self.open_trial),
            ("漫步", self._start_walk_cmd),
            ("恢復遊蕩" if self.stay_still else "停止移動", self._toggle_still),
            ("退下", self._quit),
        ]
        hmenu = user32.CreatePopupMenu()
        for i, (label, _) in enumerate(items, 1):
            user32.AppendMenuW(hmenu, 0, i, label)
        user32.SetForegroundWindow(self.hwnd)
        cmd = user32.TrackPopupMenu(hmenu, 0x0100, cx, cy, 0, self.hwnd, None)
        user32.DestroyMenu(hmenu)
        if 1 <= cmd <= len(items):
            items[cmd - 1][1]()

    def _start_walk_cmd(self):
        self.stay_still = False
        self._start_walk()

    def _toggle_still(self):
        self.stay_still = not self.stay_still
        if self.stay_still:
            self.kind = "idle"
            self.body = "body_idle"
            self.view = "front"
            self.idle_left = 9999

    def _start_walk(self):
        self.kind = "walk"
        self.dir = -1 if self.x > (self.work[0] + self.work[2]) / 2 else 1
        self.view = "right" if self.dir > 0 else "left"
        self.walk_left = random.uniform(80, 220)
        self.phase = 0.0

    def _quit(self):
        self.running = False
        user32.PostMessageW(self.hwnd, 0x0010, 0, 0)

    def tick(self, dt: float):
        cx, cy = self.cursor()
        over = self.over_pet(cx, cy)
        self.set_click_through(not over)

        l = bool(user32.GetAsyncKeyState(VK_LBUTTON) & 0x8000)
        r = bool(user32.GetAsyncKeyState(VK_RBUTTON) & 0x8000)
        if r and not self.r_was and over:
            self.show_menu(cx, cy)
        self.l_was, self.r_was = l, r

        if self.kind == "idle":
            self.idle_left -= dt
            self.view = "front"
            self.body = "body_idle"
            if self.idle_left <= 0 and not self.stay_still:
                # 無窗也不自動爬；只走路／發呆
                self._start_walk()
        elif self.kind == "walk":
            step = WALK_SPEED * dt * self.dir
            self.x += step
            self.walk_left -= abs(step)
            self.phase += dt * 5.0
            self.body = f"body_walk{int(self.phase) & 3}"
            self.view = "right" if self.dir > 0 else "left"
            lo, hi = self.work[0] + 40, self.work[2] - 40
            if self.x < lo or self.x > hi or self.walk_left <= 0:
                self.x = max(lo, min(hi, self.x))
                self.kind = "idle"
                self.body = "body_idle"
                self.view = "front"
                self.idle_left = random.uniform(1.5, 3.5)

        self._paint()
        wx, wy = self.win_pos()
        user32.SetWindowPos(self.hwnd, HWND_TOPMOST, wx, wy, 0, 0, SWP_NOSIZE | SWP_NOACTIVATE)

    def pump(self):
        msg = MSG()
        while user32.PeekMessageW(byref(msg), None, 0, 0, PM_REMOVE):
            if msg.message == 0x0012:
                self.running = False
                return
            user32.TranslateMessage(byref(msg))
            user32.DispatchMessageW(byref(msg))

    def run(self):
        t0 = time.perf_counter()
        while self.running:
            self.pump()
            now = time.perf_counter()
            dt = min(0.05, now - t0)
            t0 = now
            self.tick(dt)
            time.sleep(max(0.0, 1.0 / FPS - (time.perf_counter() - now)))
        if self.hwnd:
            user32.DestroyWindow(self.hwnd)


def main():
    if sys.platform != "win32":
        print("僅支援 Windows")
        return 1
    LayeredPet().run()
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
