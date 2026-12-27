// Oyunun üstünde açılan panel. Tek pencere; düğmeler elle çizilir.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace HizliPanel
{
    static class Theme
    {
        public static readonly Color Back = Color.FromArgb(24, 26, 32);
        public static readonly Color Card = Color.FromArgb(39, 42, 51);
        public static readonly Color CardHot = Color.FromArgb(56, 60, 73);
        public static readonly Color Text = Color.FromArgb(240, 242, 246);
        public static readonly Color Dim = Color.FromArgb(160, 166, 180);
        public static readonly Color[] Colors =
        {
            Color.FromArgb(120, 130, 150), Color.FromArgb(235, 87, 87), Color.FromArgb(242, 153, 74),
            Color.FromArgb(76, 175, 120), Color.FromArgb(66, 150, 245), Color.FromArgb(155, 110, 240),
            Color.FromArgb(240, 200, 70), Color.FromArgb(235, 100, 175)
        };

        public static GraphicsPath Round(RectangleF r, float d)
        {
            var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    class PanelForm : Form
    {
        const int HotkeyId = 1;
        const double PanelOpacity = 0.97;
        public static readonly uint OpenMessage = Native.RegisterWindowMessage("HizliPanel_Ac");

        readonly Settings cfg;
        IntPtr prev;            // panel açılmadan önce öndeki pencere
        bool busy;              // kısayol gönderiliyor: gelen tuşları ve odak kaybını yok say
        bool dialog;            // düzenleme/ayar penceresi açık
        float u = 1;            // ölçek (ekran ölçeği x boyut ayarı)
        int cols;
        int hot = -1;           // üstünde durulan: 0.. düğme, Tiles.Count "+", GearId, CloseId
        int flash = -1;         // az önce çalışan (panel açık kalırsa kısa süre parlar)
        const int GearId = 1000, CloseId = 1001;

        public bool HotkeyOk { get; private set; }

        public PanelForm(Settings s)
        {
            cfg = s;
            Text = "Hızlı Panel";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            KeyPreview = true;
            BackColor = Theme.Back;
            Opacity = PanelOpacity;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            // Art arda hızlı tıklama (ses artır gibi) çift tıklama sayılıp kaybolmasın
            SetStyle(ControlStyles.StandardDoubleClick, false);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams p = base.CreateParams;
                p.ExStyle |= 0x80;          // Alt+Tab listesinde görünmesin
                p.ClassStyle |= 0x20000;    // gölge
                return p;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int round = 2;
            try { Native.DwmSetWindowAttribute(Handle, 33, ref round, 4); } catch { }
            // Program yönetici olarak açıkken ikinci kez başlatılırsa mesaj yine ulaşsın
            Native.ChangeWindowMessageFilterEx(Handle, OpenMessage, 1, IntPtr.Zero);
        }

        // -------------------------------------------------------- Açma tuşu
        public bool RegisterOpenKey()
        {
            Native.UnregisterHotKey(Handle, HotkeyId);
            HotkeyOk = Native.RegisterHotKey(Handle, HotkeyId, (uint)cfg.OpenKey.Mods | Native.MOD_NOREPEAT, (uint)cfg.OpenKey.Vk);
            return HotkeyOk;
        }

        public void UnregisterOpenKey() { Native.UnregisterHotKey(Handle, HotkeyId); }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_HOTKEY) { Toggle(); return; }
            if (m.Msg == (int)OpenMessage) { if (!Visible) OpenPanel(); return; }
            base.WndProc(ref m);
        }

        // -------------------------------------------------------- Aç / kapat
        public void Toggle()
        {
            if (busy || dialog) return;
            if (Visible) ClosePanel(); else OpenPanel();
        }

        public void OpenPanel()
        {
            if (busy || dialog) return;
            IntPtr fg = Native.GetForegroundWindow();
            prev = fg == Handle ? IntPtr.Zero : fg;
            Screen scr = prev != IntPtr.Zero ? Screen.FromHandle(prev) : Screen.FromPoint(Cursor.Position);
            DoLayout(scr.WorkingArea);
            hot = -1; flash = -1;
            Opacity = PanelOpacity;
            Show();
            Native.SetForegroundWindow(Handle);
            Activate();
            Native.ClipCursor(IntPtr.Zero);     // oyunun kilitlediği imleci serbest bırak
            Invalidate();
        }

        // Odağı oyuna geri verip gizler. Araya başka pencere girdiyse ona dokunmaz.
        public void ClosePanel()
        {
            bool was = busy;
            busy = true;
            try
            {
                if (Native.GetForegroundWindow() == Handle && prev != IntPtr.Zero && Native.IsWindow(prev))
                {
                    // Özel tam ekran oyunlar odağı kaybedince küçülür; geri aç
                    if (Native.IsIconic(prev)) Native.ShowWindowAsync(prev, 9);
                    Native.SetForegroundWindow(prev);
                }
                Hide();
            }
            finally { busy = was; }
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if (!busy && !dialog && Visible) Hide();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // Alt+F4 (elle ya da gönderilen kısayolla) programı kapatmasın
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                if (!busy) ClosePanel();
            }
            base.OnFormClosing(e);
        }

        // -------------------------------------------------------- Kısayolu çalıştır
        public async Task Run(int i)
        {
            if (busy || i < 0 || i >= cfg.Tiles.Count) return;
            Tile t = cfg.Tiles[i];
            busy = true;
            bool ok = true;
            try
            {
                if (t.ToFront)
                {
                    IntPtr target = prev;
                    ClosePanel();
                    for (int n = 0; n < 40 && Native.GetForegroundWindow() != target; n++) await Task.Delay(20);
                    // Hedef öne gelmediyse tuşlar yanlış pencereye gitmesin
                    ok = target != IntPtr.Zero && Native.GetForegroundWindow() == target;
                    if (ok) { await Task.Delay(80); ok = await Sender.Send(t.Key); }
                }
                else
                {
                    // Kısayol panel öndeyken gönderilir: arka plandaki programlar duyar,
                    // oyun "1" gibi tuşları görüp silah değiştirmez.
                    if (t.KeepOpen) { flash = i; Invalidate(); }
                    else Opacity = 0;
                    ok = await Sender.Send(t.Key);
                    await Task.Delay(40);       // gönderilen tuşların pencere mesajları bitsin
                    if (!t.KeepOpen) ClosePanel();
                }
            }
            finally
            {
                busy = false;
                flash = -1;
                if (Visible)
                {
                    if (Native.GetForegroundWindow() != Handle) Hide(); else Invalidate();
                }
            }
            if (!ok && Failed != null) Failed(t);
        }

        public event Action<Tile> Failed;

        // -------------------------------------------------------- Yerleşim
        int S(float v) { return (int)Math.Round(v * u); }
        const float TileW = 150, TileH = 96, Gap = 10, Pad = 16, Head = 44, Foot = 30;

        void DoLayout(Rectangle area)
        {
            int n = cfg.Tiles.Count + (cfg.Tiles.Count < Settings.MaxTiles ? 1 : 0);
            cols = n <= 6 ? 3 : n <= 16 ? 4 : 6;
            int rows = (n + cols - 1) / cols;
            float w = Pad * 2 + cols * TileW + (cols - 1) * Gap;
            float h = Head + rows * TileH + (rows - 1) * Gap + Foot + 8;
            float dpi;
            using (Graphics g = CreateGraphics()) dpi = g.DpiX / 96f;
            u = dpi * (cfg.Size == 0 ? 0.8f : cfg.Size == 2 ? 1.3f : 1f);
            u = Math.Min(u, Math.Min(area.Width * 0.95f / w, area.Height * 0.95f / h));
            var size = new Size(S(w), S(h));
            Bounds = new Rectangle(area.X + (area.Width - size.Width) / 2, area.Y + (area.Height - size.Height) / 2, size.Width, size.Height);
        }

        Rectangle TileRect(int i)
        {
            return new Rectangle(S(Pad + (i % cols) * (TileW + Gap)), S(Head + (i / cols) * (TileH + Gap)), S(TileW), S(TileH));
        }
        Rectangle CloseRect { get { return new Rectangle(ClientSize.Width - S(42), S(8), S(30), S(28)); } }
        Rectangle GearRect { get { return new Rectangle(ClientSize.Width - S(76), S(8), S(30), S(28)); } }

        int HitTest(Point p)
        {
            if (CloseRect.Contains(p)) return CloseId;
            if (GearRect.Contains(p)) return GearId;
            int n = cfg.Tiles.Count + (cfg.Tiles.Count < Settings.MaxTiles ? 1 : 0);
            for (int i = 0; i < n; i++) if (TileRect(i).Contains(p)) return i;
            return -1;
        }

        // -------------------------------------------------------- Çizim
        Font F(float px, FontStyle st) { return new Font("Segoe UI", Math.Max(8f, px * u), st, GraphicsUnit.Pixel); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(Theme.Back);
            using (Font title = F(16, FontStyle.Bold))
            using (Font name = F(15, FontStyle.Bold))
            using (Font small = F(12, FontStyle.Regular))
            using (Font plus = F(30, FontStyle.Regular))
            using (var icon = new Font("Segoe MDL2 Assets", 14 * u, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var text = new SolidBrush(Theme.Text))
            using (var dim = new SolidBrush(Theme.Dim))
            using (var mid = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            using (var left = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter })
            using (var line = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            {
                g.DrawString("Hızlı Panel", title, text, new RectangleF(S(Pad), S(6), S(250), S(32)), left);
                DrawIcon(g, GearRect, "\uE713", hot == GearId, icon, text, mid);
                DrawIcon(g, CloseRect, "\uE711", hot == CloseId, icon, text, mid);

                for (int i = 0; i < cfg.Tiles.Count; i++)
                {
                    Tile t = cfg.Tiles[i];
                    Rectangle r = TileRect(i);
                    Color c = Theme.Colors[t.Color];
                    using (GraphicsPath p = Theme.Round(r, S(14)))
                    using (var b = new SolidBrush(flash == i ? c : hot == i ? Theme.CardHot : Theme.Card))
                    using (var cb = new SolidBrush(c))
                    {
                        g.FillPath(b, p);
                        GraphicsState st = g.Save();
                        g.SetClip(p);
                        g.FillRectangle(cb, r.X, r.Y, r.Width, S(5));
                        g.Restore(st);
                        if (hot == i) using (var pen = new Pen(c, Math.Max(1.5f, 1.5f * u))) g.DrawPath(pen, p);
                    }
                    g.DrawString(t.Name, name, text, new RectangleF(r.X + S(10), r.Y + S(10), r.Width - S(16), S(50)), left);
                    g.DrawString(t.Key.ToString(), small, flash == i ? text : dim,
                        new RectangleF(r.X + S(10), r.Bottom - S(30), r.Width - S(34), S(22)), line);
                    if (i < 9)
                        g.DrawString((i + 1).ToString(), small, dim, new RectangleF(r.Right - S(26), r.Bottom - S(30), S(22), S(22)), mid);
                }
                if (cfg.Tiles.Count < Settings.MaxTiles)
                {
                    Rectangle r = TileRect(cfg.Tiles.Count);
                    bool h = hot == cfg.Tiles.Count;
                    using (GraphicsPath p = Theme.Round(r, S(14)))
                    using (var pen = new Pen(h ? Theme.Text : Color.FromArgb(80, 86, 100), Math.Max(1, u)))
                    {
                        pen.DashStyle = DashStyle.Dash;
                        g.DrawPath(pen, p);
                    }
                    g.DrawString("+", plus, h ? text : dim, new RectangleF(r.X, r.Y + S(8), r.Width, S(46)), mid);
                    g.DrawString("Düğme ekle", small, h ? text : dim, new RectangleF(r.X, r.Bottom - S(36), r.Width, S(24)), mid);
                }
                g.DrawString("1-9: düğmeye bas   •   Esc: kapat   •   Sağ tık: düzenle", small, dim,
                    new RectangleF(S(Pad), ClientSize.Height - S(Foot), ClientSize.Width - S(Pad * 2), S(24)), line);
            }
        }

        void DrawIcon(Graphics g, Rectangle r, string glyph, bool h, Font f, Brush b, StringFormat sf)
        {
            if (h) using (GraphicsPath p = Theme.Round(r, S(8))) using (var bg = new SolidBrush(Theme.CardHot)) g.FillPath(bg, p);
            g.DrawString(glyph, f, b, r, sf);
        }

        // -------------------------------------------------------- Fare ve klavye
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int h = HitTest(e.Location);
            if (h != hot) { hot = h; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hot != -1) { hot = -1; Invalidate(); }
        }

        protected override async void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (busy || dialog || !Visible) return;
            int h = HitTest(e.Location);
            if (e.Button == MouseButtons.Left)
            {
                if (h == CloseId) ClosePanel();
                else if (h == GearId) ShowSettings();
                else if (h >= 0 && h < cfg.Tiles.Count) await Run(h);
                else if (h == cfg.Tiles.Count) EditTile(-1);
            }
            else if (e.Button == MouseButtons.Right && h >= 0 && h < cfg.Tiles.Count) TileMenu(h, e.Location);
        }

        protected override bool ProcessCmdKey(ref Message msg, System.Windows.Forms.Keys k)
        {
            if (busy) return true;      // kendi gönderdiğimiz tuşlar
            if (k == System.Windows.Forms.Keys.Escape) { ClosePanel(); return true; }
            int v = (int)k, n = -1;
            if (v >= '1' && v <= '9') n = v - '1';
            else if (v >= 0x61 && v <= 0x69) n = v - 0x61;
            if (n >= 0 && n < cfg.Tiles.Count) { Task ignored = Run(n); return true; }
            return base.ProcessCmdKey(ref msg, k);
        }

        // -------------------------------------------------------- Düzenleme
        void TileMenu(int i, Point at)
        {
            var m = new ContextMenuStrip();
            m.Items.Add("Düzenle…", null, delegate { EditTile(i); });
            m.Items.Add("Başa doğru taşı", null, delegate { MoveTile(i, -1); }).Enabled = i > 0;
            m.Items.Add("Sona doğru taşı", null, delegate { MoveTile(i, 1); }).Enabled = i < cfg.Tiles.Count - 1;
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add("Sil…", null, delegate { DeleteTile(i); });
            m.Closed += delegate { BeginInvoke((Action)m.Dispose); };
            m.Show(this, at);
        }

        void MoveTile(int i, int d)
        {
            Tile t = cfg.Tiles[i];
            cfg.Tiles.RemoveAt(i);
            cfg.Tiles.Insert(i + d, t);
            Changed();
        }

        void DeleteTile(int i)
        {
            WithDialog(delegate
            {
                if (MessageBox.Show(this, "\"" + cfg.Tiles[i].Name + "\" düğmesi silinsin mi?", "Hızlı Panel",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
                    cfg.Tiles.RemoveAt(i);
            });
        }

        void EditTile(int i)
        {
            WithDialog(delegate
            {
                using (var d = new TileDialog(i < 0 ? null : cfg.Tiles[i], cfg.OpenKey))
                    if (d.ShowDialog(this) == DialogResult.OK)
                    {
                        if (i < 0) cfg.Tiles.Add(d.Result); else cfg.Tiles[i] = d.Result;
                    }
            });
        }

        // Tepsi menüsünden de çağrılır
        public void ShowSettings()
        {
            if (busy || dialog) return;
            if (!Visible) OpenPanel();
            WithDialog(delegate
            {
                UnregisterOpenKey();        // yeni tuş denenebilsin
                try
                {
                    using (var d = new SettingsDialog(cfg, Handle)) d.ShowDialog(this);
                }
                finally { RegisterOpenKey(); }
            });
        }

        void WithDialog(Action a)
        {
            if (dialog) return;
            dialog = true;
            try { a(); }
            finally { dialog = false; }
            Changed();
            Activate();
        }

        void Changed()
        {
            try { cfg.Save(); }
            catch (Exception ex)
            {
                dialog = true;
                MessageBox.Show(this, "Ayarlar kaydedilemedi: " + ex.Message, "Hızlı Panel", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                dialog = false;
            }
            hot = -1;
            DoLayout(Screen.FromControl(this).WorkingArea);
            Invalidate();
        }

        // Testler için: gizliyken resme çizer
        public Bitmap Render()
        {
            DoLayout(Screen.PrimaryScreen.WorkingArea);
            var b = new Bitmap(ClientSize.Width, ClientSize.Height);
            using (Graphics g = Graphics.FromImage(b)) OnPaint(new PaintEventArgs(g, ClientRectangle));
            return b;
        }
    }
}
