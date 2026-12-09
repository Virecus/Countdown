// Countdown v1.1
// © 2026 Ekardis. Tüm hakları saklıdır.
// Bu yazılım Ekardis tarafından yazılmıştır. İzinsiz kopyalanamaz, çoğaltılamaz, dağıtılamaz ve satılamaz.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace Countdown
{
    // Sayac rakamlarini secilen yazi tipiyle cizer. Her rakam ayni kutuya oturtulur;
    // boylece genisligi farkli rakamlar (1 / 8 gibi) sayac akarken titreme yapmaz.
    class DigitFace : IDisposable
    {
        // Sayac icin en cok tercih edilen, Windows'ta hazir gelen yazi tipleri (onerilen sirayla)
        public static readonly string[] Recommended =
        {
            "Bahnschrift", "Segoe UI", "Consolas", "Impact", "Arial", "Arial Black", "Tahoma", "Verdana",
            "Cascadia Mono", "Lucida Console", "Courier New", "Trebuchet MS", "Calibri", "Segoe UI Black",
        };

        const float EM = 100f;
        const int COLON = 10;

        readonly GraphicsPath[] glyphs = new GraphicsPath[11];
        readonly RectangleF[] bounds = new RectangleF[11];
        float top, height, maxW;

        public readonly string Family;

        DigitFace(string family)
        {
            Family = family;
        }

        // Yazi tipi yoksa null doner (cagiran 7 segment cizer)
        public static DigitFace Create(string family, bool bold)
        {
            if (string.IsNullOrEmpty(family)) return null;
            FontFamily ff;
            try { ff = new FontFamily(family); }
            catch { return null; }
            using (ff)
            {
                FontStyle st = FontStyle.Regular;
                if (bold && ff.IsStyleAvailable(FontStyle.Bold)) st = FontStyle.Bold;
                else if (!ff.IsStyleAvailable(FontStyle.Regular))
                {
                    if (ff.IsStyleAvailable(FontStyle.Bold)) st = FontStyle.Bold;
                    else return null;
                }

                DigitFace f = new DigitFace(family);
                float minTop = float.MaxValue, maxBottom = float.MinValue;
                using (StringFormat sf = (StringFormat)StringFormat.GenericTypographic.Clone())
                {
                    for (int i = 0; i <= COLON; i++)
                    {
                        string ch = i == COLON ? ":" : i.ToString();
                        GraphicsPath p = new GraphicsPath();
                        try { p.AddString(ch, ff, (int)st, EM, PointF.Empty, sf); }
                        catch { }
                        RectangleF b = p.PointCount > 0 ? p.GetBounds() : RectangleF.Empty;
                        f.glyphs[i] = p;
                        f.bounds[i] = b;
                        if (i < COLON && b.Height > 0)
                        {
                            minTop = Math.Min(minTop, b.Top);
                            maxBottom = Math.Max(maxBottom, b.Bottom);
                            f.maxW = Math.Max(f.maxW, b.Width);
                        }
                    }
                }
                if (f.maxW <= 0 || maxBottom <= minTop)
                {
                    f.Dispose();
                    return null; // rakam icermeyen yazi tipi (sembol fontlari vb.)
                }
                f.top = minTop;
                f.height = maxBottom - minTop;
                return f;
            }
        }

        // Rakam kutusu w x h icin olcek
        public float ScaleFor(float w, float h)
        {
            return Math.Min(w / maxW, h / height);
        }

        // idx: 0-9 rakam, 10 = iki nokta. Kutu icinde yatayda ortalar, rakam taban/tavan cizgisine hizalar.
        public void Draw(Graphics g, Brush b, int idx, float x, float y, float w, float h, float scale)
        {
            if (idx < 0 || idx > COLON) return;
            GraphicsPath p = glyphs[idx];
            if (p == null || p.PointCount == 0) return;
            RectangleF bb = bounds[idx];
            GraphicsState st = g.Save();
            g.TranslateTransform(x + (w - bb.Width * scale) / 2f, y + (h - height * scale) / 2f);
            g.ScaleTransform(scale, scale);
            g.TranslateTransform(-bb.Left, -top);
            g.FillPath(b, p);
            g.Restore(st);
        }

        public void Dispose()
        {
            for (int i = 0; i < glyphs.Length; i++)
            {
                if (glyphs[i] != null) glyphs[i].Dispose();
                glyphs[i] = null;
            }
        }

        // Ayarlar icin liste: once onerilenler (yukluyse), sonra tum yazi tipleri
        public static List<string> InstalledRecommended(out List<string> others)
        {
            HashSet<string> installed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> all = new List<string>();
            using (InstalledFontCollection fonts = new InstalledFontCollection())
            {
                foreach (FontFamily ff in fonts.Families)
                {
                    if (!ff.IsStyleAvailable(FontStyle.Regular) && !ff.IsStyleAvailable(FontStyle.Bold)) continue;
                    installed.Add(ff.Name);
                    all.Add(ff.Name);
                }
            }
            List<string> rec = new List<string>();
            foreach (string r in Recommended)
                if (installed.Contains(r)) rec.Add(r);
            others = new List<string>();
            foreach (string a in all)
                if (!rec.Contains(a)) others.Add(a);
            return rec;
        }
    }
}
