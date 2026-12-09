// Countdown v1.0
// © 2026 Ekardis. Tüm hakları saklıdır.
// Bu yazılım Ekardis tarafından yazılmıştır. İzinsiz kopyalanamaz, çoğaltılamaz, dağıtılamaz ve satılamaz.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Windows.Forms;

namespace Countdown
{
    public enum TState { Idle = 0, Running = 1, Paused = 2, Finished = 3 }

    [DataContract]
    public class TimerDef
    {
        [DataMember(Order = 1)] public string Label;
        [DataMember(Order = 2)] public int Seconds;
        [DataMember(Order = 3)] public string Hotkey;

        // Gorunum ("" = varsayilan renk)
        [DataMember(Order = 4)] public string LabelColor;
        [DataMember(Order = 5)] public bool LabelBold;
        [DataMember(Order = 6)] public string DigitColor;
        [DataMember(Order = 7)] public bool DigitBold;

        // Calisma durumu (program kapanip acilinca sayac kaldigi yerden devam etsin diye saklanir)
        [DataMember(Order = 10)] public int State;
        [DataMember(Order = 11)] public long EndUtcTicks;
        [DataMember(Order = 12)] public long RemainingMs;

        // Kaydedilmez
        public bool Warned;

        public TState St
        {
            get { return (TState)State; }
            set { State = (int)value; }
        }

        public TimerDef()
        {
            SetDefaults();
        }

        public TimerDef(string label, int seconds, string hotkey)
        {
            SetDefaults();
            Label = label;
            Seconds = seconds;
            Hotkey = hotkey;
        }

        [OnDeserializing]
        void OnDeserializing(StreamingContext c)
        {
            SetDefaults();
        }

        void SetDefaults()
        {
            Label = "";
            Hotkey = "";
            LabelColor = "";
            DigitColor = "";
            LabelBold = true;
            DigitBold = false;
        }
    }

    [DataContract]
    public class AppConfig
    {
        [DataMember(Order = 1)] public List<TimerDef> Timers;
        [DataMember(Order = 2)] public int Opacity;       // eski: tum pencere saydamligi (artik sadece tasima icin)
        [DataMember(Order = 3)] public int Scale;         // yuzde 50..300
        [DataMember(Order = 4)] public int WarnSeconds;   // bitmeden kac sn once uyari sesi (0 = kapali)
        [DataMember(Order = 5)] public bool Sound;
        [DataMember(Order = 6)] public string SoundFile;  // istege bagli .wav
        [DataMember(Order = 7)] public bool ShowDays;
        [DataMember(Order = 8)] public bool Locked;
        [DataMember(Order = 9)] public string ResetAllHotkey;
        [DataMember(Order = 10)] public string ToggleHotkey;
        [DataMember(Order = 11)] public int X;
        [DataMember(Order = 12)] public int Y;
        [DataMember(Order = 13)] public bool HasPosition;
        [DataMember(Order = 14)] public int Columns;      // 1 = dikey serit
        [DataMember(Order = 15)] public bool ShowHours;
        [DataMember(Order = 16)] public int ButtonScale;  // baslat/sifirla dugme boyutu, yuzde 50..300
        [DataMember(Order = 17)] public bool ClickToStart;// sayacin ustune tiklayinca baslat
        [DataMember(Order = 18)] public int RedSeconds;   // son kac sn kirmizi (0 = kapali)
        [DataMember(Order = 19)] public int BlinkSeconds; // son kac sn yanip soner (0 = kapali)
        [DataMember(Order = 20)] public string LabelFont;
        [DataMember(Order = 21)] public int LabelFontSize; // piksel
        [DataMember(Order = 22)] public string WarnSound;  // Sounds anahtari
        [DataMember(Order = 23)] public string FinishSound;
        [DataMember(Order = 24)] public int ConfigVersion;
        [DataMember(Order = 25)] public string DigitFont;   // "" = dijital 7 segment
        [DataMember(Order = 26)] public int BgOpacity;      // arka plan gorunurlugu yuzde 0..100
        [DataMember(Order = 27)] public int LabelOpacity;   // etiket yazilari yuzde 10..100
        [DataMember(Order = 28)] public int DigitOpacity;   // sayac rakamlari yuzde 10..100

        // Lisans
        [DataMember(Order = 30)] public string LicenseCode;
        [DataMember(Order = 31)] public string LicenseOwner;
        [DataMember(Order = 32)] public long LicenseDeadlineTicks;   // UTC, 0 = sinirsiz
        [DataMember(Order = 33)] public long LicenseLastCheckTicks;  // son basarili cevrimici kontrol (UTC)

        public const int CurrentVersion = 3;

        public AppConfig()
        {
            SetDefaults();
        }

        [OnDeserializing]
        void OnDeserializing(StreamingContext c)
        {
            SetDefaults();
        }

