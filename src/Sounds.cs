// Countdown v1.0
// © 2026 Ekardis. Tüm hakları saklıdır.
// Bu yazılım Ekardis tarafından yazılmıştır. İzinsiz kopyalanamaz, çoğaltılamaz, dağıtılamaz ve satılamaz.

using System;
using System.Collections.Generic;
using System.IO;
using System.Media;
using System.Text;

namespace Countdown
{
    // Ses secenekleri: programin kendi urettigi sesler + Windows'un hazir sesleri (C:\Windows\Media) + ozel .wav
    static class Sounds
    {
        public const string None = "none";

        public class Item
        {
            public string Key;
            public string Name;
            public Item(string key, string name) { Key = key; Name = name; }
            public override string ToString() { return Name; }
        }

        static readonly string[][] Builtins =
        {
            new string[] { "builtin:short",    "Kısa bip" },
            new string[] { "builtin:beep3",    "Üçlü bip" },
            new string[] { "builtin:digital",  "Dijital saat alarmı" },
            new string[] { "builtin:urgent",   "Hızlı alarm" },
            new string[] { "builtin:dingdong", "Ding-dong" },
            new string[] { "builtin:chime",    "Melodi (çan)" },
            new string[] { "builtin:rising",   "Yükselen ton" },
            new string[] { "builtin:siren",    "Siren" },
        };

        public static List<Item> GetItems()
        {
            List<Item> items = new List<Item>();
            items.Add(new Item(None, "(Sessiz)"));
            foreach (string[] b in Builtins) items.Add(new Item(b[0], b[1]));

            // Windows'ta hazir gelen sesler
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Media");
                if (Directory.Exists(dir))
                {
                    List<string> files = new List<string>(Directory.GetFiles(dir, "*.wav"));
                    files.Sort(delegate(string a, string b)
                    {
                        int pa = Priority(a), pb = Priority(b);
                        if (pa != pb) return pa.CompareTo(pb);
                        return string.Compare(Path.GetFileName(a), Path.GetFileName(b), StringComparison.OrdinalIgnoreCase);
                    });
                    foreach (string f in files)
                        items.Add(new Item("file:" + f, "Windows: " + Path.GetFileNameWithoutExtension(f)));
                }
            }
            catch { }
            return items;
        }

        static int Priority(string path)
        {
            string n = Path.GetFileName(path).ToLowerInvariant();
            if (n.StartsWith("alarm")) return 0;
            if (n.StartsWith("ring")) return 1;
            return 2;
        }

        public static string DisplayName(string key)
        {
            if (string.IsNullOrEmpty(key) || key == None) return "(Sessiz)";
            foreach (string[] b in Builtins) if (b[0] == key) return b[1];
            if (key.StartsWith("file:")) return "Dosya: " + Path.GetFileName(key.Substring(5));
            return key;
        }

        // ---------- Calma ----------

        static SoundPlayer current; // calarken bellekten silinmesin
        static readonly Dictionary<string, byte[]> cache = new Dictionary<string, byte[]>();

        public static void Play(string key)
        {
            if (string.IsNullOrEmpty(key) || key == None) return;
            try
            {
                SoundPlayer p;
                if (key.StartsWith("file:"))
                {
                    string path = key.Substring(5);
                    if (!File.Exists(path)) { Play("builtin:beep3"); return; }
                    p = new SoundPlayer(path);
                }
                else
                {
                    byte[] wav;
                    if (!cache.TryGetValue(key, out wav))
                    {
                        wav = Synth(key);
                        if (wav == null) return;
                        cache[key] = wav;
                    }
                    p = new SoundPlayer(new MemoryStream(wav));
                }
                p.Load();
                p.Play();
                current = p;
            }
            catch { }
        }

        // ---------- Ses uretimi ----------

        const int SR = 22050;

