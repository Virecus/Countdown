// Countdown v1.0
// © 2026 Ekardis. Tüm hakları saklıdır.
// Bu yazılım Ekardis tarafından yazılmıştır. İzinsiz kopyalanamaz, çoğaltılamaz, dağıtılamaz ve satılamaz.

using System;
using System.Diagnostics;
using System.Net;
using System.Threading;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle(Countdown.AppInfo.Name)]
[assembly: System.Reflection.AssemblyProduct(Countdown.AppInfo.Name)]
[assembly: System.Reflection.AssemblyCompany(Countdown.AppInfo.Author)]
[assembly: System.Reflection.AssemblyCopyright(Countdown.AppInfo.Copyright)]
[assembly: System.Reflection.AssemblyDescription(Countdown.AppInfo.Notice)]
[assembly: System.Reflection.AssemblyVersion(Countdown.AppInfo.Version + ".0.0")]
[assembly: System.Reflection.AssemblyFileVersion(Countdown.AppInfo.Version + ".0.0")]

namespace Countdown
{
    static class AppInfo
    {
        public const string Name = "Countdown";
        public const string Version = "1.0";   // yeni surumde bunu ve GitHub etiketini (v1.1 gibi) artirin
        public const string Author = "Ekardis";
        public const string Copyright = "© 2026 Ekardis. Tüm hakları saklıdır.";
        public const string Notice = "Bu yazılım Ekardis tarafından yazılmıştır. Tüm hakları saklıdır. İzinsiz kopyalanamaz, çoğaltılamaz, dağıtılamaz ve satılamaz.";

        // Guncelleme: https://github.com/<UpdateRepo>/releases  (her surume UpdateAsset adli exe eklenmeli)
        public const string UpdateRepo = "Virecus/Countdown";
        public const string UpdateAsset = "Countdown.exe";
        // true: yeni surum varsa guncellemeden acilmaz. false: kullaniciya sorulur.
        public const bool UpdateRequired = true;

        public static string Title
        {
            get { return Name + " v" + Version; }
        }
    }

    static class Program
    {
        public const string RestartArg = "--restart";
        const string MutexName = "Countdown_TekKopya_7f3a";

        [STAThread]
        static void Main(string[] args)
        {
            bool restarted = Array.IndexOf(args, RestartArg) >= 0;
            bool created;
            using (Mutex m = new Mutex(true, MutexName, out created))
            {
                if (!created && restarted)
                {
                    // Guncelleme / yonetici olarak yeniden baslatma: eski kopyanin kapanmasini bekle
                    try { created = m.WaitOne(20000); }
                    catch (AbandonedMutexException) { created = true; }
                }
                if (!created)
                {
                    MessageBox.Show("Countdown zaten çalışıyor.\nSaatin yanındaki simgeye sağ tıklayarak ulaşabilirsiniz.",
                        "Countdown", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                try
                {
                    Run(args);
                }
                finally
                {
                    try { m.ReleaseMutex(); } catch { }
                }
            }
        }

        static void Run(string[] args)
        {
            string justUpdated = "";
            foreach (string a in args)
            {
                if (a.StartsWith(Updater.UpdatedArg)) justUpdated = a.Substring(Updater.UpdatedArg.Length);
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            // Eski .NET varsayilanlari TLS 1.2 acmaz; GitHub TLS 1.2 ister
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;

            Updater.CleanupOld();

            // 1) Guncelleme kontrolu: yapilamazsa program acilmaz
            using (UpdateForm u = new UpdateForm(justUpdated))
            {
                DialogResult ur = u.ShowDialog();
                if (u.Restarting || ur != DialogResult.OK) return;
            }

            bool isNew;
            AppConfig cfg = AppConfig.Load(out isNew);

            // 2) Lisans kontrolu: yapilamazsa / gecersizse program acilmaz
            LicenseResult lic;
            using (LicenseForm f = new LicenseForm(cfg))
            {
                if (f.ShowDialog() != DialogResult.OK || f.Result == null) return;
                lic = f.Result;
            }

            Application.Run(new OverlayForm(cfg, isNew, lic));
        }

        // Ayni programi yeniden baslat (istege bagli yonetici olarak). Basarisizsa false.
        public static bool StartAgain(bool asAdmin)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(Application.ExecutablePath, RestartArg);
                psi.UseShellExecute = true;
                psi.WorkingDirectory = System.IO.Path.GetDirectoryName(Application.ExecutablePath);
                if (asAdmin) psi.Verb = "runas";
                Process.Start(psi);
                return true;
            }
            catch
            {
                return false; // kullanici UAC penceresinde Hayir dedi
            }
        }
    }
}
