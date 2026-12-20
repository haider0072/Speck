using System;
using System.Runtime.InteropServices;
using System.Drawing;

namespace SmoothZoom
{
    // The executable, shortcuts and preference paths retain their original names.
    internal static class ProductInfo
    {
        internal const string DisplayName = "Speck";
    }

    internal static class Native
    {
        [StructLayout(LayoutKind.Sequential)]
        internal struct Rect { internal int left, top, right, bottom; }
        [DllImport("user32.dll")]
        internal static extern bool GetWindowRect(IntPtr window, out Rect rect);
        internal const int WM_APP_SCROLL = 0x8001, WM_APP_FRAME = 0x8002;
        internal const int WM_MOUSEWHEEL = 0x020A, WM_POINTERWHEEL = 0x024E;
        internal const int WM_MOUSEMOVE = 0x0200;
        internal const int WH_MOUSE_LL = 14;
        internal const int ResetId = 0x4611, HoldId = 0x4612, SnipId = 0x4613;

        internal delegate IntPtr MouseProc(int code, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern IntPtr SetWindowsHookEx(int idHook, MouseProc proc, IntPtr mod, uint thread);
        [DllImport("user32.dll")]
        internal static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")]
        internal static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        internal static extern IntPtr GetModuleHandle(string name);
        [DllImport("user32.dll")]
        internal static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")]
        internal static extern bool GetCursorPos(out Point point);
        [DllImport("user32.dll")]
        internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]
        internal static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
        [DllImport("user32.dll")]
        internal static extern int GetSystemMetrics(int n);
        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool PostMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        internal static extern IntPtr FindWindow(string className, string caption);
        [DllImport("user32.dll")]
        internal static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);
        [DllImport("user32.dll")]
        internal static extern bool UnregisterHotKey(IntPtr hwnd, int id);
        [DllImport("user32.dll")]
        internal static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")]
        internal static extern bool ShowWindow(IntPtr hwnd, int cmd);
        [DllImport("user32.dll")]
        internal static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);
        [DllImport("user32.dll")]
        internal static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint color, byte alpha, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        internal static extern bool SystemParametersInfo(uint action, uint size, [In, Out] uint[] data, uint flags);
        [DllImport("wtsapi32.dll")]
        internal static extern bool WTSRegisterSessionNotification(IntPtr hwnd, uint flags);
        [DllImport("wtsapi32.dll")]
        internal static extern bool WTSUnRegisterSessionNotification(IntPtr hwnd);

        [DllImport("dcomp.dll", ExactSpelling = true)]
        internal static extern uint DCompositionWaitForCompositorClock(uint count, IntPtr handles, uint timeout);
        [DllImport("dwmapi.dll", PreserveSig = true)]
        internal static extern int DwmFlush();
        [DllImport("Magnification.dll", SetLastError = true)]
        internal static extern bool MagInitialize();
        [DllImport("Magnification.dll", SetLastError = true)]
        internal static extern bool MagUninitialize();
        [DllImport("Magnification.dll", SetLastError = true)]
        internal static extern bool MagGetFullscreenTransform(out float level, out int x, out int y);
        [DllImport("Magnification.dll", SetLastError = true)]
        internal static extern bool MagSetFullscreenTransform(float level, int x, int y);

        internal static bool Down(int key) { return GetAsyncKeyState(key) < 0; }
        internal static bool NeedPadWindow()
        {
            // TOUCHPAD_PARAMETERS_V1. If detection isn't available, prefer gesture support.
            uint[] data = new uint[11];
            data[0] = 1;
            return !SystemParametersInfo(0xAE, 44, data, 0) || (data[3] & 3) != 0;
        }
        internal static Rectangle Desktop()
        {
            return new Rectangle(GetSystemMetrics(76), GetSystemMetrics(77),
                                 GetSystemMetrics(78), GetSystemMetrics(79));
        }
    }
}