        static byte[] Synth(string key)
        {
            List<float> b = new List<float>();
            switch (key)
            {
                case "builtin:short":
                    Tone(b, 880, 880, 130, 0.8, false);
                    break;
                case "builtin:beep3":
                    for (int i = 0; i < 3; i++) { Tone(b, 1250, 1250, 170, 0.8, false); Silence(b, 70); }
                    break;
                case "builtin:digital":
                    for (int r = 0; r < 3; r++)
                    {
                        for (int i = 0; i < 4; i++) { Tone(b, 2050, 2050, 70, 0.55, true); Silence(b, 55); }
                        Silence(b, 330);
                    }
                    break;
                case "builtin:urgent":
                    for (int i = 0; i < 8; i++) { Tone(b, 1600, 1600, 85, 0.55, true); Silence(b, 40); }
                    break;
                case "builtin:dingdong":
                    Bell(b, 1318.5, 650);
                    Bell(b, 1046.5, 1300);
                    break;
                case "builtin:chime":
                    Bell(b, 523.25, 200);
                    Bell(b, 659.25, 200);
                    Bell(b, 783.99, 200);
                    Bell(b, 1046.5, 1100);
                    break;
                case "builtin:rising":
                    for (int i = 0; i < 2; i++) { Tone(b, 600, 1500, 450, 0.8, false); Silence(b, 120); }
                    break;
                case "builtin:siren":
                    for (int i = 0; i < 3; i++) { Tone(b, 700, 1150, 260, 0.8, false); Tone(b, 1150, 700, 260, 0.8, false); }
                    break;
                default:
                    return null;
            }
            return ToWav(b);
        }

        static void Silence(List<float> b, int ms)
        {
            int n = SR * ms / 1000;
            for (int i = 0; i < n; i++) b.Add(0f);
        }

        // Duz ton (frekans f0'dan f1'e kayabilir); square = kare dalga (dijital saat sesi)
        static void Tone(List<float> b, double f0, double f1, int ms, double vol, bool square)
        {
            int n = SR * ms / 1000;
            int att = SR * 5 / 1000, rel = SR * 12 / 1000;
            double phase = 0;
            for (int i = 0; i < n; i++)
            {
                double f = f0 + (f1 - f0) * i / n;
                phase += 2 * Math.PI * f / SR;
                double v = Math.Sin(phase);
                if (square) v = v >= 0 ? 1 : -1;
                double env = 1;
                if (i < att) env = (double)i / att;
                else if (i > n - rel) env = (double)(n - i) / rel;
                b.Add((float)(v * vol * env));
            }
        }

        // Can sesi: harmonikli, ussel sonumlu
        static void Bell(List<float> b, double f, int ms)
        {
            int n = SR * ms / 1000;
            int att = SR * 3 / 1000, rel = SR * 20 / 1000;
            for (int i = 0; i < n; i++)
            {
                double t = (double)i / SR;
                double v = 0.6 * Math.Sin(2 * Math.PI * f * t) * Math.Exp(-t * 3.0)
                         + 0.25 * Math.Sin(2 * Math.PI * f * 2.0 * t) * Math.Exp(-t * 5.0)
                         + 0.12 * Math.Sin(2 * Math.PI * f * 3.01 * t) * Math.Exp(-t * 8.0);
                double env = 1;
                if (i < att) env = (double)i / att;
                else if (i > n - rel) env = (double)(n - i) / rel;
                b.Add((float)(v * env * 1.1));
            }
        }

        static byte[] ToWav(List<float> samples)
        {
            int dataLen = samples.Count * 2;
            using (MemoryStream ms = new MemoryStream(44 + dataLen))
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                w.Write(Encoding.ASCII.GetBytes("RIFF"));
                w.Write(36 + dataLen);
                w.Write(Encoding.ASCII.GetBytes("WAVE"));
                w.Write(Encoding.ASCII.GetBytes("fmt "));
                w.Write(16);
                w.Write((short)1);      // PCM
                w.Write((short)1);      // mono
                w.Write(SR);
                w.Write(SR * 2);        // byte rate
                w.Write((short)2);      // block align
                w.Write((short)16);     // bit
                w.Write(Encoding.ASCII.GetBytes("data"));
                w.Write(dataLen);
                foreach (float s in samples)
                {
                    float c = Math.Max(-1f, Math.Min(1f, s));
                    w.Write((short)(c * 32000));
                }
                w.Flush();
                return ms.ToArray();
            }
        }
    }
}
