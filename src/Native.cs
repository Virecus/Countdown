// Countdown v1.0
// © 2026 Ekardis. Tüm hakları saklıdır.
// Bu yazılım Ekardis tarafından yazılmıştır. İzinsiz kopyalanamaz, çoğaltılamaz, dağıtılamaz ve satılamaz.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Countdown
{
    static class Native
    {
        public const int WM_HOTKEY = 0x0312;
        public const int WM_NCLBUTTONDOWN = 0x00A1;
        public const int WM_EXITSIZEMOVE = 0x0232;
        public const int HTCAPTION = 2;

        public const int WS_EX_TOPMOST = 0x00000008;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_NOACTIVATE = 0x08000000;
        public const int WS_EX_LAYERED = 0x00080000;

        // Dusuk seviye klavye kancasi
        public const int WH_KEYBOARD_LL = 13;
        public const int WM_KEYDOWN = 0x0100;
        public const int WM_KEYUP = 0x0101;
        public const int WM_SYSKEYDOWN = 0x0104;
        public const int WM_SYSKEYUP = 0x0105;
        public delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

        // Katmanli pencere (piksel bazinda saydamlik)
        public const int ULW_ALPHA = 2;
        public const byte AC_SRC_OVER = 0;
        public const byte AC_SRC_ALPHA = 1;

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT { public int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        public struct SIZE { public int CX, CY; }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct BLENDFUNCTION
        {
            public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat;
        }

        public const uint MOD_ALT = 0x0001;
        public const uint MOD_CONTROL = 0x0002;
        public const uint MOD_SHIFT = 0x0004;
        public const uint MOD_NOREPEAT = 0x4000;

        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        public const uint SWP_NOSIZE = 0x0001;
        public const uint SWP_NOMOVE = 0x0002;
        public const uint SWP_NOACTIVATE = 0x0010;

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll")]
        public static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);

        [DllImport("user32.dll")]
        public static extern bool DestroyIcon(IntPtr hIcon);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc fn, IntPtr hMod, uint threadId);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll")]
        public static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern short GetAsyncKeyState(int vKey);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr GetModuleHandle(string name);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, IntPtr pptDst, ref SIZE psize,
            IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);

        [DllImport("user32.dll")]
        public static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll")]
        public static extern IntPtr CreateCompatibleDC(IntPtr hDC);

        [DllImport("gdi32.dll")]
        public static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        public static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);

        [DllImport("gdi32.dll")]
        public static extern bool DeleteObject(IntPtr hObject);

        public static bool IsElevated()
        {
            try
            {
                using (System.Security.Principal.WindowsIdentity id = System.Security.Principal.WindowsIdentity.GetCurrent())
                    return new System.Security.Principal.WindowsPrincipal(id).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }
    }

    // Sistem geneli klavye kancasi: RegisterHotKey baska program tarafindan alinmis tuslari da yakalar.
    // Tuslar engellenmez, oyuna da iletilir.
    class KeyboardHook : IDisposable
    {
        readonly Native.LowLevelKeyboardProc proc; // GC toplamasin diye alanda tutulur
        readonly HashSet<int> down = new HashSet<int>();
        IntPtr hook = IntPtr.Zero;

        public event Action<Keys> KeyPressed;

        public KeyboardHook()
        {
            proc = Callback;
        }

        public bool Installed
        {
            get { return hook != IntPtr.Zero; }
        }

        public bool Install()
        {
            if (hook != IntPtr.Zero) return true;
            hook = Native.SetWindowsHookEx(Native.WH_KEYBOARD_LL, proc, Native.GetModuleHandle(null), 0);
            return hook != IntPtr.Zero;
        }

        public void Uninstall()
        {
            if (hook != IntPtr.Zero) Native.UnhookWindowsHookEx(hook);
            hook = IntPtr.Zero;
            down.Clear();
        }

        public void Dispose()
        {
            Uninstall();
        }

        static bool Pressed(int vk)
        {
            return (Native.GetAsyncKeyState(vk) & 0x8000) != 0;
        }

        IntPtr Callback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int msg = wParam.ToInt32();
                int vk = Marshal.ReadInt32(lParam);
                if (msg == Native.WM_KEYDOWN || msg == Native.WM_SYSKEYDOWN)
                {
                    // Basili tutunca gelen tekrarlari yok say
                    if (down.Add(vk))
                    {
                        Keys k = (Keys)vk;
                        if (Pressed(0x10)) k |= Keys.Shift;
                        if (Pressed(0x11)) k |= Keys.Control;
                        if (Pressed(0x12)) k |= Keys.Alt;
                        Action<Keys> h = KeyPressed;
                        if (h != null)
                        {
                            try { h(k); } catch { }
                        }
                    }
                }
                else if (msg == Native.WM_KEYUP || msg == Native.WM_SYSKEYUP)
                {
                    down.Remove(vk);
                }
            }
            return Native.CallNextHookEx(hook, nCode, wParam, lParam);
        }
    }

    static class Hotkeys
    {
        static bool IsModifierKey(Keys k)
        {
            return k == Keys.ControlKey || k == Keys.ShiftKey || k == Keys.Menu ||
                   k == Keys.LControlKey || k == Keys.RControlKey ||
                   k == Keys.LShiftKey || k == Keys.RShiftKey ||
                   k == Keys.LMenu || k == Keys.RMenu || k == Keys.LWin || k == Keys.RWin;
        }

        public static bool IsModifierOnly(Keys keyData)
        {
            return IsModifierKey(keyData & Keys.KeyCode);
        }

        public static string Format(Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            if (key == Keys.None || IsModifierKey(key)) return "";
            string s = "";
            if ((keyData & Keys.Control) != 0) s += "Ctrl+";
            if ((keyData & Keys.Alt) != 0) s += "Alt+";
            if ((keyData & Keys.Shift) != 0) s += "Shift+";
            return s + KeyName(key);
        }

        static string KeyName(Keys k)
        {
            if (k >= Keys.D0 && k <= Keys.D9) return ((int)(k - Keys.D0)).ToString();
            return k.ToString();
        }

        // "Ctrl+Alt+F1" -> Keys
        public static bool TryParse(string text, out Keys result)
        {
            result = Keys.None;
            if (string.IsNullOrEmpty(text)) return false;
            Keys mods = Keys.None, key = Keys.None;
            string[] parts = text.Split('+');
            foreach (string raw in parts)
            {
                string p = raw.Trim();
                if (p.Length == 0) continue;
                string low = p.ToLowerInvariant();
                if (low == "ctrl" || low == "control") mods |= Keys.Control;
                else if (low == "alt") mods |= Keys.Alt;
                else if (low == "shift") mods |= Keys.Shift;
                else
                {
                    if (p.Length == 1 && char.IsDigit(p[0])) p = "D" + p;
                    Keys k;
                    if (!Enum.TryParse<Keys>(p, true, out k)) return false;
                    key = k & Keys.KeyCode;
                }
            }
            if (key == Keys.None || IsModifierKey(key)) return false;
            result = key | mods;
            return true;
        }

        public static bool ToNative(Keys keyData, out uint mods, out uint vk)
        {
            mods = Native.MOD_NOREPEAT;
            if ((keyData & Keys.Control) != 0) mods |= Native.MOD_CONTROL;
            if ((keyData & Keys.Alt) != 0) mods |= Native.MOD_ALT;
            if ((keyData & Keys.Shift) != 0) mods |= Native.MOD_SHIFT;
            vk = (uint)(keyData & Keys.KeyCode);
            return vk != 0;
        }

        public static string Normalize(string text)
        {
            Keys k;
            if (TryParse(text, out k)) return Format(k);
            return "";
        }
    }
}
