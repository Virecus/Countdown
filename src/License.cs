// Countdown v1.0
// © 2026 Ekardis. Tüm hakları saklıdır.
// Bu yazılım Ekardis tarafından yazılmıştır. İzinsiz kopyalanamaz, çoğaltılamaz, dağıtılamaz ve satılamaz.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;

namespace Countdown
{
    [DataContract]
    public class LicenseEntry
    {
        [DataMember(Name = "id")] public string Id;
        [DataMember(Name = "ad")] public string Ad;
        [DataMember(Name = "soyad")] public string Soyad;
        [DataMember(Name = "created_at")] public string CreatedAt;
        [DataMember(Name = "started_at")] public string StartedAt;
        [DataMember(Name = "deadline_at")] public string DeadlineAt;
        [DataMember(Name = "licence_code")] public string LicenceCode;
        // Istege bagli: kodun kendisi yerine SHA-256 ozeti (kucuk harf hex) yazilabilir
        [DataMember(Name = "licence_code_sha256")] public string LicenceCodeSha256;
    }

    public class LicenseResult
    {
        public bool Ok;
        public bool Offline;        // internet yok, onceki basarili kontrole gore izin verildi
        public bool NetworkError;
        public string Message = "";
        public string Owner = "";
        public DateTime DeadlineUtc = DateTime.MaxValue;
        public TimeSpan ServerOffset = TimeSpan.Zero; // sunucu saati - yerel saat

        public DateTime NowUtc
        {
            get { return DateTime.UtcNow + ServerOffset; }
        }

        public bool Expired
        {
            get { return NowUtc > DeadlineUtc; }
        }

        public int DaysLeft
        {
            get
            {
                if (DeadlineUtc == DateTime.MaxValue) return int.MaxValue;
                return Math.Max(0, (int)Math.Floor((DeadlineUtc - NowUtc).TotalDays));
            }
        }
    }

    static class LicenseManager
    {
        public const string RegistryUrl =
            "https://raw.githubusercontent.com/v1rtech/v1rtvbox/refs/heads/master/Countdown/countdown_license_registry.json";

        // Internet yoksa, son basarili kontrolden bu kadar gun sonrasina kadar acilmaya izin verilir.
        // 0 = hic: lisans dogrulanamazsa program acilmaz.
        public const int OfflineGraceDays = 0;

        class TimeoutWebClient : WebClient
        {
            protected override WebRequest GetWebRequest(Uri address)
            {
                WebRequest r = base.GetWebRequest(address);
                r.Timeout = 12000;
                HttpWebRequest h = r as HttpWebRequest;
                if (h != null)
                {
                    h.ReadWriteTimeout = 12000;
                    h.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
                }
                return r;
            }
        }

        public static string NormalizeCode(string code)
        {
            if (code == null) return "";
            StringBuilder sb = new StringBuilder();
            foreach (char c in code.Trim())
            {
                if (c == ' ' || c == '-' || c == '\t') continue;
                sb.Append(c);
            }
            return sb.ToString();
        }

        static string Sha256Hex(string s)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] h = sha.ComputeHash(Encoding.UTF8.GetBytes(s));
                StringBuilder sb = new StringBuilder();
                foreach (byte b in h) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        static bool TryParseDate(string s, out DateTime utc)
        {
            utc = DateTime.MinValue;
            if (string.IsNullOrEmpty(s)) return false;
            return DateTime.TryParse(s.Trim(), CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out utc);
        }

        // Ag islemi yapar: arayuz is parcaciginda cagirmayin
        public static LicenseResult Check(string rawCode)
        {
            LicenseResult res = new LicenseResult();
            string code = NormalizeCode(rawCode);
            if (code.Length == 0)
            {
                res.Message = "Lisans kodu girin.";
                return res;
            }

            string json;
            DateTime serverNow = DateTime.UtcNow;
            try
            {
                // Eski .NET varsayilanlari TLS 1.2 acmaz; GitHub TLS 1.2 ister
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
                using (TimeoutWebClient wc = new TimeoutWebClient())
                {
                    wc.Encoding = Encoding.UTF8;
                    wc.Headers[HttpRequestHeader.UserAgent] = "Countdown";
                    json = wc.DownloadString(RegistryUrl + "?t=" + DateTime.UtcNow.Ticks);
                    string date = wc.ResponseHeaders != null ? wc.ResponseHeaders["Date"] : null;
                    DateTime d;
                    if (TryParseDate(date, out d)) serverNow = d;
                }
            }
            catch (Exception ex)
            {
                res.NetworkError = true;
                res.Message = "Lisans sunucusuna bağlanılamadı. İnternet bağlantınızı kontrol edin.\n(" + ex.Message + ")";
                return res;
            }
            res.ServerOffset = serverNow - DateTime.UtcNow;

            List<LicenseEntry> list;
            try
            {
                DataContractJsonSerializer ser = new DataContractJsonSerializer(typeof(List<LicenseEntry>));
                using (MemoryStream ms = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                    list = (List<LicenseEntry>)ser.ReadObject(ms);
            }
            catch (Exception ex)
            {
                res.NetworkError = true;
                res.Message = "Lisans listesi okunamadı.\n(" + ex.Message + ")";
                return res;
            }

            string hash = Sha256Hex(code);
            LicenseEntry found = null;
            if (list != null)
            {
                foreach (LicenseEntry e in list)
                {
                    if (e == null) continue;
                    if ((!string.IsNullOrEmpty(e.LicenceCode) && NormalizeCode(e.LicenceCode) == code) ||
                        (!string.IsNullOrEmpty(e.LicenceCodeSha256) && e.LicenceCodeSha256.Trim().ToLowerInvariant() == hash))
                    {
                        found = e;
                        break;
                    }
                }
            }
            if (found == null)
            {
                res.Message = "Lisans kodu geçersiz.";
                return res;
            }

            res.Owner = ((found.Ad ?? "") + " " + (found.Soyad ?? "")).Trim();

            DateTime start;
            if (TryParseDate(found.StartedAt, out start) && serverNow < start)
            {
                res.Message = "Lisans henüz başlamadı. Başlangıç: " + start.ToLocalTime().ToString("dd.MM.yyyy HH:mm");
                return res;
            }

            DateTime deadline;
            if (TryParseDate(found.DeadlineAt, out deadline))
            {
                res.DeadlineUtc = deadline;
                if (serverNow > deadline)
                {
                    res.Message = "Lisans süresi dolmuş. Bitiş: " + deadline.ToLocalTime().ToString("dd.MM.yyyy HH:mm");
                    return res;
                }
            }

            res.Ok = true;
            res.Message = "Lisans geçerli.";
            return res;
        }
    }
}
