// Countdown v1.0
// © 2026 Ekardis. Tüm hakları saklıdır.
// Bu yazılım Ekardis tarafından yazılmıştır. İzinsiz kopyalanamaz, çoğaltılamaz, dağıtılamaz ve satılamaz.

using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Countdown
{
    class UpdateInfo
    {
        public bool Ok;            // kontrol tamamlandi
        public bool HasUpdate;
        public string Tag = "";    // ornek: v1.1
        public Version Latest;
        public string DownloadUrl = "";
        public string Message = "";
    }

    // GitHub Releases uzerinden guncelleme.
    // API yerine github.com/.../releases/latest yonlendirmesi kullanilir: saatlik istek siniri yoktur
    // (internet kafe gibi ayni IP'yi paylasan bilgisayarlarda onemli).
    static class Updater
    {
        public static string LatestUrl
        {
            get { return "https://github.com/" + AppInfo.UpdateRepo + "/releases/latest"; }
        }

        public static Version Current
        {
            get { return ParseVersion(AppInfo.Version); }
        }

        // "v1.2", "1.2.3", "V1.2-beta" -> Version (eksik kisimlar 0)
        public static Version ParseVersion(string s)
        {
            if (s == null) return null;
            s = s.Trim();
            if (s.StartsWith("v") || s.StartsWith("V")) s = s.Substring(1);
            int cut = s.IndexOfAny(new char[] { '-', '+', ' ' });
            if (cut >= 0) s = s.Substring(0, cut);
            string[] parts = s.Split('.');
            int[] n = new int[4];
            if (parts.Length == 0 || parts.Length > 4) return null;
            for (int i = 0; i < parts.Length; i++)
            {
                if (!int.TryParse(parts[i], out n[i]) || n[i] < 0) return null;
            }
            return new Version(n[0], n[1], n[2], n[3]);
        }

        // Ag islemi yapar: arayuz is parcaciginda cagirmayin
        public static UpdateInfo Check()
        {
            UpdateInfo r = new UpdateInfo();
            HttpWebResponse resp = null;
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(LatestUrl);
                req.AllowAutoRedirect = false;
                req.Method = "GET";
                req.UserAgent = "Countdown-Updater";
                req.Timeout = 15000;
                req.ReadWriteTimeout = 15000;
                req.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
                try
                {
                    resp = (HttpWebResponse)req.GetResponse();
                }
                catch (WebException wex)
                {
                    resp = wex.Response as HttpWebResponse;
                    if (resp == null) throw;
                }

                int code = (int)resp.StatusCode;
                if (code == 404)
                {
                    // Depo henuz yok / hic surum yayinlanmamis: guncelleme yok sayilir
                    r.Ok = true;
                    r.Message = "Yayınlanmış sürüm yok.";
                    return r;
                }
                if (code < 300 || code >= 400)
                {
                    r.Message = "Güncelleme sunucusu beklenmeyen yanıt verdi (HTTP " + code + ").";
                    return r;
                }

                string loc = resp.Headers["Location"] ?? "";
                int ti = loc.IndexOf("/releases/tag/", StringComparison.OrdinalIgnoreCase);
                if (ti < 0)
                {
                    // Surum yoksa GitHub /releases sayfasina yonlendirir
                    r.Ok = true;
                    r.Message = "Yayınlanmış sürüm yok.";
                    return r;
                }
                string tag = Uri.UnescapeDataString(loc.Substring(ti + "/releases/tag/".Length).Trim('/'));
                Version latest = ParseVersion(tag);
                if (latest == null)
                {
                    r.Message = "Sürüm etiketi okunamadı: " + tag + "\n(Etiket v1.1 biçiminde olmalı.)";
                    return r;
                }

                r.Ok = true;
                r.Tag = tag;
                r.Latest = latest;
                r.HasUpdate = latest > Current;
                r.DownloadUrl = "https://github.com/" + AppInfo.UpdateRepo + "/releases/download/" +
                                Uri.EscapeDataString(tag) + "/" + AppInfo.UpdateAsset;
                r.Message = r.HasUpdate ? "Yeni sürüm: " + tag : "Program güncel.";
                return r;
            }
            catch (Exception ex)
            {
                r.Ok = false;
                r.Message = "Güncelleme sunucusuna bağlanılamadı. İnternet bağlantınızı kontrol edin.\n(" + ex.Message + ")";
                return r;
            }
            finally
            {
                if (resp != null) resp.Close();
            }
        }

        public static string ExePath
        {
            get { return Application.ExecutablePath; }
        }

        // Onceki guncellemeden kalan eski exe'yi sil
        public static void CleanupOld()
        {
            string old = ExePath + ".old";
            for (int i = 0; i < 10 && File.Exists(old); i++)
            {
                try { File.Delete(old); }
                catch { System.Threading.Thread.Sleep(300); }
            }
            try
            {
                string tmp = ExePath + ".new";
                if (File.Exists(tmp)) File.Delete(tmp);
            }
            catch { }
        }

        // Indirilen dosya gercekten bir Windows programi mi?
        public static bool LooksLikeExe(string path)
        {
            try
            {
                FileInfo fi = new FileInfo(path);
                if (!fi.Exists || fi.Length < 4096) return false;
                using (FileStream fs = File.OpenRead(path))
                {
                    return fs.ReadByte() == 'M' && fs.ReadByte() == 'Z';
                }
            }
            catch { return false; }
        }

        // Calisan exe Windows'ta yeniden adlandirilabilir: eskisi .old olur, yenisi yerine gecer
        public static void Install(string newFile)
        {
            string exe = ExePath;
            string old = exe + ".old";
            if (File.Exists(old)) File.Delete(old);
            File.Move(exe, old);
            try
            {
                File.Move(newFile, exe);
            }
            catch
            {
                File.Move(old, exe); // geri al
                throw;
            }
        }

        public const string UpdatedArg = "--updated=";

        public static void StartNewInstance(string tag)
        {
            ProcessStartInfo psi = new ProcessStartInfo(ExePath, Program.RestartArg + " \"" + UpdatedArg + tag + "\"");
            psi.UseShellExecute = true;
            psi.WorkingDirectory = Path.GetDirectoryName(ExePath);
            Process.Start(psi);
        }
    }

    // Acilis: once guncelleme kontrolu. Kontrol yapilamazsa program acilmaz.
    class UpdateForm : Form
    {
        readonly Label lblStatus;
        readonly ProgressBar bar;
        readonly Button btnRetry, btnExit;
        bool busy;

        // true: yeni surum kuruldu ve baslatildi, bu kopya kapanmali
        public bool Restarting;
        readonly string justUpdatedTag;

        // justUpdated: az once bu etikete guncellendiyse (exe icindeki surum numarasi artirilmamis olabilir) dongu olmasin
        public UpdateForm(string justUpdated)
        {
            justUpdatedTag = justUpdated ?? "";
            Text = AppInfo.Title + " - Güncelleme";
            Font = new Font("Segoe UI", 9.5f);
            AutoScaleMode = AutoScaleMode.Font;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = true;
            TopMost = true;
            ClientSize = new Size(440, 190);
            try { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            Label title = new Label();
            title.Text = AppInfo.Title;
            title.Font = new Font("Segoe UI", 16f, FontStyle.Bold);
            title.Location = new Point(20, 14);
            title.Size = new Size(400, 34);
            Controls.Add(title);

            lblStatus = new Label();
            lblStatus.Location = new Point(22, 56);
            lblStatus.Size = new Size(396, 58);
            Controls.Add(lblStatus);

            bar = new ProgressBar();
            bar.Location = new Point(22, 116);
            bar.Size = new Size(396, 16);
            bar.Style = ProgressBarStyle.Marquee;
            bar.MarqueeAnimationSpeed = 30;
            Controls.Add(bar);

            btnRetry = new Button();
            btnRetry.Text = "Tekrar dene";
            btnRetry.Location = new Point(212, 146);
            btnRetry.Size = new Size(110, 30);
            btnRetry.Visible = false;
            btnRetry.Click += delegate { Run(); };
            Controls.Add(btnRetry);

            btnExit = new Button();
            btnExit.Text = "Çıkış";
            btnExit.Location = new Point(328, 146);
            btnExit.Size = new Size(90, 30);
            btnExit.DialogResult = DialogResult.Cancel;
            Controls.Add(btnExit);
            CancelButton = btnExit;

            Shown += delegate { Run(); };
        }

        void SetStatus(string text, Color c)
        {
            lblStatus.Text = text;
            lblStatus.ForeColor = c;
        }

        void Fail(string text)
        {
            busy = false;
            bar.Style = ProgressBarStyle.Blocks;
            bar.Value = 0;
            SetStatus(text, Color.Firebrick);
            btnRetry.Visible = true;
            btnRetry.Enabled = true;
            AcceptButton = btnRetry;
            btnRetry.Focus();
        }

        async void Run()
        {
            if (busy) return;
            busy = true;
            btnRetry.Visible = false;
            bar.Style = ProgressBarStyle.Marquee;
            SetStatus("Güncellemeler denetleniyor...", Color.DimGray);

            UpdateInfo info = await Task.Run(() => Updater.Check());
            if (IsDisposed) return;
            if (!info.Ok)
            {
                Fail(info.Message);
                return;
            }
            if (info.HasUpdate && justUpdatedTag.Length > 0 && string.Equals(info.Tag, justUpdatedTag, StringComparison.OrdinalIgnoreCase))
            {
                // Bu etiket az once kuruldu ama exe hala eski surum numarasini tasiyor: tekrar indirme
                info.HasUpdate = false;
            }
            if (!info.HasUpdate)
            {
                busy = false;
                DialogResult = DialogResult.OK;
                return;
            }

            if (!AppInfo.UpdateRequired)
            {
                DialogResult ask = MessageBox.Show(this,
                    "Yeni sürüm yayınlandı: " + info.Tag + " (kullandığınız: v" + AppInfo.Version + ").\nŞimdi güncellensin mi?",
                    AppInfo.Name, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (ask != DialogResult.Yes)
                {
                    busy = false;
                    DialogResult = DialogResult.OK;
                    return;
                }
            }

            await Download(info);
        }

        async Task Download(UpdateInfo info)
        {
            string tmp = Updater.ExePath + ".new";
            SetStatus("Yeni sürüm indiriliyor: " + info.Tag + "...", Color.DimGray);
            bar.Style = ProgressBarStyle.Blocks;
            bar.Value = 0;

            try
            {
                if (File.Exists(tmp)) File.Delete(tmp);
                using (WebClient wc = new WebClient())
                {
                    wc.Headers[HttpRequestHeader.UserAgent] = "Countdown-Updater";
                    wc.DownloadProgressChanged += (s, e) =>
                    {
                        if (!IsDisposed && e.ProgressPercentage >= 0 && e.ProgressPercentage <= 100) bar.Value = e.ProgressPercentage;
                    };
                    await wc.DownloadFileTaskAsync(new Uri(info.DownloadUrl), tmp);
                }
            }
            catch (Exception ex)
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                string msg = ex.Message;
                WebException wex = ex as WebException;
                HttpWebResponse hr = wex != null ? wex.Response as HttpWebResponse : null;
                if (hr != null && hr.StatusCode == HttpStatusCode.NotFound)
                    msg = info.Tag + " sürümünde " + AppInfo.UpdateAsset + " dosyası bulunamadı.";
                Fail("Güncelleme indirilemedi.\n" + msg);
                return;
            }
            if (IsDisposed) return;

            if (!Updater.LooksLikeExe(tmp))
            {
                try { File.Delete(tmp); } catch { }
                Fail("İndirilen dosya geçerli bir program değil. Daha sonra tekrar deneyin.");
                return;
            }

            try
            {
                Updater.Install(tmp);
            }
            catch (Exception ex)
            {
                try { File.Delete(tmp); } catch { }
                Fail("Güncelleme kurulamadı: " + ex.Message +
                     "\nProgramı yazma izniniz olan bir klasöre (örn. Masaüstü) taşıyın veya yönetici olarak çalıştırın.");
                return;
            }

            SetStatus("Güncellendi: " + info.Tag + ". Yeniden başlatılıyor...", Color.SeaGreen);
            bar.Value = 100;
            try
            {
                Updater.StartNewInstance(info.Tag);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Güncelleme kuruldu fakat program yeniden başlatılamadı. Lütfen elle açın.\n" + ex.Message,
                    AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            Restarting = true;
            busy = false;
            DialogResult = DialogResult.Abort;
        }
    }
}
