// Countdown v1.0
// © 2026 Ekardis. Tüm hakları saklıdır.
// Bu yazılım Ekardis tarafından yazılmıştır. İzinsiz kopyalanamaz, çoğaltılamaz, dağıtılamaz ve satılamaz.

using System.Drawing;

namespace Countdown
{
    // 7 segmentli dijital rakam cizimi (font gerektirmez)
    static class SevenSeg
    {
        //                 a     b     c     d     e     f     g
        static readonly bool[][] Map = new bool[][]
        {
            new bool[] { true,  true,  true,  true,  true,  true,  false }, // 0
            new bool[] { false, true,  true,  false, false, false, false }, // 1
            new bool[] { true,  true,  false, true,  true,  false, true  }, // 2
            new bool[] { true,  true,  true,  true,  false, false, true  }, // 3
            new bool[] { false, true,  true,  false, false, true,  true  }, // 4
            new bool[] { true,  false, true,  true,  false, true,  true  }, // 5
            new bool[] { true,  false, true,  true,  true,  true,  true  }, // 6
            new bool[] { true,  true,  true,  false, false, false, false }, // 7
            new bool[] { true,  true,  true,  true,  true,  true,  true  }, // 8
            new bool[] { true,  true,  true,  true,  false, true,  true  }, // 9
        };

        public const float Skew = 0.08f;

        static PointF P(float x, float y, float baseY)
        {
            return new PointF(x + (baseY - y) * Skew, y);
        }

        static PointF[] HSeg(float x1, float x2, float yc, float t, float baseY)
        {
            float h = t / 2f;
            return new PointF[]
            {
                P(x1, yc, baseY), P(x1 + h, yc - h, baseY), P(x2 - h, yc - h, baseY),
                P(x2, yc, baseY), P(x2 - h, yc + h, baseY), P(x1 + h, yc + h, baseY)
            };
        }

        static PointF[] VSeg(float xc, float y1, float y2, float t, float baseY)
        {
            float h = t / 2f;
            return new PointF[]
            {
                P(xc, y1, baseY), P(xc + h, y1 + h, baseY), P(xc + h, y2 - h, baseY),
                P(xc, y2, baseY), P(xc - h, y2 - h, baseY), P(xc - h, y1 + h, baseY)
            };
        }

        public static void DrawDigit(Graphics g, Brush on, Brush off, float x, float y, float w, float h, float t, int digit)
        {
            float gap = t * 0.18f;
            float baseY = y + h;
            float xl = x + t / 2f, xr = x + w - t / 2f;
            float yt = y + t / 2f, ym = y + h / 2f, yb = y + h - t / 2f;

            PointF[][] segs = new PointF[][]
            {
                HSeg(xl + gap, xr - gap, yt, t, baseY), // a
                VSeg(xr, yt + gap, ym - gap, t, baseY), // b
                VSeg(xr, ym + gap, yb - gap, t, baseY), // c
                HSeg(xl + gap, xr - gap, yb, t, baseY), // d
                VSeg(xl, ym + gap, yb - gap, t, baseY), // e
                VSeg(xl, yt + gap, ym - gap, t, baseY), // f
                HSeg(xl + gap, xr - gap, ym, t, baseY), // g
            };

            bool[] m = (digit >= 0 && digit <= 9) ? Map[digit] : new bool[7];
            for (int i = 0; i < 7; i++)
            {
                Brush b = m[i] ? on : off;
                if (b != null) g.FillPolygon(b, segs[i]);
            }
        }

        public static void DrawColon(Graphics g, Brush b, float x, float y, float w, float h, float t)
        {
            float s = t * 1.05f;
            float baseY = y + h;
            float cx = x + w / 2f;
            float y1 = y + h * 0.32f, y2 = y + h * 0.68f;
            FillDot(g, b, cx, y1, s, baseY);
            FillDot(g, b, cx, y2, s, baseY);
        }

        static void FillDot(Graphics g, Brush b, float cx, float cy, float s, float baseY)
        {
            float h = s / 2f;
            PointF[] pts = { P(cx - h, cy - h, baseY), P(cx + h, cy - h, baseY), P(cx + h, cy + h, baseY), P(cx - h, cy + h, baseY) };
            g.FillPolygon(b, pts);
        }
    }
}
