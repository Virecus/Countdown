// Countdown v1.1
// © 2026 Ekardis. Tüm hakları saklıdır.
// Bu yazılım Ekardis tarafından yazılmıştır. İzinsiz kopyalanamaz, çoğaltılamaz, dağıtılamaz ve satılamaz.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Media;
using System.Threading;
using System.Windows.Forms;

namespace Countdown
{
    class OverlayForm : Form
    {
        // Temel olculer (piksel, %100 boyutta). Cizim ScaleTransform ile buyutulur.
        float BW = 230f;           // bir sayacin genisligi: ApplyLayout'ta icerige gore hesaplanir
        const float PAD = 6f;
        const float HEAD_H = 13f;
        const float DIGIT_H = 32f;
        const float GAP = 6f;

        const float DW = 17f;      // rakam genisligi
        const float DT = 3.6f;     // segment kalinligi (normal)
        const float DT_BOLD = 5f;  // segment kalinligi (kalin)
        const float DSP = 3f;      // iki rakam arasi bosluk
        const float COLON_W = 9f;
        const float DAY_GAP = 14f;

        const float BTN_R_BASE = 7f;

        const int HK_RESET_ALL = 1000;
        const int HK_TOGGLE = 1001;

        AppConfig cfg;
        readonly System.Windows.Forms.Timer tick;
        readonly NotifyIcon tray;
        readonly ContextMenuStrip menu;
        ToolStripMenuItem miLock, miToggle;
        readonly Icon appIcon;
        readonly List<int> registered = new List<int>();
        readonly List<string> failedHotkeys = new List<string>();
        // RegisterHotKey ile alinamayan kisayollar klavye kancasindan yakalanir
        readonly Dictionary<Keys, int> hookKeys = new Dictionary<Keys, int>();
        readonly KeyboardHook kbHook = new KeyboardHook();
        DigitFace faceRegular, faceBold;
        Bitmap canvas;

        int hoverIndex = -1;
        int hoverBtn = 0; // 1 = baslat/duraklat, 2 = sifirla
        int tickCount = 0;
        bool userHidden = false;
        bool inSettings = false;

        // Tikla / surukle ayrimi
        bool pressing = false;
        int pressIndex = -1;
        Point pressPoint;
        int lastClickIndex = -1;
        int lastClickMs = 0;

        Font fLabelBold, fLabel;
        readonly LicenseResult lic;
        ToolStripMenuItem miLicense;
        readonly Font fHead = new Font("Segoe UI", 9.5f, FontStyle.Bold, GraphicsUnit.Pixel);
        readonly Font fFoot = new Font("Segoe UI", 10f, FontStyle.Bold, GraphicsUnit.Pixel);

        static readonly Color CBack = Color.FromArgb(18, 18, 20);
        static readonly Color CText = Color.FromArgb(235, 235, 235);
        static readonly Color CHead = Color.FromArgb(185, 185, 185);
        static readonly Color CRed = Color.FromArgb(255, 60, 60);
        static readonly Color CPause = Color.FromArgb(130, 190, 255);

        public OverlayForm(AppConfig config, bool isNew, LicenseResult license)
        {
            cfg = config;
            lic = license;
            if (isNew)
            {
                // Ilk acilista ekran olcegine gore boyut ayarla
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                {
                    cfg.Scale = AppConfig.Clamp((int)Math.Round(g.DpiX / 96f * 100f), 50, 300);
                }
            }
            RestoreRuntimeState();

            Text = AppInfo.Title;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = CBack;
            kbHook.KeyPressed += OnHookKey;

            appIcon = MakeIcon();
            Icon = appIcon;

            menu = BuildMenu();
            ContextMenuStrip = menu;

            tray = new NotifyIcon();
            tray.Icon = appIcon;
            tray.Text = TrayText();
            tray.ContextMenuStrip = menu;
            tray.Visible = true;
            tray.MouseDoubleClick += delegate { ToggleVisible(); };
            if (lic.Offline)
                tray.ShowBalloonTip(5000, "Countdown", "Lisans sunucusuna ulaşılamadı, çevrimdışı modda açıldı.", ToolTipIcon.Info);

            ApplyLayout();
            PlaceWindow();

            tick = new System.Windows.Forms.Timer();
            tick.Interval = 100;
            tick.Tick += OnTick;
            tick.Start();
        }

