// Testler. Test.exe [resim.png] : sahte tuş gönderimi. Test.exe /canli : gerçek pencere ve gerçek tuşlarla.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using HizliPanel;

class Test
{
    static int fails;
    static void Check(bool ok, string what)
    {
        Console.WriteLine((ok ? "  tamam  " : "  HATA   ") + what);
        if (!ok) fails++;
    }

    // Kısayol "çalıştı mı" gözleyen, başka bir programın yerini tutan pencere
    class Listener : Form
    {
        public int Hits; public List<int> KeysSeen = new List<int>();
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_HOTKEY) Hits++;
            if (m.Msg == 0x100 || m.Msg == 0x104) KeysSeen.Add((int)m.WParam);
            base.WndProc(ref m);
        }
    }

    static void Wait(Task t)
    {
        var sw = Stopwatch.StartNew();
        while (!t.IsCompleted && sw.ElapsedMilliseconds < 5000) { Application.DoEvents(); System.Threading.Thread.Sleep(5); }
        if (!t.IsCompleted) throw new Exception("süre doldu");
        t.Wait();
    }
    static void Pump(int ms) { Wait(Task.Delay(ms)); }

    [STAThread]
    static int Main(string[] args)
    {
        Native.SetProcessDPIAware();
        Application.EnableVisualStyles();
        string dir = Path.Combine(Path.GetTempPath(), "HizliPanelTest" + Process.GetCurrentProcess().Id);
        Settings.Folder = dir;      // kullanıcının ayarlarına dokunma
        System.Threading.SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
        WindowsFormsSynchronizationContext.AutoInstall = false;
        try
        {
            if (args.Length > 0 && args[0] == "/canli") Live(); else Offline(args.Length > 0 ? args[0] : null, dir);
        }
        catch (Exception ex) { Console.WriteLine(ex); fails++; }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
        Console.WriteLine(fails == 0 ? "Bütün testler geçti." : fails + " HATA");
        return fails == 0 ? 0 : 1;
    }

    static void Offline(string shot, string dir)
    {
        Check(new Combo(3, '1').ToString() == "Ctrl+Alt+1", "kısayol yazısı");
        var seen = new HashSet<int>(); bool dup = false;
        foreach (KeyItem k in KeyList.All) dup |= !seen.Add(k.Vk);
        Check(!dup && KeyList.All.Count > 90, "tuş listesi tekrarsız (" + KeyList.All.Count + ")");

        Settings s = Settings.Load();
        Check(s.Tiles.Count == 4 && s.OpenKey.Vk == 0x77, "ilk açılış örnekleri");
        s.Tiles.Add(new Tile { Name = "Şöyle = böyle\tğ", Key = new Combo(15, 0x7B), Color = 7, ToFront = true });
        s.OpenKey = new Combo(2, 0x78); s.Size = 2;
        s.Save(); s.Save();
        Settings r = Settings.Load();
        Tile t = r.Tiles[4];
        Check(r.Tiles.Count == 5 && r.OpenKey.Same(s.OpenKey) && r.Size == 2, "ayar kaydet/oku");
        Check(t.Name == "Şöyle = böyle ğ" && t.Key.Same(new Combo(15, 0x7B)) && t.Color == 7 && t.ToFront && !t.KeepOpen, "düğme kaydet/oku");
        File.AppendAllText(Path.Combine(dir, "ayarlar.txt"), "bozuk\r\ndugme=x\r\ndugme=3\t999\t0\t0\t0\ta\r\ndugme=3\t65\t99\t1\t0\tb\r\nboyut=9\r\nactus=0\t0\r\n");
        r = Settings.Load();
        Check(r.Tiles.Count == 6 && r.Tiles[5].Color == 0 && r.Size == 1 && r.OpenKey.Same(s.OpenKey), "bozuk satırlar atlanıyor");
        r.Tiles.Clear(); r.Save();
        Check(Settings.Load().Tiles.Count == 0, "hepsi silinince örnekler geri gelmiyor");

        var log = new List<string>();
        var real = Sender.Output;
        Sender.Output = delegate(int vk, bool d) { log.Add((d ? "+" : "-") + vk.ToString("X")); return true; };
        Wait(Sender.Send(new Combo(3, '1')));
        string joined = string.Join(" ", log);
        Check(joined.EndsWith("+A2 +A4 +31 -31 -A4 -A2"), "basma/bırakma sırası: " + joined);
        log.Clear();
        Sender.Output = delegate(int vk, bool d) { log.Add((d ? "+" : "-") + vk.ToString("X")); return !(d && vk == '1'); };
        Task<bool> f = Sender.Send(new Combo(3, '1')); Wait(f);
        Check(!f.Result && string.Join(" ", log).EndsWith("-A4 -A2"), "hata olunca Ctrl/Alt bırakılıyor");
        Sender.Output = real;

        Check(SettingsDialog.ExportSource(Path.Combine(dir, "kaynak")) >= 8 && File.Exists(Path.Combine(dir, "kaynak", "src", "App.cs")), "gömülü kaynak kodu çıkıyor");

        if (shot == null) return;
        Settings.Folder = Path.Combine(dir, "yok");
        s = Settings.Load();
        using (var p = new PanelForm(s)) using (Bitmap b = p.Render()) b.Save(shot);
        for (int i = 0; i < 20; i++) s.Tiles.Add(new Tile { Name = "Uzun adlı bir düğme " + i, Key = new Combo(15, 0xB3), Color = i % 8 });
        using (var p = new PanelForm(s)) using (Bitmap b = p.Render()) b.Save(Path.ChangeExtension(shot, "2.png"));
        ShotDialog(new TileDialog(s.Tiles[2], s.OpenKey), Path.ChangeExtension(shot, "3.png"));
        ShotDialog(new SettingsDialog(s, IntPtr.Zero), Path.ChangeExtension(shot, "4.png"));
    }

    static void ShotDialog(Form f, string path)
    {
        using (f)
        {
            // Ekranın dışında gösterilir; yalnızca kendi penceremiz çizilir
            f.StartPosition = FormStartPosition.Manual; f.Location = new Point(-5000, -5000);
            f.Show(); Application.DoEvents();
            using (var b = new Bitmap(f.Width, f.Height)) { f.DrawToBitmap(b, new Rectangle(0, 0, f.Width, f.Height)); b.Save(path); }
        }
    }

    // Kimsenin kullanmadığı Ctrl+Alt+Shift+F22/F23 ile uçtan uca deneme
    static void Live()
    {
        var s = new Settings();
        s.OpenKey = new Combo(7, 0x86);                                                                   // F23
        s.Tiles.Add(new Tile { Name = "kapanan", Key = new Combo(7, 0x85) });                              // F22
        s.Tiles.Add(new Tile { Name = "açık kalan", Key = new Combo(7, 0x85), KeepOpen = true });
        s.Tiles.Add(new Tile { Name = "öne", Key = new Combo(0, 0x85), ToFront = true });
        using (var game = new Listener { Text = "Sahte oyun", Size = new Size(500, 300), StartPosition = FormStartPosition.CenterScreen, TopMost = true })
        using (var back = new Listener())
        using (var p = new PanelForm(s))
        {
            IntPtr h = p.Handle;
            Check(Native.RegisterHotKey(back.Handle, 5, 7, 0x85), "arka plan kısayolu kaydedildi");
            Check(p.RegisterOpenKey(), "açma tuşu kaydedildi");
            game.Show(); game.Activate(); Native.SetForegroundWindow(game.Handle); Pump(300);
            if (Native.GetForegroundWindow() != game.Handle) { Check(false, "sahte oyun öne gelemedi, deneme yapılamadı"); return; }

            Wait(Sender.Send(s.OpenKey)); Pump(300);
            Check(p.Visible && Native.GetForegroundWindow() == p.Handle, "açma tuşu paneli açıp öne getirdi");
            Wait(Sender.Send(s.OpenKey)); Pump(300);
            Check(!p.Visible && Native.GetForegroundWindow() == game.Handle, "aynı tuş kapattı, odak oyunda");

            p.OpenPanel(); Pump(200); game.KeysSeen.Clear();
            Wait(p.Run(0)); Pump(200);
            Check(back.Hits == 1, "arka plan kısayolu çalıştı");
            Check(!p.Visible && Native.GetForegroundWindow() == game.Handle, "panel kapandı, odak oyunda");
            Check(game.KeysSeen.Count == 0, "oyun hiçbir tuş görmedi");

            p.OpenPanel(); Pump(200);
            Wait(p.Run(1)); Wait(p.Run(1)); Pump(100);
            Check(back.Hits == 3 && p.Visible, "açık kalan düğme iki kez çalıştı");

            Wait(p.Run(2)); Pump(200);
            Check(!p.Visible && game.KeysSeen.Contains(0x85), "öne giden kısayol oyuna ulaştı");
            foreach (int m in new[] { 0x10, 0x11, 0x12, 0x5B })
                Check((Native.GetAsyncKeyState(m) & 0x8000) == 0, "takılı tuş yok: " + m.ToString("X"));
            p.UnregisterOpenKey(); Native.UnregisterHotKey(back.Handle, 5);
        }
    }
}
