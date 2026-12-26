// Before The Fall, press recorder: the sound itself. Everything here works on mono samples between -1 and 1 at Dsp.RATE.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace BtfPress
{
    public static class Dsp
    {
        public const int RATE = 44100;
        static readonly CultureInfo C = CultureInfo.InvariantCulture;

        // ------------------------------------------------------------ wav files

        public static void WriteWav(string path, float[] s)
        {
            using (var f = new BinaryWriter(File.Create(path)))
            {
                int n = s.Length * 2;
                f.Write(Encoding.ASCII.GetBytes("RIFF")); f.Write(36 + n); f.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                f.Write(16); f.Write((short)1); f.Write((short)1); f.Write(RATE); f.Write(RATE * 2); f.Write((short)2); f.Write((short)16);
                f.Write(Encoding.ASCII.GetBytes("data")); f.Write(n);
                var b = new byte[n];
                for (int i = 0; i < s.Length; i++)
                {
                    short v = (short)Math.Round(Math.Max(-1f, Math.Min(1f, s[i])) * 32767f);
                    b[2 * i] = (byte)v; b[2 * i + 1] = (byte)(v >> 8);
                }
                f.Write(b);
            }
        }

        // 16 bit PCM, any rate and channels, to mono at RATE
        public static float[] ReadWav(string path)
        {
            var b = File.ReadAllBytes(path);
            int ch = 1, rate = RATE, bits = 16, p = 12, at = 0, len = 0;
            while (p + 8 <= b.Length)
            {
                string id = Encoding.ASCII.GetString(b, p, 4);
                int n = BitConverter.ToInt32(b, p + 4);
                if (id == "fmt ") { ch = BitConverter.ToInt16(b, p + 10); rate = BitConverter.ToInt32(b, p + 12); bits = BitConverter.ToInt16(b, p + 22); }
                if (id == "data") { at = p + 8; len = Math.Min(n, b.Length - at); break; }
                p += 8 + n + (n & 1);
            }
            if (bits != 16 || at == 0) throw new InvalidDataException("only 16 bit wav files");
            int frames = len / (2 * ch);
            var s = new float[frames];
            for (int i = 0; i < frames; i++)
            {
                float v = 0;
                for (int c = 0; c < ch; c++) v += BitConverter.ToInt16(b, at + 2 * (i * ch + c)) / 32768f;
                s[i] = v / ch;
            }
            return rate == RATE ? s : Resample(s, (double)rate / RATE);
        }

        // step: how many samples of s one new sample takes
        public static float[] Resample(float[] s, double step)
        {
            if (step > 1.01) s = LowPass(LowPass(s, 0.45 * RATE / step), 0.45 * RATE / step);
            var o = new float[(int)(s.Length / step)];
            for (int i = 0; i < o.Length; i++)
            {
                double x = i * step; int k = (int)x; float f = (float)(x - k);
                o[i] = k + 1 < s.Length ? s[k] * (1 - f) + s[k + 1] * f : s[Math.Min(k, s.Length - 1)];
            }
            return o;
        }

        // ------------------------------------------------------------ filters (second order, RBJ)

        static float[] Biquad(float[] s, double b0, double b1, double b2, double a0, double a1, double a2)
        {
            var o = new float[s.Length];
            double x1 = 0, x2 = 0, y1 = 0, y2 = 0;
            b0 /= a0; b1 /= a0; b2 /= a0; a1 /= a0; a2 /= a0;
            for (int i = 0; i < s.Length; i++)
            {
                double x = s[i], y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
                x2 = x1; x1 = x; y2 = y1; y1 = y; o[i] = (float)y;
            }
            return o;
        }
        public static float[] LowPass(float[] s, double hz)
        {
            double w = 2 * Math.PI * Math.Min(hz, RATE * 0.49) / RATE, c = Math.Cos(w), a = Math.Sin(w) / 1.4142;
            return Biquad(s, (1 - c) / 2, 1 - c, (1 - c) / 2, 1 + a, -2 * c, 1 - a);
        }
        public static float[] HighPass(float[] s, double hz)
        {
            double w = 2 * Math.PI * hz / RATE, c = Math.Cos(w), a = Math.Sin(w) / 1.4142;
            return Biquad(s, (1 + c) / 2, -(1 + c), (1 + c) / 2, 1 + a, -2 * c, 1 - a);
        }
        public static float[] Peak(float[] s, double hz, double q, double db)
        {
            double w = 2 * Math.PI * hz / RATE, c = Math.Cos(w), a = Math.Sin(w) / (2 * q), A = Math.Pow(10, db / 40);
            return Biquad(s, 1 + a * A, -2 * c, 1 - a * A, 1 + a / A, -2 * c, 1 - a / A);
        }
        public static float[] Band(float[] s, double lo, double hi) { return LowPass(LowPass(HighPass(HighPass(s, lo), lo), hi), hi); }

        public static double Rms(float[] s, int from, int n)
        {
            double e = 0; int to = Math.Min(s.Length, from + n), k = Math.Max(1, to - from);
            for (int i = from; i < to; i++) e += s[i] * s[i];
            return Math.Sqrt(e / k);
        }
        public static double Db(double v) { return 20 * Math.Log10(Math.Max(v, 1e-6)); }

        // quiet parts up, loud parts down
        public static float[] Compress(float[] s, double thrDb, double ratio, double gainDb)
        {
            var o = new float[s.Length]; double env = 0;
            double at = Math.Exp(-1.0 / (0.005 * RATE)), rl = Math.Exp(-1.0 / (0.12 * RATE));
            for (int i = 0; i < s.Length; i++)
            {
                double x = Math.Abs(s[i]);
                env = x > env ? at * env + (1 - at) * x : rl * env + (1 - rl) * x;
                double over = Db(env) - thrDb, g = gainDb - (over > 0 ? over * (1 - 1 / ratio) : 0);
                o[i] = (float)(s[i] * Math.Pow(10, g / 20));
            }
            return o;
        }
        public static float[] Normal(float[] s, double peak)
        {
            float m = 1e-4f; foreach (var v in s) m = Math.Max(m, Math.Abs(v));
            var o = new float[s.Length]; float g = (float)Math.Min(peak / m, 12);
            for (int i = 0; i < s.Length; i++) o[i] = s[i] * g;
            return o;
        }
        static float[] Drive(float[] s, double k)
        {
            var o = new float[s.Length]; double n = Math.Tanh(k);
            for (int i = 0; i < s.Length; i++) o[i] = (float)(Math.Tanh(s[i] * k) / n);
            return o;
        }
        static float[] Mix(float[] a, float[] b, double g)
        {
            var o = new float[a.Length];
            for (int i = 0; i < a.Length; i++) o[i] = a[i] + (i < b.Length ? (float)(b[i] * g) : 0);
            return o;
        }
        static float[] Noise(int n, int seed)
        {
            var r = new Random(seed); var o = new float[n];
            for (int i = 0; i < n; i++) o[i] = (float)(r.NextDouble() * 2 - 1);
            return o;
        }
        // a slow wander between 0 and 1
        static float[] Wander(int n, double hz, int seed)
        {
            var r = new Random(seed); var o = new float[n]; int step = Math.Max(1, (int)(RATE / hz));
            double a = r.NextDouble(), b = r.NextDouble();
            for (int i = 0; i < n; i++)
            {
                int k = i % step; if (k == 0 && i > 0) { a = b; b = r.NextDouble(); }
                double t = (1 - Math.Cos(Math.PI * k / step)) / 2; o[i] = (float)(a * (1 - t) + b * t);
            }
            return o;
        }
        // room noise away while nobody speaks
        static float[] Gate(float[] s, double floorDb)
        {
            var o = new float[s.Length]; double g = 0, env = 0; double thr = Math.Pow(10, (floorDb + 9) / 20);
            for (int i = 0; i < s.Length; i++)
            {
                env = Math.Max(Math.Abs(s[i]), env * 0.9997);
                double want = env > thr ? 1 : 0.12; g += (want - g) * (want > g ? 0.01 : 0.0003);
                o[i] = (float)(s[i] * g);
            }
            return o;
        }
        static float[] Echo(float[] s, double ms, double back, double g)
        {
            var o = (float[])s.Clone(); int d = (int)(ms * RATE / 1000);
            for (int i = d; i < o.Length; i++) o[i] += (float)(o[i - d] * back);
            return Mix(s, o, g);
        }
        // the tape runs a little fast and a little slow
        static float[] Wow(float[] s, double depthMs, double hz, int seed)
        {
            var o = new float[s.Length]; var w = Wander(s.Length, hz, seed); double d = depthMs * RATE / 1000;
            for (int i = 0; i < s.Length; i++)
            {
                double x = i - d * w[i]; if (x < 0) x = 0; int k = (int)x; double f = x - k;
                o[i] = (float)(k + 1 < s.Length ? s[k] * (1 - f) + s[k + 1] * f : s[k]);
            }
            return o;
        }

        public static readonly string[] FILTERS = { "studio", "tv", "radio", "phone", "walkie", "vhs", "street", "speaker", "signal" };

        // the filters of the cutting room; the length never changes
        public static float[] Filter(string id, float[] raw)
        {
            int n = raw.Length; double floor = NoiseFloor(raw);
            var s = Normal(HighPass(raw, 70), 0.8);
            switch (id)
            {
                case "studio":      // the booth: clean, close, even
                    s = Gate(s, floor + 3); s = Peak(s, 180, 0.9, 2.5); s = Peak(s, 3200, 1.0, 3); return Normal(Compress(s, -24, 3.5, 6), 0.89);
                case "tv":          // a television set of 1993: a small speaker, hard levelling, the hum of the tube
                {
                    s = Band(s, 160, 6200); s = Peak(s, 1700, 0.8, 4); s = Drive(Normal(Compress(s, -26, 5, 8), 0.8), 1.5);
                    var hum = new float[n]; for (int i = 0; i < n; i++) hum[i] = (float)(Math.Sin(2 * Math.PI * 60 * i / RATE) + 0.5 * Math.Sin(2 * Math.PI * 120 * i / RATE));
                    return Normal(Mix(Mix(s, hum, 0.006), Band(Noise(n, 3), 900, 6000), 0.008), 0.85);
                }
                case "radio":       // medium wave: narrow, it fades and crackles
                {
                    s = Band(s, 320, 3300); s = Drive(Normal(Compress(s, -28, 6, 10), 0.85), 2.2);
                    var fade = Wander(n, 0.35, 5); var hiss = Band(Noise(n, 7), 400, 3600); var r = new Random(11);
                    for (int i = 0; i < n; i++) { s[i] *= 0.62f + 0.38f * fade[i]; hiss[i] *= 0.05f + 0.09f * (1 - fade[i]); if (r.Next(RATE / 3) == 0) hiss[i] += (float)(r.NextDouble() - 0.5) * 1.4f; }
                    return Normal(Mix(s, hiss, 1), 0.85);
                }
                case "phone":       // a call to the desk: 8 kHz, few steps
                {
                    s = Normal(Compress(Band(s, 310, 3200), -26, 4, 8), 0.85); var o = new float[n]; float hold = 0;
                    for (int i = 0; i < n; i++)
                    {
                        if (i % 6 == 0) { double m = Math.Sign(s[i]) * Math.Log(1 + 255 * Math.Min(1, Math.Abs(s[i]))) / Math.Log(256); m = Math.Round(m * 48) / 48; hold = (float)(Math.Sign(m) * (Math.Pow(256, Math.Abs(m)) - 1) / 255); }
                        o[i] = hold;
                    }
                    return Normal(Mix(LowPass(o, 3400), Band(Noise(n, 9), 300, 3000), 0.006), 0.85);
                }
                case "walkie":      // push to talk: squashed, a squelch tail
                {
                    s = Band(Drive(Normal(Compress(s, -30, 8, 14), 0.9), 5), 480, 2600); var hiss = Band(Noise(n, 13), 500, 2800);
                    int tail = Math.Min(n, RATE / 5);
                    for (int i = 0; i < n; i++) hiss[i] *= i >= n - tail ? 0.8f : 0.035f;
                    for (int i = n - tail; i < n; i++) s[i] = 0;
                    return Normal(Mix(s, hiss, 1), 0.8);
                }
                case "vhs":         // the tape in the camera: hiss, no treble, it wavers
                    s = Wow(LowPass(HighPass(s, 90), 7000), 1.6, 2.2, 17); s = Wow(s, 0.25, 11, 19);
                    return Normal(Mix(Compress(s, -22, 2.5, 4), HighPass(Noise(n, 21), 1500), 0.012), 0.85);
                case "street":      // out in the open: wind on the microphone, the houses answer
                {
                    s = Echo(Echo(s, 87, 0.25, 0.22), 141, 0.18, 0.16); var wind = LowPass(LowPass(Noise(n, 23), 240), 240); var g = Wander(n, 0.6, 25);
                    for (int i = 0; i < n; i++) wind[i] *= g[i] * g[i] * 2.6f;
                    return Normal(Mix(s, wind, 0.55), 0.85);
                }
                case "speaker":     // a loudspeaker on a pole
                    s = Peak(Band(s, 420, 3800), 1150, 2.2, 9); s = Drive(Normal(Compress(s, -26, 6, 10), 0.9), 3);
                    return Normal(Echo(Echo(s, 173, 0.42, 0.45), 311, 0.3, 0.3), 0.85);
                case "signal":      // the last transmitter in town: it drops out
                {
                    s = Filter("tv", raw); var r = new Random(27); int k = 0; bool dead = false; var hiss = Band(Noise(n, 29), 600, 7000);
                    for (int i = 0; i < n; i++)
                    {
                        if (k-- <= 0) { dead = !dead && r.NextDouble() < 0.42; k = (int)(RATE * (dead ? 0.05 + 0.24 * r.NextDouble() : 0.35 + 1.3 * r.NextDouble())); }
                        s[i] = dead ? hiss[i] * 0.42f : s[i] + hiss[i] * 0.03f;
                    }
                    return Normal(s, 0.85);
                }
            }
            return Normal(s, 0.85);
        }

        // ------------------------------------------------------------ what the voice did

        const int HOP = RATE / 50;          // 20 ms

        static double[] Levels(float[] s)
        {
            var o = new double[Math.Max(1, s.Length / HOP)];
            for (int i = 0; i < o.Length; i++) o[i] = Db(Rms(s, i * HOP, HOP));
            return o;
        }
        // the quiet of the room: what a tenth of the frames stays under
        public static double NoiseFloor(float[] s)
        {
            var l = Levels(HighPass(s, 90)); Array.Sort(l);
            return Math.Max(-90, l[l.Length / 10]);
        }

        // the pitch of 40 ms around sample i in Hz, 0: no voice there
        static double Pitch(float[] lo, int i, int step, double min, double max)
        {
            int rate = RATE / step, n = rate / 25, at = i / step - n / 2;
            int a = (int)(rate / max), b = (int)(rate / min);
            if (at < 0 || at + n + b >= lo.Length) return 0;
            double e0 = 0, best = 0; var cs = new double[b + 2];
            for (int k = 0; k < n; k++) e0 += lo[at + k] * lo[at + k];
            if (e0 < 1e-5) return 0;
            for (int d = a; d <= b; d++)
            {
                double c = 0, e1 = 0;
                for (int k = 0; k < n; k++) { c += lo[at + k] * lo[at + k + d]; e1 += lo[at + k + d] * lo[at + k + d]; }
                c /= Math.Sqrt(e0 * e1 + 1e-12);
                cs[d] = c; best = Math.Max(best, c);
            }
            if (best < 0.62) return 0;
            // twice the way round fits as well: the first good fit is the pitch
            for (int d = a + 1; d < b; d++) if (cs[d] > 0.86 * best && cs[d] >= cs[d - 1] && cs[d] >= cs[d + 1]) return (double)rate / d;
            return 0;
        }

        public class Report
        {
            public double Len, Talk, Rms, Peak, Noise, Pitch, Range, Rate, First, Longest, Lively, Shout, Whisper; public int Pauses, Clip;
            public string Wave = "";
            public string Text()
            {
                var b = new StringBuilder();
                Action<string, double> p = (k, v) => b.Append(k).Append('=').Append(v.ToString("0.###", C)).Append('\n');
                p("len", Len); p("talk", Talk); p("rms", Rms); p("peak", Peak); p("noise", Noise); p("clip", Clip); p("pitch", Pitch); p("range", Range);
                p("rate", Rate); p("pauses", Pauses); p("longest", Longest); p("first", First); p("lively", Lively); p("shout", Shout); p("whisper", Whisper);
                b.Append("wave=").Append(Wave).Append("\nend=1\n");
                return b.ToString();
            }
        }

        public static Report Analyse(float[] raw)
        {
            var r = new Report(); var s = HighPass(raw, 90); var l = Levels(s); double floor = NoiseFloor(raw);
            r.Len = (double)raw.Length / RATE; r.Noise = floor;
            foreach (var v in raw) { r.Peak = Math.Max(r.Peak, Math.Abs(v)); if (Math.Abs(v) > 0.985) r.Clip++; }
            r.Peak = Db(r.Peak);
            double top = -90; foreach (var v in l) top = Math.Max(top, v);
            double thr = Math.Max(floor + 9, top - 34);
            var on = new bool[l.Length]; int hold = 0;
            for (int i = 0; i < l.Length; i++) { if (l[i] > thr) hold = 9; on[i] = hold-- > 0; }     // 180 ms belong to the word
            int talk = 0, first = -1, last = -1, run = 0; double e = 0, sum = 0, sq = 0; int loud = 0, soft = 0;
            for (int i = 0; i < l.Length; i++)
            {
                if (!on[i]) { run++; continue; }
                if (first < 0) first = i; else if (run * 0.02 >= 0.45) { r.Pauses++; r.Longest = Math.Max(r.Longest, run * 0.02); }
                run = 0; last = i; talk++;
                if (l[i] > thr) { double v = Math.Pow(10, l[i] / 10); e += v; sum += l[i]; sq += l[i] * l[i]; loud += l[i] > -13 ? 1 : 0; soft++; }
            }
            r.First = first < 0 ? r.Len : first * 0.02;
            r.Talk = (double)talk / l.Length;
            if (soft > 0)
            {
                r.Rms = 10 * Math.Log10(e / soft); r.Lively = Math.Sqrt(Math.Max(0, sq / soft - (sum / soft) * (sum / soft))); r.Shout = (double)loud / soft;
            }
            else r.Rms = -90;
            // syllables: the tops of the smoothed loudness of the voice's band
            var b = Band(raw, 300, 2500); var ev = Levels(b); var sm = new double[ev.Length];
            for (int i = 0; i < ev.Length; i++) { double t = 0, w = 0; for (int k = -2; k <= 2; k++) if (i + k >= 0 && i + k < ev.Length) { double g = 3 - Math.Abs(k); t += ev[i + k] * g; w += g; } sm[i] = t / w; }
            int syl = 0; double low = 99, high = -99; bool up = true;
            for (int i = 0; i < sm.Length; i++)
            {
                if (!on[i]) { if (up && high - low > 3 && high > thr - 6) syl++; low = 99; high = -99; up = true; continue; }
                if (up) { if (sm[i] < low && high < -98) low = sm[i]; if (low > 98) low = sm[i]; if (sm[i] > high) high = sm[i]; if (high - sm[i] > 2.2) { if (high > thr - 4) syl++; up = false; low = sm[i]; } }
                else { low = Math.Min(low, sm[i]); if (sm[i] - low > 2.2) { up = true; high = sm[i]; } }
            }
            r.Rate = talk > 10 ? syl / (talk * 0.02) : 0;
            // the melody
            const int step = 4; var lo = new float[s.Length / step]; var lp = LowPass(s, 900);
            for (int i = 0; i < lo.Length; i++) lo[i] = lp[i * step];
            var ps = new List<double>(); int voiced = 0, tried = 0;
            for (int i = 0; i < l.Length; i += 2) if (l[i] > thr + 4) { tried++; double p = Pitch(lo, i * HOP, step, 70, 420); if (p > 0) { voiced++; ps.Add(p); } }
            if (ps.Count > 5)
            {
                ps.Sort(); r.Pitch = ps[ps.Count / 2]; double v = 0; int m = 0;
                foreach (var p in ps) { double st = 12 * Math.Log(p / r.Pitch, 2); if (Math.Abs(st) < 11) { v += st * st; m++; } }
                r.Range = Math.Sqrt(v / Math.Max(1, m));
            }
            r.Whisper = tried > 0 ? 1 - (double)voiced / tried : 0;
            var w2 = new StringBuilder();
            for (int i = 0; i < 100; i++) { double t = -90; for (int k = i * l.Length / 100; k <= (i + 1) * l.Length / 100 && k < l.Length; k++) t = Math.Max(t, l[k]); w2.Append((int)Math.Max(0, Math.Min(9, (t + 60) / 6))); }
            r.Wave = w2.ToString();
            return r;
        }
    }
}
