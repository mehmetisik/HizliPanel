// Kısayol (tuş birleşimi) bilgisi, tuş listesi ve tuşların Windows'a gönderilmesi
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace HizliPanel
{
    static class Native
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }

        // 64 bit: birleşim 8. bayttan başlar, toplam 40 bayt
        [StructLayout(LayoutKind.Explicit, Size = 40)]
        public struct INPUT
        {
            [FieldOffset(0)] public uint type;
            [FieldOffset(8)] public KEYBDINPUT ki;
        }

        public const int WM_HOTKEY = 0x0312;
        public const uint MOD_NOREPEAT = 0x4000;

        [DllImport("user32.dll", SetLastError = true)] public static extern uint SendInput(uint n, INPUT[] inputs, int size);
        [DllImport("user32.dll")] public static extern uint MapVirtualKey(uint code, uint type);
        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vk);
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr h, int cmd);
        [DllImport("user32.dll")] public static extern bool ClipCursor(IntPtr rect);
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern uint RegisterWindowMessage(string s);
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(int pid);
        [DllImport("user32.dll")] public static extern bool ChangeWindowMessageFilterEx(IntPtr h, uint msg, uint action, IntPtr p);
        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);
    }

    class KeyItem
    {
        public int Vk; public string Name;
        public KeyItem(int vk, string name) { Vk = vk; Name = name; }
        public override string ToString() { return Name; }
    }

    // Bir kısayol: Ctrl/Alt/Shift/Win + tek tuş
    class Combo
    {
        // RegisterHotKey ile aynı değerler
        public const int ALT = 1, CTRL = 2, SHIFT = 4, WIN = 8;
        public int Mods, Vk;

        public Combo(int mods, int vk) { Mods = mods & 15; Vk = vk; }
        public bool Same(Combo o) { return o != null && o.Mods == Mods && o.Vk == Vk; }

        public override string ToString()
        {
            string s = "";
            if ((Mods & CTRL) != 0) s += "Ctrl+";
            if ((Mods & ALT) != 0) s += "Alt+";
            if ((Mods & SHIFT) != 0) s += "Shift+";
            if ((Mods & WIN) != 0) s += "Win+";
            return s + KeyList.NameOf(Vk);
        }
    }

    static class KeyList
    {
        static List<KeyItem> all;

        public static List<KeyItem> All
        {
            get
            {
                if (all != null) return all;
                var l = new List<KeyItem>();
                for (int i = '0'; i <= '9'; i++) l.Add(new KeyItem(i, ((char)i).ToString()));
                for (int i = 'A'; i <= 'Z'; i++) l.Add(new KeyItem(i, ((char)i).ToString()));
                for (int i = 1; i <= 24; i++) l.Add(new KeyItem(0x6F + i, "F" + i));
                l.Add(new KeyItem(0x26, "Yukarı ok")); l.Add(new KeyItem(0x28, "Aşağı ok"));
                l.Add(new KeyItem(0x25, "Sol ok")); l.Add(new KeyItem(0x27, "Sağ ok"));
                l.Add(new KeyItem(0x20, "Boşluk")); l.Add(new KeyItem(0x0D, "Enter"));
                l.Add(new KeyItem(0x09, "Tab")); l.Add(new KeyItem(0x1B, "Esc"));
                l.Add(new KeyItem(0x08, "Backspace"));
                l.Add(new KeyItem(0x2D, "Insert")); l.Add(new KeyItem(0x2E, "Delete"));
                l.Add(new KeyItem(0x24, "Home")); l.Add(new KeyItem(0x23, "End"));
                l.Add(new KeyItem(0x21, "Page Up")); l.Add(new KeyItem(0x22, "Page Down"));
                l.Add(new KeyItem(0x2C, "Print Screen")); l.Add(new KeyItem(0x13, "Pause"));
                l.Add(new KeyItem(0x91, "Scroll Lock")); l.Add(new KeyItem(0x14, "Caps Lock"));
                for (int i = 0; i <= 9; i++) l.Add(new KeyItem(0x60 + i, "Sayı takımı " + i));
                l.Add(new KeyItem(0x6B, "Sayı takımı +")); l.Add(new KeyItem(0x6D, "Sayı takımı -"));
                l.Add(new KeyItem(0x6A, "Sayı takımı *")); l.Add(new KeyItem(0x6F, "Sayı takımı /"));
                l.Add(new KeyItem(0x6E, "Sayı takımı ,"));
                // Noktalama tuşlarının adı klavye düzenine göre değişir (Türkçe Q: Ğ Ü Ş İ Ö Ç ...)
                int[] oem = { 0xBA, 0xBB, 0xBC, 0xBD, 0xBE, 0xBF, 0xC0, 0xDB, 0xDC, 0xDD, 0xDE, 0xDF, 0xE2 };
                foreach (int vk in oem)
                {
                    uint c = Native.MapVirtualKey((uint)vk, 2) & 0x7FFF;
                    if (c > 32) l.Add(new KeyItem(vk, ((char)c).ToString()));
                }
                l.Add(new KeyItem(0xAD, "Windows sesi: kapat/aç")); l.Add(new KeyItem(0xAF, "Windows sesi: artır"));
                l.Add(new KeyItem(0xAE, "Windows sesi: azalt"));
                l.Add(new KeyItem(0xB3, "Medya: oynat/duraklat")); l.Add(new KeyItem(0xB0, "Medya: sonraki"));
                l.Add(new KeyItem(0xB1, "Medya: önceki"));
                all = l;
                return l;
            }
        }

        public static string NameOf(int vk)
        {
            foreach (KeyItem k in All) if (k.Vk == vk) return k.Name;
            return "Tuş " + vk;
        }

        public static bool IsExtended(int vk)
        {
            return (vk >= 0x21 && vk <= 0x28) || vk == 0x2C || vk == 0x2D || vk == 0x2E ||
                   vk == 0x5B || vk == 0x5C || vk == 0x6F || (vk >= 0xAD && vk <= 0xB3);
        }
    }

    static class Sender
    {
        static readonly int[] physMods = { 0xA0, 0xA1, 0xA2, 0xA3, 0xA4, 0xA5, 0x5B, 0x5C };

        // Testler gerçek tuş göndermesin diye değiştirilebilir (vk, basıldı mı)
        public static Func<int, bool, bool> Output = SendReal;

        static bool SendReal(int vk, bool down)
        {
            var a = new Native.INPUT[1];
            a[0].type = 1;
            a[0].ki.wVk = (ushort)vk;
            a[0].ki.wScan = (ushort)Native.MapVirtualKey((uint)vk, 0);
            a[0].ki.dwFlags = (down ? 0u : 2u) | (KeyList.IsExtended(vk) || vk == 0xA3 || vk == 0xA5 ? 1u : 0u);
            return Native.SendInput(1, a, Marshal.SizeOf(typeof(Native.INPUT))) == 1;
        }

        static bool Down(int vk) { return (Native.GetAsyncKeyState(vk) & 0x8000) != 0; }

        static bool AnyModDown()
        {
            foreach (int m in physMods) if (Down(m)) return true;
            return false;
        }

        // Kısayolu gönderir. Basılan her tuş hata olsa da bırakılır (takılı Ctrl/Alt kalmasın).
        public static async Task<bool> Send(Combo c)
        {
            // Elde basılı Ctrl/Alt/Shift/Win kısayolu bozmasın: bırakılmasını bekle, olmazsa bıraktır
            for (int i = 0; i < 30 && AnyModDown(); i++) await Task.Delay(20);
            foreach (int m in physMods) if (Down(m)) Output(m, false);

            var pressed = new List<int>();
            bool ok = true;
            try
            {
                var seq = new List<int>();
                if ((c.Mods & Combo.CTRL) != 0) seq.Add(0xA2);
                if ((c.Mods & Combo.ALT) != 0) seq.Add(0xA4);
                if ((c.Mods & Combo.SHIFT) != 0) seq.Add(0xA0);
                if ((c.Mods & Combo.WIN) != 0) seq.Add(0x5B);
                seq.Add(c.Vk);
                foreach (int vk in seq)
                {
                    if (!Output(vk, true)) { ok = false; break; }
                    pressed.Add(vk);
                    await Task.Delay(15);
                }
                // Tuş durumunu zamanlayıcıyla okuyan programlar da görsün
                if (ok) await Task.Delay(45);
            }
            finally
            {
                for (int i = pressed.Count - 1; i >= 0; i--) Output(pressed[i], false);
            }
            return ok;
        }
    }
}
