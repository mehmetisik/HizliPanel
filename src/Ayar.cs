// Ayarlar ve düğme listesi: %APPDATA%\HizliPanel\ayarlar.txt
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace HizliPanel
{
    class Tile
    {
        public string Name = "";
        public Combo Key = new Combo(0, 0);
        public int Color;               // Theme.Colors sırası
        public bool KeepOpen;           // tıklayınca panel açık kalsın
        public bool ToFront;            // kısayol öndeki oyuna/programa gitsin (panel önce kapanır)
    }

    class Settings
    {
        public const int MaxTiles = 24;
        public static string Folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HizliPanel");
        static string FilePath { get { return Path.Combine(Folder, "ayarlar.txt"); } }

        public Combo OpenKey = new Combo(0, 0x77);   // F8
        public int Size = 1;                         // 0 küçük, 1 normal, 2 büyük
        public List<Tile> Tiles = new List<Tile>();

        static Settings Defaults()
        {
            // Örnek düğmeler: Ses Merkezi'nin varsayılan kısayolları
            var s = new Settings();
            s.Tiles.Add(new Tile { Name = "Mikrofon", Key = new Combo(3, 'M'), Color = 1 });
            s.Tiles.Add(new Tile { Name = "Uzak ses kapat/aç", Key = new Combo(3, 'K'), Color = 2 });
            s.Tiles.Add(new Tile { Name = "Uzak ses artır", Key = new Combo(3, 0x26), Color = 3, KeepOpen = true });
            s.Tiles.Add(new Tile { Name = "Uzak ses azalt", Key = new Combo(3, 0x28), Color = 3, KeepOpen = true });
            return s;
        }

        static int Int(string t, int min, int max, int def)
        {
            int v;
            return int.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) && v >= min && v <= max ? v : def;
        }

        public static Settings Load()
        {
            if (!File.Exists(FilePath)) return Defaults();
            var s = new Settings();
            foreach (string line in File.ReadAllLines(FilePath, Encoding.UTF8))
            {
                int eq = line.IndexOf('=');
                if (eq < 0) continue;
                string k = line.Substring(0, eq);
                string[] p = line.Substring(eq + 1).Split('\t');
                if (k == "boyut") s.Size = Int(p[0], 0, 2, 1);
                else if (k == "actus" && p.Length >= 2)
                {
                    int vk = Int(p[1], 1, 254, 0);
                    if (vk != 0) s.OpenKey = new Combo(Int(p[0], 0, 15, 0), vk);
                }
                else if (k == "dugme" && p.Length >= 6 && s.Tiles.Count < MaxTiles)
                {
                    int vk = Int(p[1], 1, 254, 0);
                    if (vk == 0) continue;
                    s.Tiles.Add(new Tile
                    {
                        Key = new Combo(Int(p[0], 0, 15, 0), vk),
                        Color = Int(p[2], 0, Theme.Colors.Length - 1, 0),
                        KeepOpen = p[3] == "1",
                        ToFront = p[4] == "1",
                        Name = p[5]
                    });
                }
            }
            return s;
        }

        public void Save()
        {
            var b = new StringBuilder();
            b.AppendLine("actus=" + OpenKey.Mods + "\t" + OpenKey.Vk);
            b.AppendLine("boyut=" + Size);
            foreach (Tile t in Tiles)
                b.AppendLine("dugme=" + t.Key.Mods + "\t" + t.Key.Vk + "\t" + t.Color + "\t" +
                    (t.KeepOpen ? "1" : "0") + "\t" + (t.ToFront ? "1" : "0") + "\t" +
                    t.Name.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' '));
            Directory.CreateDirectory(Folder);
            // Yazarken elektrik giderse eski dosya bozulmasın
            string tmp = FilePath + ".yeni";
            File.WriteAllText(tmp, b.ToString(), new UTF8Encoding(false));
            if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null);
            else File.Move(tmp, FilePath);
        }
    }
}