        // ---------- Pencere ozellikleri ----------

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                // Gorev cubugunda gorunmesin, tiklayinca oyundan odagi calmasin
                // WS_EX_LAYERED: arka plan, etiket ve rakamlar ayri ayri saydam olabilsin (UpdateLayeredWindow)
                cp.ExStyle |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | Native.WS_EX_TOPMOST | Native.WS_EX_LAYERED;
                return cp;
            }
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            RegisterAllHotkeys();
            Redraw();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible) Redraw();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_HOTKEY)
            {
                OnHotkey(m.WParam.ToInt32());
                return;
            }
            if (m.Msg == Native.WM_EXITSIZEMOVE)
            {
                cfg.X = Left;
                cfg.Y = Top;
                cfg.HasPosition = true;
                cfg.Save();
            }
            base.WndProc(ref m);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            UnregisterAllHotkeys();
            kbHook.Dispose();
            cfg.X = Left;
            cfg.Y = Top;
            cfg.HasPosition = true;
            cfg.Save();
            tray.Visible = false;
            tray.Dispose();
            base.OnFormClosing(e);
        }

        // ---------- Yerlesim ----------

        float S
        {
            get { return cfg.Scale / 100f; }
        }

        float LabelH
        {
            get { return Math.Max(18f, cfg.LabelFontSize * 1.55f); }
        }

        float BtnR
        {
            get { return BTN_R_BASE * cfg.ButtonScale / 100f; }
        }

        float FootH
        {
            get { return Math.Max(16f, BtnR * 2f + 4f); }
        }

        float BlockH
        {
            get { return LabelH + HEAD_H + DIGIT_H + FootH + GAP; }
        }

        int Cols
        {
            get { return Math.Max(1, Math.Min(cfg.Columns, Math.Max(1, cfg.Timers.Count))); }
        }

        int Rows
        {
            get { return Math.Max(1, (cfg.Timers.Count + Cols - 1) / Cols); }
        }

        void ApplyLayout()
        {
            if (faceRegular != null) faceRegular.Dispose();
            if (faceBold != null) faceBold.Dispose();
            faceRegular = DigitFace.Create(cfg.DigitFont, false);
            faceBold = DigitFace.Create(cfg.DigitFont, true);
            if (fLabel != null) fLabel.Dispose();
            if (fLabelBold != null) fLabelBold.Dispose();
            fLabel = SafeFont(cfg.LabelFont, cfg.LabelFontSize, FontStyle.Regular);
            fLabelBold = SafeFont(cfg.LabelFont, cfg.LabelFontSize, FontStyle.Bold);
            BW = ComputeBlockWidth();
            int w = (int)Math.Ceiling(BW * Cols * S);
            int h = (int)Math.Ceiling((PAD * 2 + BlockH * Rows - GAP) * S);
            if (cfg.Timers.Count == 0) h = (int)Math.Ceiling(60 * S);
            Size = new Size(w, h);
            if (miLock != null) miLock.Checked = cfg.Locked;
            Redraw();
        }

        // Rakamlarin toplam genisligi (GUN / SAAT gizliyse daralir)
        float DigitsWidth()
        {
            float pairW = DW * 2 + DSP;
            float total = pairW * 2 + COLON_W;
            if (cfg.ShowHours) total += pairW + COLON_W;
            if (cfg.ShowDays) total += pairW + DAY_GAP;
            return total;
        }

        // Sayac genisligi: rakamlar, en uzun etiket ve alt satir (dugmeler + bitis saati) sigacak kadar
        float ComputeBlockWidth()
        {
            float w = DigitsWidth() + 36f;

            // Alt satir: "Bitis 17:03:48" yazisi; fare ustundeyken yerine ortada dugmeler cikar
            w = Math.Max(w, 82f + 16f);
            w = Math.Max(w, BtnR * 4f + 5f + 16f);

            // En uzun etiket
            if (fLabelBold != null)
            {
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                {
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    foreach (TimerDef t in cfg.Timers)
                    {
                        if (string.IsNullOrEmpty(t.Label)) continue;
                        SizeF sz = g.MeasureString(t.Label, t.LabelBold ? fLabelBold : fLabel);
                        w = Math.Max(w, sz.Width + 16f);
                    }
                }
            }
            if (cfg.Timers.Count == 0) w = Math.Max(w, 150f);
            return (float)Math.Ceiling(w);
        }

        // Bazi yazi tipleri kalin/normal stili desteklemez: once istenen stil, sonra diger stil, en son Segoe UI
        static Font SafeFont(string family, float size, FontStyle style)
        {
            try { return new Font(family, size, style, GraphicsUnit.Pixel); } catch { }
            FontStyle other = style == FontStyle.Bold ? FontStyle.Regular : FontStyle.Bold;
            try { return new Font(family, size, other, GraphicsUnit.Pixel); } catch { }
            return new Font("Segoe UI", size, style, GraphicsUnit.Pixel);
        }

        void PlaceWindow()
        {
            Rectangle r = new Rectangle(cfg.X, cfg.Y, Width, Height);
            bool onScreen = false;
            foreach (Screen sc in Screen.AllScreens)
            {
                Rectangle inter = Rectangle.Intersect(sc.WorkingArea, r);
                if (inter.Width >= 40 && inter.Height >= 40) { onScreen = true; break; }
            }
            if (cfg.HasPosition && onScreen)
            {
                Location = new Point(cfg.X, cfg.Y);
            }
            else
            {
                Rectangle wa = Screen.PrimaryScreen.WorkingArea;
                Location = new Point(Math.Max(wa.Left, wa.Right - Width - (int)(320 * S)), wa.Top + 60);
            }
        }

        RectangleF BlockRect(int i)
        {
            int col = i % Cols, row = i / Cols;
            float bh = BlockH;
            return new RectangleF(col * BW, PAD + row * bh, BW, bh - GAP);
        }

        // ---------- Sayac mantigi ----------

        void RestoreRuntimeState()
        {
            long now = DateTime.UtcNow.Ticks;
            foreach (TimerDef t in cfg.Timers)
            {
                if (t.St == TState.Running && t.EndUtcTicks <= now)
                {
                    t.St = TState.Finished;
                    t.Warned = true;
                }
                else if (t.St == TState.Running)
                {
                    t.Warned = RemainingSec(t, now) <= cfg.WarnSeconds;
                }
            }
        }

        static long RemainingMs(TimerDef t, long nowTicks)
        {
            switch (t.St)
            {
                case TState.Running:
                    return Math.Max(0, (t.EndUtcTicks - nowTicks) / TimeSpan.TicksPerMillisecond);
                case TState.Paused:
                    return Math.Max(0, t.RemainingMs);
                case TState.Finished:
                    return 0;
                default:
                    return (long)t.Seconds * 1000;
            }
        }

        static int RemainingSec(TimerDef t, long nowTicks)
        {
            return (int)((RemainingMs(t, nowTicks) + 999) / 1000);
        }

        void Restart(int i)
        {
            if (i < 0 || i >= cfg.Timers.Count) return;
            TimerDef t = cfg.Timers[i];
            if (t.Seconds <= 0) return;
            t.St = TState.Running;
            t.EndUtcTicks = DateTime.UtcNow.Ticks + (long)t.Seconds * TimeSpan.TicksPerSecond;
            t.Warned = t.Seconds <= cfg.WarnSeconds;
            cfg.Save();
            Redraw();
        }

        void PlayPause(int i)
        {
            if (i < 0 || i >= cfg.Timers.Count) return;
            TimerDef t = cfg.Timers[i];
            long now = DateTime.UtcNow.Ticks;
            switch (t.St)
            {
                case TState.Running:
                    t.RemainingMs = Math.Max(0, (t.EndUtcTicks - now) / TimeSpan.TicksPerMillisecond);
                    t.St = TState.Paused;
                    break;
                case TState.Paused:
                    t.EndUtcTicks = now + t.RemainingMs * TimeSpan.TicksPerMillisecond;
                    t.St = TState.Running;
                    break;
                default:
                    Restart(i);
                    return;
            }
            cfg.Save();
            Redraw();
        }

        void ResetTimer(int i)
        {
            if (i < 0 || i >= cfg.Timers.Count) return;
            cfg.Timers[i].St = TState.Idle;
            cfg.Timers[i].Warned = false;
            cfg.Save();
            Redraw();
        }

        void ResetAll()
        {
            foreach (TimerDef t in cfg.Timers)
            {
                t.St = TState.Idle;
                t.Warned = false;
            }
            cfg.Save();
            Redraw();
        }

        void OnTick(object sender, EventArgs e)
        {
            long now = DateTime.UtcNow.Ticks;
            bool changed = false;
            foreach (TimerDef t in cfg.Timers)
            {
                if (t.St != TState.Running) continue;
                if (now >= t.EndUtcTicks)
                {
                    t.St = TState.Finished;
                    changed = true;
                    PlayAlert(true);
                }
                else if (!t.Warned && cfg.WarnSeconds > 0 && RemainingSec(t, now) <= cfg.WarnSeconds)
                {
                    t.Warned = true;
                    PlayAlert(false);
                }
            }
            if (changed) cfg.Save();

            // Oyun one gecse bile en ustte kalmayi tazele (~2 sn'de bir)
            tickCount++;
            if (tickCount % 600 == 0) CheckLicenseExpiry(); // dakikada bir
            if (tickCount % 20 == 0 && Visible && !inSettings)
            {
                Native.SetWindowPos(Handle, Native.HWND_TOPMOST, 0, 0, 0, 0,
                    Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
            }

            Redraw();
        }

        void PlayAlert(bool final)
        {
            if (!cfg.Sound) return;
            Sounds.Play(final ? cfg.FinishSound : cfg.WarnSound);
        }

        // ---------- Kisayollar ----------

        // Iki katmanli yontem:
        //  1) RegisterHotKey (Windows'un normal kisayol sistemi)
        //  2) Baska program ayni tusu aldiysa (Discord, NVIDIA, klavye yazilimi vb.) dusuk seviye
        //     klavye kancasi ile yakalanir; tus engellenmez, diger programa da gider.
        void RegisterAllHotkeys()
        {
            UnregisterAllHotkeys();
            failedHotkeys.Clear();
            if (!IsHandleCreated) return;
            for (int i = 0; i < cfg.Timers.Count; i++)
                TryRegister(i + 1, cfg.Timers[i].Hotkey, cfg.Timers[i].Label);
            TryRegister(HK_RESET_ALL, cfg.ResetAllHotkey, "Tümünü sıfırla");
            TryRegister(HK_TOGGLE, cfg.ToggleHotkey, "Göster/Gizle");

            if (hookKeys.Count > 0 && !kbHook.Install())
            {
                if (tray != null)
                {
                    tray.ShowBalloonTip(6000, "Bazı kısayollar çalışmayacak",
                        "Başka bir program kullanıyor ve klavye dinleme başlatılamadı:\n" + string.Join(", ", failedHotkeys.ToArray()) +
                        "\nAyarlardan farklı bir tuş seçin.", ToolTipIcon.Warning);
                }
            }
        }

        void TryRegister(int id, string text, string name)
        {
            Keys k;
            if (!Hotkeys.TryParse(text, out k)) return;
            uint mods, vk;
            if (!Hotkeys.ToNative(k, out mods, out vk)) return;
            if (Native.RegisterHotKey(Handle, id, mods, vk))
            {
                registered.Add(id);
            }
            else
            {
                hookKeys[k] = id;
                failedHotkeys.Add(Hotkeys.Format(k) + " (" + name + ")");
            }
        }

        void UnregisterAllHotkeys()
        {
            if (IsHandleCreated)
            {
                foreach (int id in registered) Native.UnregisterHotKey(Handle, id);
            }
            registered.Clear();
            hookKeys.Clear();
            kbHook.Uninstall();
        }

        // Kanca is parcaciginda cagrilir: hemen birak, isi arayuze postala
        void OnHookKey(Keys k)
        {
            int id;
            if (!hookKeys.TryGetValue(k, out id)) return;
            if (IsHandleCreated && !IsDisposed)
                BeginInvoke(new Action<int>(OnHotkey), id);
        }

        void OnHotkey(int id)
        {
            if (id == HK_RESET_ALL) { ResetAll(); return; }
            if (id == HK_TOGGLE) { ToggleVisible(); return; }
            Restart(id - 1);
        }

        // ---------- Menu ----------

        ContextMenuStrip BuildMenu()
        {
            ContextMenuStrip m = new ContextMenuStrip();
            ToolStripMenuItem miAbout = new ToolStripMenuItem(AppInfo.Title + "  ·  © " + AppInfo.Author);
            miAbout.Enabled = false;
            m.Items.Add(miAbout);
            miLicense = new ToolStripMenuItem(LicenseText());
            miLicense.Enabled = false;
            m.Items.Add(miLicense);
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add("Ayarlar...", null, delegate { OpenSettings(); });
            m.Items.Add("Tümünü sıfırla", null, delegate { ResetAll(); });
            miLock = new ToolStripMenuItem("Konumu kilitle", null, delegate
            {
                cfg.Locked = !cfg.Locked;
                miLock.Checked = cfg.Locked;
                cfg.Save();
            });
            m.Items.Add(miLock);
            miToggle = new ToolStripMenuItem("Gizle", null, delegate { ToggleVisible(); });
            m.Items.Add(miToggle);
            m.Items.Add(new ToolStripSeparator());
            if (!Native.IsElevated())
            {
                // Oyun yonetici olarak calisiyorsa, kisayollarin oyun icinde de calismasi icin gerekebilir
                m.Items.Add("Yönetici olarak yeniden başlat", null, delegate { RestartAsAdmin(); });
            }
            m.Items.Add("Lisans çıkışı...", null, delegate { LicenseLogout(); });
            m.Items.Add("Çıkış", null, delegate { Close(); });
            return m;
        }

        // ---------- Lisans ----------

        string LicenseText()
        {
            if (lic.DeadlineUtc == DateTime.MaxValue) return "Lisans: süresiz" + (lic.Owner.Length > 0 ? " · " + lic.Owner : "");
            return "Lisans: " + lic.DeadlineUtc.ToLocalTime().ToString("dd.MM.yyyy") + " tarihine kadar (" + lic.DaysLeft + " gün)" +
                   (lic.Owner.Length > 0 ? " · " + lic.Owner : "");
        }

        string TrayText()
        {
            string s = lic.DeadlineUtc == DateTime.MaxValue
                ? AppInfo.Title
                : AppInfo.Title + " · lisans " + lic.DeadlineUtc.ToLocalTime().ToString("dd.MM.yyyy");
            return s.Length > 63 ? s.Substring(0, 63) : s;
        }

        void CheckLicenseExpiry()
        {
            if (miLicense != null) miLicense.Text = LicenseText();
            if (!lic.Expired) return;
            tick.Stop();
            tray.ShowBalloonTip(10000, "Countdown", "Lisans süreniz doldu. Program kapanıyor.", ToolTipIcon.Warning);
            MessageBox.Show("Lisans süreniz doldu (" + lic.DeadlineUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm") + ").\nProgram kapanacak.",
                "Countdown", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            Close();
        }

        void LicenseLogout()
        {
            if (MessageBox.Show("Kayıtlı lisans kodu silinecek ve program kapanacak.\nBir sonraki açılışta yeniden kod istenecek. Devam edilsin mi?",
                    "Countdown", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            cfg.LicenseCode = "";
            cfg.LicenseOwner = "";
            cfg.LicenseDeadlineTicks = 0;
            cfg.LicenseLastCheckTicks = 0;
            cfg.Save();
            Close();
        }

        void RestartAsAdmin()
        {
            if (Program.StartAgain(true)) Close();
        }

        void ToggleVisible()
        {
            userHidden = !userHidden;
            if (userHidden) Hide(); else Show();
            miToggle.Text = userHidden ? "Göster" : "Gizle";
        }

        void OpenSettings()
        {
            if (inSettings) return;
            inSettings = true;
            // Ayar ekraninda tus yakalayabilmek icin kisayollari gecici birak
            UnregisterAllHotkeys();
            try
            {
                using (SettingsForm f = new SettingsForm(cfg))
                {
                    if (f.ShowDialog() == DialogResult.OK)
                    {
                        f.ApplyTo(cfg);
                        cfg.Normalize();
                        cfg.Save();
                        ApplyLayout();
                        EnsureOnScreen();
                    }
                }
            }
            finally
            {
                inSettings = false;
                RegisterAllHotkeys();
                Redraw();
            }
        }

        void EnsureOnScreen()
        {
            Rectangle wa = Screen.FromControl(this).WorkingArea;
            int x = Math.Max(wa.Left, Math.Min(Left, wa.Right - Width));
            int y = Math.Max(wa.Top, Math.Min(Top, wa.Bottom - Height));
            Location = new Point(x, y);
            cfg.X = x; cfg.Y = y; cfg.HasPosition = true;
            cfg.Save();
        }

        // ---------- Fare ----------

        PointF ToBase(Point p)
        {
            return new PointF(p.X / S, p.Y / S);
        }

        int HitBlock(PointF p)
        {
            for (int i = 0; i < cfg.Timers.Count; i++)
            {
                if (BlockRect(i).Contains(p)) return i;
            }
            return -1;
        }

        PointF BtnCenter(RectangleF r, int btn)
        {
            float rr = BtnR;
            float cy = r.Top + LabelH + HEAD_H + DIGIT_H + FootH / 2f + 1f;
            float left = r.Left + r.Width / 2f - (rr * 4f + 5f) / 2f; // iki dugme alt satirin ortasinda
            float cx = left + rr + (btn == 2 ? rr * 2f + 5f : 0f);
            return new PointF(cx, cy);
        }

        int HitButton(int i, PointF p)
        {
            if (i < 0) return 0;
            RectangleF r = BlockRect(i);
            float rr = BtnR + 2f;
            for (int b = 1; b <= 2; b++)
            {
                PointF c = BtnCenter(r, b);
                float dx = p.X - c.X, dy = p.Y - c.Y;
                if (dx * dx + dy * dy <= rr * rr) return b;
            }
            return 0;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            // Basili tutup yeterince oynatilirsa pencereyi surukle
            if (pressing && (e.Button & MouseButtons.Left) != 0)
            {
                Size ds = SystemInformation.DragSize;
                if (Math.Abs(e.X - pressPoint.X) > ds.Width || Math.Abs(e.Y - pressPoint.Y) > ds.Height)
                {
                    pressing = false;
                    if (!cfg.Locked)
                    {
                        Native.ReleaseCapture();
                        Native.SendMessage(Handle, Native.WM_NCLBUTTONDOWN, new IntPtr(Native.HTCAPTION), IntPtr.Zero);
                    }
                    return;
                }
            }

            PointF p = ToBase(e.Location);
            int hi = HitBlock(p);
            int hb = HitButton(hi, p);
            if (hi != hoverIndex || hb != hoverBtn)
            {
                hoverIndex = hi;
                hoverBtn = hb;
                Cursor = (hb != 0 || (hi >= 0 && cfg.ClickToStart)) ? Cursors.Hand : Cursors.Default;
                Redraw();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hoverIndex = -1;
            hoverBtn = 0;
            Redraw();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            PointF p = ToBase(e.Location);
            int hi = HitBlock(p);
            int hb = HitButton(hi, p);
            if (hb == 1) { PlayPause(hi); return; }
            if (hb == 2) { ResetTimer(hi); return; }
            pressing = true;
            pressIndex = hi;
            pressPoint = e.Location;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left || !pressing) return;
            pressing = false;
            int hi = HitBlock(ToBase(e.Location));
            if (hi < 0 || hi != pressIndex) return;

            if (cfg.ClickToStart)
            {
                Restart(hi);
                return;
            }
            // Tek tikla baslat kapaliyken: cift tiklama yeniden baslatir
            int nowMs = Environment.TickCount;
            if (hi == lastClickIndex && unchecked(nowMs - lastClickMs) <= SystemInformation.DoubleClickTime)
            {
                lastClickIndex = -1;
                Restart(hi);
                return;
            }
            lastClickIndex = hi;
            lastClickMs = nowMs;
        }

        // ---------- Cizim ----------

        // Katmanli pencere WM_PAINT kullanmaz: icerik bir bitmap'e cizilip UpdateLayeredWindow ile verilir.
        // Bitmap'in her pikselinin kendi saydamligi oldugu icin arka plan, etiket ve rakamlar ayri ayri saydam olabilir.
        void Redraw()
        {
            if (!IsHandleCreated || IsDisposed || !Visible) return;
            int w = Math.Max(1, Width), h = Math.Max(1, Height);
            if (canvas == null || canvas.Width != w || canvas.Height != h)
            {
                if (canvas != null) canvas.Dispose();
                canvas = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            }
            using (Graphics g = Graphics.FromImage(canvas))
            {
                g.Clear(Color.Transparent);
                // Arka plan tamamen saydam olsa bile (alfa 1) fare tiklamalari pencereye gelsin
                int bgA = Math.Max(1, cfg.BgOpacity * 255 / 100);
                using (Brush bg = new SolidBrush(Color.FromArgb(bgA, CBack)))
                    g.FillRectangle(bg, 0, 0, w, h);
                PaintContent(g);
            }
            PushToWindow(canvas);
        }

        void PushToWindow(Bitmap bmp)
        {
            IntPtr screenDc = Native.GetDC(IntPtr.Zero);
            IntPtr memDc = Native.CreateCompatibleDC(screenDc);
            IntPtr hBmp = IntPtr.Zero, oldBmp = IntPtr.Zero;
            try
            {
                hBmp = bmp.GetHbitmap(Color.FromArgb(0));
                oldBmp = Native.SelectObject(memDc, hBmp);
                Native.SIZE size = new Native.SIZE();
                size.CX = bmp.Width;
                size.CY = bmp.Height;
                Native.POINT src = new Native.POINT();
                Native.BLENDFUNCTION blend = new Native.BLENDFUNCTION();
                blend.BlendOp = Native.AC_SRC_OVER;
                blend.SourceConstantAlpha = 255;
                blend.AlphaFormat = Native.AC_SRC_ALPHA;
                Native.UpdateLayeredWindow(Handle, screenDc, IntPtr.Zero, ref size, memDc, ref src, 0, ref blend, Native.ULW_ALPHA);
            }
            finally
            {
                if (oldBmp != IntPtr.Zero) Native.SelectObject(memDc, oldBmp);
                if (hBmp != IntPtr.Zero) Native.DeleteObject(hBmp);
                Native.DeleteDC(memDc);
                Native.ReleaseDC(IntPtr.Zero, screenDc);
            }
        }

        static Color Fade(Color c, int percent)
        {
            return Color.FromArgb(c.A * percent / 100, c);
        }

        void PaintContent(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; // saydam zeminde ClearType kullanilamaz
            g.ScaleTransform(S, S);

            if (cfg.Timers.Count == 0)
            {
                using (Brush b = new SolidBrush(Fade(CHead, cfg.LabelOpacity)))
                using (StringFormat sf = Centered())
                    g.DrawString("Sağ tık → Ayarlar\nile sayaç ekleyin", fFoot, b, new RectangleF(0, 0, BW, 60), sf);
                return;
            }

            long now = DateTime.UtcNow.Ticks;
            for (int i = 0; i < cfg.Timers.Count; i++)
                DrawBlock(g, i, now);
        }

        static StringFormat Centered()
        {
            StringFormat sf = new StringFormat();
            sf.Alignment = StringAlignment.Center;
            sf.LineAlignment = StringAlignment.Center;
            sf.Trimming = StringTrimming.EllipsisCharacter;
            sf.FormatFlags = StringFormatFlags.NoWrap;
            return sf;
        }

        void DrawBlock(Graphics g, int i, long now)
        {
            TimerDef t = cfg.Timers[i];
            RectangleF r = BlockRect(i);
            long remMs = RemainingMs(t, now);
            int remain = (int)((remMs + 999) / 1000);
            bool blinkPhaseOff = (Environment.TickCount & 0x7FFFFFFF) / 250 % 2 == 1;

            Color baseDigit = AppConfig.ParseColor(t.DigitColor, CText);
            Color baseLabel = AppConfig.ParseColor(t.LabelColor, CText);
            Color dc = baseDigit;
            Color lc = baseLabel;
            bool dim = false;

            if (t.St == TState.Finished)
            {
                // Bitisten sonraki ilk 30 sn yanip soner (yanip sonme ayari aciksa)
                bool recent = (now - t.EndUtcTicks) < 30 * TimeSpan.TicksPerSecond;
                dc = CRed;
                lc = CRed;
                dim = cfg.BlinkSeconds > 0 && recent && blinkPhaseOff;
            }
            else if (t.St == TState.Running)
            {
                if (cfg.RedSeconds > 0 && remain <= cfg.RedSeconds)
                {
                    dc = CRed;
                    lc = CRed;
                }
                if (cfg.BlinkSeconds > 0 && remain <= cfg.BlinkSeconds)
                    dim = blinkPhaseOff;
            }
            else if (t.St == TState.Paused)
            {
                dc = CPause;
            }
            lc = Fade(lc, cfg.LabelOpacity);
            dc = Fade(dc, cfg.DigitOpacity);
            if (dim) dc = Color.FromArgb(dc.A * 45 / 255, dc);
            Color headCol = Fade(CHead, cfg.LabelOpacity);

            if (hoverIndex == i)
            {
                using (Brush hb = new SolidBrush(Color.FromArgb(28, 255, 255, 255)))
                    g.FillRectangle(hb, r.Left + 3, r.Top - 2, r.Width - 6, r.Height + 2);
            }

            using (StringFormat sf = Centered())
            {
                // Etiket
                using (Brush b = new SolidBrush(lc))
                    g.DrawString(t.Label, t.LabelBold ? fLabelBold : fLabel, b,
                        new RectangleF(r.Left + 4, r.Top, r.Width - 8, LabelH), sf);

                // Gosterilecek alanlar
                int rest = remain;
                int days = 0, hours = 0;
                if (cfg.ShowDays) { days = rest / 86400; rest -= days * 86400; }
                if (cfg.ShowHours) { hours = rest / 3600; rest -= hours * 3600; }
                int mins = rest / 60;
                int secs = rest % 60;

                float pairW = DW * 2 + DSP;
                float total = DigitsWidth();
                float x = r.Left + (r.Width - total) / 2f;
                float yHead = r.Top + LabelH;
                float yDig = yHead + HEAD_H + 1;
                float dh = DIGIT_H - 4;
                float dt = t.DigitBold ? DT_BOLD : DT;
                DigitFace face = t.DigitBold ? faceBold : faceRegular; // null = 7 segment

                using (Brush on = new SolidBrush(dc))
                using (Brush off = new SolidBrush(Color.FromArgb(22 * cfg.DigitOpacity / 100, 255, 255, 255)))
                using (Brush hb = new SolidBrush(headCol))
                {
                    if (cfg.ShowDays)
                    {
                        DrawHead(g, hb, sf, "GÜN", x, pairW, yHead);
                        DrawPair(g, face, on, off, x, yDig, dh, dt, days);
                        x += pairW + DAY_GAP;
                    }
                    if (cfg.ShowHours)
                    {
                        DrawHead(g, hb, sf, "SAAT", x, pairW, yHead);
                        DrawPair(g, face, on, off, x, yDig, dh, dt, hours);
                        x += pairW;
                        DrawColon(g, face, on, x, yDig, dh, dt);
                        x += COLON_W;
                    }
                    DrawHead(g, hb, sf, "DAK", x, pairW, yHead);
                    DrawPair(g, face, on, off, x, yDig, dh, dt, mins);
                    x += pairW;
                    DrawColon(g, face, on, x, yDig, dh, dt);
                    x += COLON_W;
                    DrawHead(g, hb, sf, "SAN", x, pairW, yHead);
                    DrawPair(g, face, on, off, x, yDig, dh, dt, secs);
                }

                // Alt satir: bitis saati
                string foot = "";
                if (t.St == TState.Running)
                    foot = "Bitiş " + new DateTime(t.EndUtcTicks, DateTimeKind.Utc).ToLocalTime().ToString("HH:mm:ss");
                else if (t.St == TState.Paused)
                    foot = "Duraklatıldı";
                else if (t.St == TState.Finished)
                    foot = "Bitti " + new DateTime(t.EndUtcTicks, DateTimeKind.Utc).ToLocalTime().ToString("HH:mm:ss");

                float yFoot = r.Top + LabelH + HEAD_H + DIGIT_H;
                if (foot.Length > 0 && hoverIndex != i) // fare ustundeyken yerine dugmeler cizilir
                {
                    using (Brush b = new SolidBrush(t.St == TState.Finished ? Fade(CRed, cfg.LabelOpacity) : headCol))
                        g.DrawString(foot, fFoot, b, new RectangleF(r.Left + 4, yFoot, r.Width - 8, FootH), sf);
                }
            }

            if (hoverIndex == i) DrawButtons(g, r, t);
        }

        void DrawHead(Graphics g, Brush b, StringFormat sf, string text, float x, float w, float y)
        {
            g.DrawString(text, fHead, b, new RectangleF(x - 6, y, w + 12, HEAD_H), sf);
        }

        static void DrawPair(Graphics g, DigitFace face, Brush on, Brush off, float x, float y, float h, float t, int value)
        {
            value = Math.Max(0, Math.Min(99, value));
            if (face == null)
            {
                SevenSeg.DrawDigit(g, on, off, x, y, DW, h, t, value / 10);
                SevenSeg.DrawDigit(g, on, off, x + DW + DSP, y, DW, h, t, value % 10);
                return;
            }
            float sc = face.ScaleFor(DW, h);
            face.Draw(g, on, value / 10, x, y, DW, h, sc);
            face.Draw(g, on, value % 10, x + DW + DSP, y, DW, h, sc);
        }

        static void DrawColon(Graphics g, DigitFace face, Brush on, float x, float y, float h, float t)
        {
            if (face == null)
            {
                SevenSeg.DrawColon(g, on, x, y, COLON_W, h, t);
                return;
            }
            face.Draw(g, on, 10, x, y, COLON_W, h, face.ScaleFor(DW, h));
        }

        void DrawButtons(Graphics g, RectangleF r, TimerDef t)
        {
            float k = BtnR / BTN_R_BASE; // dugme ici simgeler de oranla buyusun
            float R = BTN_R_BASE;

            // Baslat / duraklat
            PointF c1 = BtnCenter(r, 1);
            GraphicsState st = g.Save();
            g.TranslateTransform(c1.X, c1.Y);
            g.ScaleTransform(k, k);
            Color c1col = hoverBtn == 1 ? Color.FromArgb(60, 230, 140) : Color.FromArgb(30, 190, 110);
            using (Brush b = new SolidBrush(c1col))
                g.FillEllipse(b, -R, -R, R * 2, R * 2);
            using (Brush w = new SolidBrush(Color.White))
            {
                if (t.St == TState.Running)
                {
                    g.FillRectangle(w, -3.2f, -3.5f, 2.2f, 7f);
                    g.FillRectangle(w, 1.0f, -3.5f, 2.2f, 7f);
                }
                else
                {
                    PointF[] tri = { new PointF(-2.2f, -4f), new PointF(-2.2f, 4f), new PointF(4f, 0f) };
                    g.FillPolygon(w, tri);
                }
            }
            g.Restore(st);

            // Sifirla
            PointF c2 = BtnCenter(r, 2);
            st = g.Save();
            g.TranslateTransform(c2.X, c2.Y);
            g.ScaleTransform(k, k);
            Color c2col = hoverBtn == 2 ? Color.FromArgb(150, 170, 190) : Color.FromArgb(105, 120, 135);
            using (Brush b = new SolidBrush(c2col))
                g.FillEllipse(b, -R, -R, R * 2, R * 2);
            using (Pen p = new Pen(Color.White, 1.6f))
            {
                g.DrawArc(p, -3.6f, -3.6f, 7.2f, 7.2f, -60, 290);
                PointF[] head = { new PointF(1.2f, -5.6f), new PointF(4.6f, -3.4f), new PointF(1.0f, -1.6f) };
                using (Brush w = new SolidBrush(Color.White)) g.FillPolygon(w, head);
            }
            g.Restore(st);
        }

        // ---------- Simge ----------

        static Icon MakeIcon()
        {
            try
            {
                Icon exeIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (exeIcon != null && exeIcon.Width > 0) return exeIcon;
            }
            catch { }
            using (Bitmap bmp = new Bitmap(32, 32))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);
                    using (Brush b = new SolidBrush(Color.FromArgb(30, 30, 34))) g.FillEllipse(b, 2, 4, 28, 27);
                    using (Pen p = new Pen(Color.FromArgb(255, 176, 40), 3f)) g.DrawEllipse(p, 3, 5, 26, 25);
                    using (Pen p = new Pen(Color.White, 2.5f))
                    {
                        g.DrawLine(p, 16, 18, 16, 10);
                        g.DrawLine(p, 16, 18, 22, 21);
                    }
                }
                IntPtr h = bmp.GetHicon();
                Icon tmp = Icon.FromHandle(h);
                Icon copy = (Icon)tmp.Clone();
                Native.DestroyIcon(h);
                return copy;
            }
        }
    }
}