        void SetDefaults()
        {
            Timers = new List<TimerDef>();
            Opacity = 85;
            Scale = 100;
            WarnSeconds = 10;
            Sound = true;
            SoundFile = "";
            ShowDays = false;
            ShowHours = false;
            Locked = false;
            ResetAllHotkey = "Shift+F12";
            ToggleHotkey = "Shift+F11";
            HasPosition = false;
            Columns = 1;
            ButtonScale = 130;
            ClickToStart = true;
            RedSeconds = 15;
            BlinkSeconds = 5;
            LabelFont = "Segoe UI";
            LabelFontSize = 12;
            WarnSound = "builtin:short";
            FinishSound = "builtin:beep3";
            DigitFont = "";
            BgOpacity = 85;
            LabelOpacity = 100;
            DigitOpacity = 100;
            ConfigVersion = 0; // eski dosyalarda alan yoksa 0 kalir -> Migrate calisir
            LicenseCode = "";
            LicenseOwner = "";
        }

        // Eski surum ayar dosyalarini yeni varsayilanlara tasir
        void Migrate()
        {
            if (ConfigVersion < 2)
            {
                ShowDays = false;
                ShowHours = false;
                // Ctrl+F1..F12 bazi bilgisayarlarda baska programlarla cakisiyordu -> Shift
                foreach (TimerDef t in Timers) t.Hotkey = CtrlToShift(t.Hotkey);
                ResetAllHotkey = CtrlToShift(ResetAllHotkey);
                ToggleHotkey = CtrlToShift(ToggleHotkey);
                if (!string.IsNullOrEmpty(SoundFile)) FinishSound = "file:" + SoundFile;
            }
            if (ConfigVersion < 3)
            {
                // Tek saydamlik ayari -> arka plan; yazilar tam gorunur baslar
                BgOpacity = Opacity;
                LabelOpacity = 100;
                DigitOpacity = 100;
            }
            ConfigVersion = CurrentVersion;
        }

        static string CtrlToShift(string hk)
        {
            if (hk != null && hk.StartsWith("Ctrl+F") && hk.Length <= 8)
            {
                int n;
                if (int.TryParse(hk.Substring(6), out n)) return "Shift+F" + n;
            }
            return hk;
        }

        public static AppConfig CreateDefault()
        {
            AppConfig c = new AppConfig();
            c.ConfigVersion = CurrentVersion;
            c.Timers.Add(new TimerDef("SAĞ 1", 11 * 60, "Shift+F1"));
            c.Timers.Add(new TimerDef("SOL 1", 9 * 60, "Shift+F2"));
            c.Timers.Add(new TimerDef("SAĞ 2", 9 * 60, "Shift+F3"));
            c.Timers.Add(new TimerDef("SOL 2", 11 * 60, "Shift+F4"));
            c.Timers.Add(new TimerDef("SAĞ KÖŞE", 4 * 60, "Shift+F5"));
            c.Timers.Add(new TimerDef("SOL KÖŞE", 4 * 60, "Shift+F6"));
            c.Timers.Add(new TimerDef("ÇİTTT DİBİ", 4 * 60, "Shift+F7"));
            c.Timers.Add(new TimerDef("BAHÇE", 6 * 60, "Shift+F8"));
            c.Timers.Add(new TimerDef("FELO MAGE", 6 * 60, "Shift+F9"));
            c.Timers.Add(new TimerDef("ORTA DİSPAK", 6 * 60, "Shift+F10"));
            return c;
        }

        // ---------- Dosya islemleri ----------

        const string FileName = "Countdown.json";
        const string OldFileName = "KOSayac.json"; // onceki surumden tasima

        static string path;

        public static string FilePath
        {
            get
            {
                if (path == null) path = ResolvePath();
                return path;
            }
        }

        static string ResolvePath()
        {
            // Once exe'nin yanina (tasinabilir kullanim), yazilamiyorsa %APPDATA%\Countdown
            try
            {
                string dir = Path.GetDirectoryName(Application.ExecutablePath);
                string p = Path.Combine(dir, FileName);
                using (FileStream fs = new FileStream(p, FileMode.OpenOrCreate, FileAccess.ReadWrite)) { }
                return p;
            }
            catch
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Countdown");
                Directory.CreateDirectory(dir);
                return Path.Combine(dir, FileName);
            }
        }

        static bool HasContent(string p)
        {
            return File.Exists(p) && new FileInfo(p).Length > 0;
        }

