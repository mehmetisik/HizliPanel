// Başlangıç, tek kopya denetimi ve tepsi simgesi
using System;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Security.Principal;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Hızlı Panel")]
[assembly: AssemblyProduct("Hızlı Panel")]
[assembly: AssemblyVersion("1.0.0.0")]

namespace HizliPanel
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            bool takeOver = args.Length > 0 && args[0] == "/devral";
            using (var mutex = new Mutex(false, "HizliPanel_TekKopya"))
            {
                bool mine;
                try { mine = mutex.WaitOne(takeOver ? 5000 : 0); }
                catch (AbandonedMutexException) { mine = true; }
                if (!mine)
                {
                    // Zaten açık: çalışan kopyaya paneli açtır
                    Native.AllowSetForegroundWindow(-1);
                    Native.PostMessage((IntPtr)0xFFFF, PanelForm.OpenMessage, IntPtr.Zero, IntPtr.Zero);
                    return;
                }
                Native.SetProcessDPIAware();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using (var tray = new Tray()) Application.Run(tray);
                mutex.ReleaseMutex();
            }
        }
    }

    class Tray : ApplicationContext
    {
        readonly Settings cfg;
        readonly PanelForm panel;
        readonly NotifyIcon icon;

        public Tray()
        {
            string loadError = null;
            try { cfg = Settings.Load(); }
            catch (Exception ex) { cfg = null; loadError = ex.Message; }
            if (cfg == null)
            {
                // Okunamayan dosyanın üstüne boş liste yazılmasın
                MessageBox.Show("Ayar dosyası okunamadı, program kapanacak: " + loadError, "Hızlı Panel", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Environment.Exit(1);
            }
            panel = new PanelForm(cfg);
            IntPtr h = panel.Handle;    // gizliyken de açma tuşunu alabilsin

            bool admin = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
            var menu = new ContextMenuStrip();
            menu.Items.Add("Paneli aç", null, delegate { if (!panel.Visible) panel.OpenPanel(); });
            menu.Items.Add("Ayarlar…", null, delegate { panel.ShowSettings(); });
            if (!admin) menu.Items.Add("Yönetici olarak yeniden başlat", null, delegate { RestartAsAdmin(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Çıkış", null, delegate { ExitThread(); });

            icon = new NotifyIcon { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath), ContextMenuStrip = menu, Visible = true };
            icon.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left && !panel.Visible) panel.OpenPanel(); };
            menu.Opening += delegate { icon.Text = Tip(); };

            panel.Failed += delegate(Tile t)
            {
                icon.ShowBalloonTip(5000, "Hızlı Panel", "\"" + t.Name + "\" kısayolu gönderilemedi. Oyun yönetici olarak çalışıyorsa " +
                    "bu simgeye sağ tıklayıp \"Yönetici olarak yeniden başlat\"ı deneyin.", ToolTipIcon.Warning);
            };

            bool ok = panel.RegisterOpenKey();
            icon.Text = Tip();
            if (!ok)
                icon.ShowBalloonTip(8000, "Hızlı Panel", cfg.OpenKey + " tuşunu başka bir program kullanıyor. " +
                    "Panelin sağ üstündeki çarktan başka bir açma tuşu seçin.", ToolTipIcon.Warning);

            // Başlatınca panel bir kez açılır: programın çalıştığı görülsün
            var once = new System.Windows.Forms.Timer { Interval = 50 };
            once.Tick += delegate { once.Dispose(); panel.OpenPanel(); };
            once.Start();
        }

        string Tip() { return "Hızlı Panel - açmak için " + cfg.OpenKey; }

        void RestartAsAdmin()
        {
            try
            {
                Process.Start(new ProcessStartInfo(Application.ExecutablePath, "/devral") { UseShellExecute = true, Verb = "runas" });
                ExitThread();
            }
            catch (System.ComponentModel.Win32Exception) { }    // kullanıcı izin vermedi: çalışmaya devam
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                panel.UnregisterOpenKey();
                icon.Visible = false;
                icon.Dispose();
                panel.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
