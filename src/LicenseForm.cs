// Countdown v1.1
// © 2026 Ekardis. Tüm hakları saklıdır.
// Bu yazılım Ekardis tarafından yazılmıştır. İzinsiz kopyalanamaz, çoğaltılamaz, dağıtılamaz ve satılamaz.

using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Countdown
{
    // Acilista lisans kontrolu: kayitli kod varsa otomatik dener, yoksa / gecersizse kod ister
    class LicenseForm : Form
    {
        readonly AppConfig cfg;
        readonly TextBox txtCode;
        readonly Button btnLogin, btnExit;
        readonly Label lblStatus;
        bool busy;

        public LicenseResult Result;

        public LicenseForm(AppConfig cfg)
        {
            this.cfg = cfg;
            Text = AppInfo.Title + " - Lisans";
            Font = new Font("Segoe UI", 9.5f);
            AutoScaleMode = AutoScaleMode.Font;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = true;
            TopMost = true;
            ClientSize = new Size(440, 282);
            try { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            Label title = new Label();
            title.Text = AppInfo.Title;
            title.Font = new Font("Segoe UI", 16f, FontStyle.Bold);
            title.Location = new Point(20, 14);
            title.Size = new Size(400, 34);
            Controls.Add(title);

            Label info = new Label();
            info.Text = "Lisans kodunuzu girin:";
            info.Location = new Point(22, 58);
            info.Size = new Size(400, 20);
            Controls.Add(info);

            txtCode = new TextBox();
            txtCode.Location = new Point(22, 82);
            txtCode.Size = new Size(396, 28);
            txtCode.Font = new Font("Consolas", 12f);
            txtCode.Text = cfg.LicenseCode;
            Controls.Add(txtCode);

            lblStatus = new Label();
            lblStatus.Location = new Point(22, 118);
            lblStatus.Size = new Size(396, 62);
            Controls.Add(lblStatus);

            btnLogin = new Button();
            btnLogin.Text = "Giriş";
            btnLogin.Location = new Point(232, 186);
            btnLogin.Size = new Size(90, 30);
            btnLogin.Click += delegate { DoCheck(); };
            Controls.Add(btnLogin);

            btnExit = new Button();
            btnExit.Text = "Çıkış";
            btnExit.Location = new Point(328, 186);
            btnExit.Size = new Size(90, 30);
            btnExit.DialogResult = DialogResult.Cancel;
            Controls.Add(btnExit);

            // Telif bildirimi
            Label sep = new Label();
            sep.BorderStyle = BorderStyle.Fixed3D;
            sep.Location = new Point(0, 228);
            sep.Size = new Size(440, 2);
            Controls.Add(sep);

            Label notice = new Label();
            notice.Text = AppInfo.Notice;
            notice.Font = new Font("Segoe UI", 8f);
            notice.ForeColor = Color.DimGray;
            notice.Location = new Point(22, 236);
            notice.Size = new Size(396, 40);
            Controls.Add(notice);

            AcceptButton = btnLogin;
            CancelButton = btnExit;

            Shown += delegate
            {
                if (!string.IsNullOrEmpty(cfg.LicenseCode)) DoCheck();
                else txtCode.Focus();
            };
        }

        void SetStatus(string text, Color color)
        {
            lblStatus.Text = text;
            lblStatus.ForeColor = color;
        }

        async void DoCheck()
        {
            if (busy) return;
            string code = LicenseManager.NormalizeCode(txtCode.Text);
            if (code.Length == 0)
            {
                SetStatus("Lisans kodu girin.", Color.Firebrick);
                txtCode.Focus();
                return;
            }

            busy = true;
            txtCode.Enabled = false;
            btnLogin.Enabled = false;
            SetStatus("Lisans kontrol ediliyor...", Color.DimGray);

            LicenseResult r = await Task.Run(() => LicenseManager.Check(code));

            busy = false;
            if (IsDisposed) return;

            if (r.Ok)
            {
                cfg.LicenseCode = code;
                cfg.LicenseOwner = r.Owner;
                cfg.LicenseDeadlineTicks = r.DeadlineUtc == DateTime.MaxValue ? 0 : r.DeadlineUtc.Ticks;
                cfg.LicenseLastCheckTicks = DateTime.UtcNow.Ticks;
                cfg.Save();
                Result = r;
                DialogResult = DialogResult.OK;
                return;
            }

            // Internet yoksa: ayni kod daha once dogrulandiysa ve suresi dolmadiysa kisa sure izin ver
            if (r.NetworkError && TryOffline(code))
                return;

            txtCode.Enabled = true;
            btnLogin.Enabled = true;
            SetStatus(r.Message, Color.Firebrick);
            txtCode.Focus();
            txtCode.SelectAll();
        }

        bool TryOffline(string code)
        {
            if (LicenseManager.OfflineGraceDays <= 0) return false;
            if (code != cfg.LicenseCode || cfg.LicenseLastCheckTicks <= 0) return false;
            long now = DateTime.UtcNow.Ticks;
            if (now - cfg.LicenseLastCheckTicks > TimeSpan.FromDays(LicenseManager.OfflineGraceDays).Ticks) return false;
            if (now < cfg.LicenseLastCheckTicks) return false; // saat geri alinmis
            if (cfg.LicenseDeadlineTicks > 0 && now > cfg.LicenseDeadlineTicks) return false;

            LicenseResult r = new LicenseResult();
            r.Ok = true;
            r.Offline = true;
            r.Owner = cfg.LicenseOwner;
            r.DeadlineUtc = cfg.LicenseDeadlineTicks > 0 ? new DateTime(cfg.LicenseDeadlineTicks, DateTimeKind.Utc) : DateTime.MaxValue;
            r.Message = "Çevrimdışı mod";
            Result = r;
            DialogResult = DialogResult.OK;
            return true;
        }
    }
}