        public static AppConfig Load(out bool isNew)
        {
            isNew = false;
            try
            {
                string p = FilePath;
                if (!HasContent(p))
                {
                    string old = Path.Combine(Path.GetDirectoryName(p), OldFileName);
                    if (HasContent(old)) p = old;
                }
                if (HasContent(p))
                {
                    DataContractJsonSerializer ser = new DataContractJsonSerializer(typeof(AppConfig));
                    using (FileStream fs = File.OpenRead(p))
                    {
                        AppConfig c = (AppConfig)ser.ReadObject(fs);
                        if (c.Timers == null) c.Timers = new List<TimerDef>();
                        c.Normalize();
                        c.Migrate();
                        return c;
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ayar dosyası okunamadı, varsayılan ayarlar kullanılacak.\n\n" + ex.Message,
                    "Countdown", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            isNew = true;
            return CreateDefault();
        }

        public void Save()
        {
            try
            {
                DataContractJsonSerializer ser = new DataContractJsonSerializer(typeof(AppConfig));
                using (MemoryStream ms = new MemoryStream())
                {
                    using (var w = JsonReaderWriterFactory.CreateJsonWriter(ms, new UTF8Encoding(false), false, true, "  "))
                    {
                        ser.WriteObject(w, this);
                        w.Flush();
                    }
                    File.WriteAllBytes(FilePath, ms.ToArray());
                }
            }
            catch
            {
                // Kaydetme hatasi oyunu bolmesin
            }
        }

        public void Normalize()
        {
            Opacity = Clamp(Opacity, 20, 100);
            BgOpacity = Clamp(BgOpacity, 0, 100);
            LabelOpacity = Clamp(LabelOpacity, 10, 100);
            DigitOpacity = Clamp(DigitOpacity, 10, 100);
            if (DigitFont == null) DigitFont = "";
            Scale = Clamp(Scale, 50, 300);
            ButtonScale = Clamp(ButtonScale, 50, 300);
            WarnSeconds = Clamp(WarnSeconds, 0, 3600);
            RedSeconds = Clamp(RedSeconds, 0, 3600);
            BlinkSeconds = Clamp(BlinkSeconds, 0, 3600);
            Columns = Clamp(Columns, 1, 10);
            if (SoundFile == null) SoundFile = "";
            if (string.IsNullOrEmpty(LabelFont)) LabelFont = "Segoe UI";
            LabelFontSize = Clamp(LabelFontSize, 6, 48);
            if (string.IsNullOrEmpty(WarnSound)) WarnSound = "builtin:short";
            if (string.IsNullOrEmpty(FinishSound)) FinishSound = "builtin:beep3";
            if (LicenseCode == null) LicenseCode = "";
            if (LicenseOwner == null) LicenseOwner = "";
            if (ResetAllHotkey == null) ResetAllHotkey = "";
            if (ToggleHotkey == null) ToggleHotkey = "";
            foreach (TimerDef t in Timers)
            {
                if (t.Label == null) t.Label = "";
                if (t.Hotkey == null) t.Hotkey = "";
                if (t.LabelColor == null) t.LabelColor = "";
                if (t.DigitColor == null) t.DigitColor = "";
                if (t.Seconds < 0) t.Seconds = 0;
            }
        }

        public static int Clamp(int v, int min, int max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }

        // ---------- Renk ----------

        public static Color ParseColor(string hex, Color fallback)
        {
            if (string.IsNullOrEmpty(hex)) return fallback;
            try
            {
                Color c = ColorTranslator.FromHtml(hex.Trim());
                return Color.FromArgb(255, c);
            }
            catch
            {
                return fallback;
            }
        }

        public static string ColorToHex(Color c)
        {
            return string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B);
        }

        // ---------- Sure bicimleri ----------

        // "11:00" -> 660 sn, "1:02:03" -> s:d:sn, "1:02:03:04" -> g:s:d:sn, "6" -> 6 dakika
        public static bool TryParseDuration(string s, out int seconds)
        {
            seconds = 0;
            if (s == null) return false;
            s = s.Trim();
            if (s.Length == 0) return false;
            string[] parts = s.Split(':');
            if (parts.Length > 4) return false;
            int[] v = new int[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                if (!int.TryParse(parts[i].Trim(), out v[i]) || v[i] < 0) return false;
            }
            long total;
            if (parts.Length == 1) total = (long)v[0] * 60;
            else if (parts.Length == 2) total = (long)v[0] * 60 + v[1];
            else if (parts.Length == 3) total = (long)v[0] * 3600 + (long)v[1] * 60 + v[2];
            else total = (long)v[0] * 86400 + (long)v[1] * 3600 + (long)v[2] * 60 + v[3];
            if (total <= 0 || total > 99L * 86400) return false;
            seconds = (int)total;
            return true;
        }

        public static string FormatDuration(int sec)
        {
            int d = sec / 86400, h = (sec / 3600) % 24, m = (sec / 60) % 60, s = sec % 60;
            if (d > 0) return string.Format("{0}:{1:00}:{2:00}:{3:00}", d, h, m, s);
            if (h > 0) return string.Format("{0}:{1:00}:{2:00}", h, m, s);
            return string.Format("{0:00}:{1:00}", m, s);
        }
    }
}
