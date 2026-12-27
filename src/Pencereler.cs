// Düğme düzenleme ve ayar pencereleri
using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace HizliPanel
{
    class DarkDialog : Form
    {
        protected DarkDialog(string title, int w, int h)
        {
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = title;
            Font = new Font("Segoe UI", 9.75f);
            BackColor = Theme.Back;
            ForeColor = Theme.Text;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterScreen;
            TopMost = true;
            ClientSize = new Size(w, h);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int on = 1;
            try { Native.DwmSetWindowAttribute(Handle, 20, ref on, 4); } catch { }
        }

        protected Label L(string t, int x, int y, int w, int h, bool dim)
        {
            var l = new Label { Text = t, Location = new Point(x, y), Size = new Size(w, h), ForeColor = dim ? Theme.Dim : Theme.Text };
            Controls.Add(l);
            return l;
        }

        protected Button B(string t, int x, int y, int w, bool primary)
        {
            var b = new Button
            {
                Text = t, Location = new Point(x, y), Size = new Size(w, 34), FlatStyle = FlatStyle.Flat,
                BackColor = primary ? Color.FromArgb(45, 110, 200) : Theme.Card, ForeColor = Theme.Text
            };
            b.FlatAppearance.BorderSize = 0;
            Controls.Add(b);
            return b;
        }

        protected void Warn(string t)
        {
            MessageBox.Show(this, t, "Hızlı Panel", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    // Ctrl/Alt/Shift/Win kutucukları + tuş listesi. Tuşa basarak seçme yoktur: başka programın
    // kullandığı kısayol bize hiç ulaşmaz, üstelik o programda çalışıverir.
    class ComboPicker : Panel
    {
        readonly CheckBox[] mods = new CheckBox[4];
        readonly ComboBox key = new ComboBox();
        static readonly int[] bits = { Combo.CTRL, Combo.ALT, Combo.SHIFT, Combo.WIN };

        public ComboPicker(int x, int y)
        {
            Location = new Point(x, y);
            Size = new Size(430, 34);
            string[] n = { "Ctrl", "Alt", "Shift", "Win" };
            for (int i = 0; i < 4; i++)
            {
                mods[i] = new CheckBox { Text = n[i], Location = new Point(i * 60, 4), Size = new Size(60, 24) };
                Controls.Add(mods[i]);
            }
            key.DropDownStyle = ComboBoxStyle.DropDownList;
            key.FlatStyle = FlatStyle.Flat;
            key.BackColor = Theme.Card;
            key.ForeColor = Theme.Text;
            key.Location = new Point(244, 3);
            key.Width = 184;
            key.MaxDropDownItems = 16;
            foreach (KeyItem k in KeyList.All) key.Items.Add(k);
            Controls.Add(key);
        }

        public Combo Value
        {
            get
            {
                var k = key.SelectedItem as KeyItem;
                if (k == null) return null;
                int m = 0;
                for (int i = 0; i < 4; i++) if (mods[i].Checked) m |= bits[i];
                return new Combo(m, k.Vk);
            }
            set
            {
                for (int i = 0; i < 4; i++) mods[i].Checked = (value.Mods & bits[i]) != 0;
                key.SelectedIndex = -1;
                foreach (KeyItem k in key.Items) if (k.Vk == value.Vk) { key.SelectedItem = k; break; }
            }
        }
    }

    class TileDialog : DarkDialog
    {
        public Tile Result;
        readonly TextBox name = new TextBox();
        readonly ComboPicker combo;
        readonly Button[] swatches = new Button[Theme.Colors.Length];
        readonly RadioButton rbBack, rbFront;
        readonly CheckBox keep;
        int color = 4;

        public TileDialog(Tile t, Combo openKey) : base(t == null ? "Yeni düğme" : "Düğmeyi düzenle", 470, 392)
        {
            L("Düğmenin adı", 20, 16, 300, 22, false);
            name.SetBounds(20, 40, 428, 28);
            name.MaxLength = 40;
            name.BackColor = Theme.Card;
            name.ForeColor = Theme.Text;
            name.BorderStyle = BorderStyle.FixedSingle;
            Controls.Add(name);

            L("Basılacak kısayol", 20, 80, 300, 22, false);
            combo = new ComboPicker(20, 102);
            Controls.Add(combo);

            L("Renk", 20, 146, 300, 22, false);
            for (int i = 0; i < swatches.Length; i++)
            {
                int n = i;
                var b = new Button { Location = new Point(20 + i * 44, 170), Size = new Size(36, 30), FlatStyle = FlatStyle.Flat, BackColor = Theme.Colors[i] };
                b.Click += delegate { Pick(n); };
                swatches[i] = b;
                Controls.Add(b);
            }

            L("Kısayol nereye gitsin?", 20, 214, 300, 22, false);
            rbBack = new RadioButton { Text = "Arka plandaki programa (Ses Merkezi, Discord, OBS…)", Location = new Point(20, 238), Size = new Size(430, 24), Checked = true };
            rbFront = new RadioButton { Text = "Öndeki oyuna ya da programa", Location = new Point(20, 264), Size = new Size(430, 24) };
            keep = new CheckBox { Text = "Basınca panel açık kalsın (ses artırma gibi art arda basılanlar)", Location = new Point(20, 298), Size = new Size(440, 24) };
            rbFront.CheckedChanged += delegate { keep.Enabled = !rbFront.Checked; if (rbFront.Checked) keep.Checked = false; };
            Controls.Add(rbBack); Controls.Add(rbFront); Controls.Add(keep);

            Button ok = B("Kaydet", 238, 342, 100, true), cancel = B("Vazgeç", 348, 342, 100, false);
            cancel.DialogResult = DialogResult.Cancel;
            AcceptButton = ok; CancelButton = cancel;

            if (t != null)
            {
                name.Text = t.Name; combo.Value = t.Key; color = t.Color;
                rbFront.Checked = t.ToFront; keep.Checked = t.KeepOpen;
            }
            Pick(color);

            ok.Click += delegate
            {
                Combo c = combo.Value;
                if (c == null) { Warn("Listeden bir tuş seçin."); return; }
                if (c.Same(openKey)) { Warn(c + " paneli açan tuş. Düğme için başka bir kısayol seçin."); return; }
                if (c.Vk == 0x2E && (c.Mods & 3) == 3) { Warn("Ctrl+Alt+Delete'i Windows programlara kapatmıştır, gönderilemez."); return; }
                string n = name.Text.Trim();
                Result = new Tile { Name = n == "" ? c.ToString() : n, Key = c, Color = color, KeepOpen = keep.Checked, ToFront = rbFront.Checked };
                DialogResult = DialogResult.OK;
            };
        }

        void Pick(int n)
        {
            color = n;
            for (int i = 0; i < swatches.Length; i++)
            {
                swatches[i].FlatAppearance.BorderSize = i == n ? 3 : 0;
                swatches[i].FlatAppearance.BorderColor = Color.White;
            }
        }
    }

    class SettingsDialog : DarkDialog
    {
        public SettingsDialog(Settings cfg, IntPtr hotkeyWindow) : base("Hızlı Panel - Ayarlar", 470, 372)
        {
            L("Paneli açan tuş", 20, 16, 300, 22, false);
            var combo = new ComboPicker(20, 38);
            combo.Value = cfg.OpenKey;
            Controls.Add(combo);
            L("Oyunda kullanmadığınız bir tuş seçin. Farenin yan tuşuyla açmak için fare programında yan tuşa bu tuşu atayın.", 20, 76, 430, 50, true);

            L("Panelin boyutu", 20, 130, 300, 22, false);
            string[] n = { "Küçük", "Normal", "Büyük" };
            var size = new RadioButton[3];
            for (int i = 0; i < 3; i++)
            {
                size[i] = new RadioButton { Text = n[i], Location = new Point(20 + i * 100, 154), Size = new Size(96, 24), Checked = cfg.Size == i };
                Controls.Add(size[i]);
            }

            L("Program siz başlatınca çalışır, Windows ile kendiliğinden açılmaz. Kapatmak için saatin yanındaki " +
              "simgeye sağ tıklayıp Çıkış'ı seçin.", 20, 192, 430, 42, true);
            Version v = Assembly.GetExecutingAssembly().GetName().Version;
            L("Sürüm " + v.Major + "." + v.Minor, 20, 246, 120, 22, true);
            Button src = B("Kılavuz ve kaynak kodu kaydet…", 208, 238, 240, false);
            src.Click += delegate { SaveSource(); };

            Button ok = B("Kaydet", 238, 322, 100, true), cancel = B("Vazgeç", 348, 322, 100, false);
            cancel.DialogResult = DialogResult.Cancel;
            AcceptButton = ok; CancelButton = cancel;
            ok.Click += delegate
            {
                Combo c = combo.Value;
                if (c == null) { Warn("Listeden bir tuş seçin."); return; }
                foreach (Tile t in cfg.Tiles)
                    if (t.Key.Same(c)) { Warn(c + " kısayolu \"" + t.Name + "\" düğmesinde kullanılıyor. Başka bir tuş seçin."); return; }
                bool typing = (c.Mods & ~Combo.SHIFT) == 0 &&
                    ((c.Vk >= '0' && c.Vk <= 'Z') || c.Vk == 0x20 || c.Vk == 0x0D || c.Vk == 0x08 || c.Vk == 0x09 || c.Vk == 0x1B || c.Vk >= 0xBA);
                if (typing) { Warn("Bu tuş yazı yazarken gerekli, paneli açmaya ayrılırsa başka yerde çalışmaz. F8 gibi bir tuş seçin ya da Ctrl/Alt ekleyin."); return; }
                // Başka program kullanıyor mu, dene
                if (!Native.RegisterHotKey(hotkeyWindow, 2, (uint)c.Mods, (uint)c.Vk))
                {
                    Warn(c + " tuşunu başka bir program kullanıyor. Başka bir tuş seçin.");
                    return;
                }
                Native.UnregisterHotKey(hotkeyWindow, 2);
                cfg.OpenKey = c;
                for (int i = 0; i < 3; i++) if (size[i].Checked) cfg.Size = i;
                DialogResult = DialogResult.OK;
            };
        }

        void SaveSource()
        {
            using (var d = new FolderBrowserDialog { Description = "Kılavuz ve kaynak kodunun kaydedileceği klasör" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    string root = Path.Combine(d.SelectedPath, "HizliPanel-kaynak");
                    ExportSource(root);
                    MessageBox.Show(this, "Kaydedildi: " + root, "Hızlı Panel");
                }
                catch (Exception ex) { Warn("Kaydedilemedi: " + ex.Message); }
            }
        }

        public static int ExportSource(string root)
        {
            Assembly a = Assembly.GetExecutingAssembly();
            int n = 0;
            foreach (string r in a.GetManifestResourceNames())
            {
                string f = Path.Combine(root, r.Replace('/', '\\'));
                Directory.CreateDirectory(Path.GetDirectoryName(f));
                using (Stream i = a.GetManifestResourceStream(r)) using (Stream o = File.Create(f)) i.CopyTo(o);
                n++;
            }
            return n;
        }
    }
}
