// Before The Fall, press recorder: hearing the one word the cameraman waits for ("record", "kayit", whatever was taught).
// No dictionary and no internet: the player says the word three times, and what is said later is laid against that.
// Only the shape of the sound is kept (12 numbers for every hundredth of a second), never the recording.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace BtfPress
{
    public class Cue
    {
        const int DIV = 4, RATE = Dsp.RATE / DIV, WIN = 276, HOP = 110, FFT = 512, MEL = 22, CEP = 12;
        static readonly CultureInfo C = CultureInfo.InvariantCulture;
        public readonly Dictionary<string, List<float[][]>> Words = new Dictionary<string, List<float[][]>>();
        readonly Dictionary<string, double> own = new Dictionary<string, double>();

        static readonly double[][] bank = Bank();
        static double Mel(double hz) { return 2595 * Math.Log10(1 + hz / 700); }
        static double[][] Bank()
        {
            var b = new double[MEL][]; double a = Mel(120), z = Mel(5000);
            Func<int, double> bin = i => 700 * (Math.Pow(10, (a + (z - a) * i / (MEL + 1)) / 2595) - 1) * FFT / RATE;
            for (int m = 0; m < MEL; m++)
            {
                b[m] = new double[FFT / 2]; double l = bin(m), c = bin(m + 1), r = bin(m + 2);
                for (int k = 0; k < FFT / 2; k++) b[m][k] = k < l || k > r ? 0 : (k <= c ? (k - l) / (c - l) : (r - k) / (r - c));
            }
            return b;
        }
        static void Fft(double[] re, double[] im)
        {
            int n = re.Length;
            for (int i = 1, j = 0; i < n; i++) { int bit = n >> 1; for (; (j & bit) != 0; bit >>= 1) j ^= bit; j ^= bit; if (i < j) { double t = re[i]; re[i] = re[j]; re[j] = t; t = im[i]; im[i] = im[j]; im[j] = t; } }
            for (int len = 2; len <= n; len <<= 1)
            {
                double ang = -2 * Math.PI / len, wr = Math.Cos(ang), wi = Math.Sin(ang);
                for (int i = 0; i < n; i += len)
                {
                    double cr = 1, ci = 0;
                    for (int k = 0; k < len / 2; k++)
                    {
                        int a = i + k, b = a + len / 2; double xr = re[b] * cr - im[b] * ci, xi = re[b] * ci + im[b] * cr;
                        re[b] = re[a] - xr; im[b] = im[a] - xi; re[a] += xr; im[a] += xi;
                        double t = cr * wr - ci * wi; ci = cr * wi + ci * wr; cr = t;
                    }
                }
            }
        }

        // the shape of the sound: one row every 10 ms, the average taken out (the room, the microphone)
        public static float[][] Shape(float[] s44)
        {
            var lp = Dsp.LowPass(Dsp.LowPass(s44, 4900), 4900); var s = new float[lp.Length / DIV];
            for (int i = 0; i < s.Length; i++) s[i] = lp[i * DIV];
            int n = Math.Max(0, (s.Length - WIN) / HOP + 1); var o = new float[n][]; var mean = new double[CEP];
            var re = new double[FFT]; var im = new double[FFT]; var all = new double[n][]; var loud = new double[n]; double top = 0;
            for (int f = 0; f < n; f++)
            {
                Array.Clear(re, 0, FFT); Array.Clear(im, 0, FFT);
                for (int k = 0; k < WIN; k++) { int at = f * HOP + k; double x = s[at] - 0.95 * (at > 0 ? s[at - 1] : 0); re[k] = x * (0.54 - 0.46 * Math.Cos(2 * Math.PI * k / (WIN - 1))); }
                Fft(re, im);
                all[f] = new double[MEL];
                for (int m = 0; m < MEL; m++) { double e = 0; for (int k = 1; k < FFT / 2; k++) e += bank[m][k] * (re[k] * re[k] + im[k] * im[k]); all[f][m] = e; loud[f] += e; top = Math.Max(top, e); }
            }
            // the quiet before and after the word goes, and what is far below its loudest part counts as the same silence, so
            // a word said softly in a noisy room looks like the same word said aloud
            double most = 0; foreach (var v in loud) most = Math.Max(most, v);
            int from = 0, to = n - 1; while (from < to && loud[from] < most * 1e-3) from++; while (to > from && loud[to] < most * 1e-3) to--;
            n = Math.Max(0, to - from + 1); o = new float[n][]; var le = new double[MEL]; int spoken = 0;
            for (int f = 0; f < n; f++)
            {
                for (int m = 0; m < MEL; m++) le[m] = Math.Log(Math.Max(all[from + f][m], top * 3e-4) + 1e-9);
                bool voice = loud[from + f] > most * 3e-3; if (voice) spoken++;
                o[f] = new float[CEP];
                for (int c = 0; c < CEP; c++)
                {
                    double v = 0; for (int m = 0; m < MEL; m++) v += le[m] * Math.Cos(Math.PI * (c + 1) * (m + 0.5) / MEL);
                    v *= (1 + 11 * Math.Sin(Math.PI * (c + 1) / 22)) / MEL; o[f][c] = (float)v; if (voice) mean[c] += v;
                }
            }
            for (int f = 0; f < n; f++) for (int c = 0; c < CEP; c++) o[f][c] -= (float)(mean[c] / Math.Max(1, spoken));
            return o;
        }

        static double Dist(float[] a, float[] b) { double d = 0; for (int i = 0; i < CEP; i++) { double x = a[i] - b[i]; d += x * x; } return Math.Sqrt(d); }

        // how far the word t is from the best stretch of u (the word may stand at the end of a sentence)
        public static double Match(float[][] t, float[][] u)
        {
            int n = t.Length, m = u.Length; if (n < 8 || m < 8) return 99;
            const double BIG = 1e9; var p1 = new double[m]; var p2 = new double[m]; var cur = new double[m];
            for (int j = 0; j < m; j++) { p1[j] = Dist(t[0], u[j]); p2[j] = BIG; }
            for (int i = 1; i < n; i++)
            {
                for (int j = 0; j < m; j++)
                {
                    double d = Dist(t[i], u[j]);
                    double best = j >= 1 ? p1[j - 1] : BIG;                          // one step each
                    if (j >= 2) best = Math.Min(best, p1[j - 2] + 0.6 * d);           // said faster
                    if (j >= 1 && i >= 2) best = Math.Min(best, p2[j - 1] + 0.6 * d); // said slower
                    cur[j] = best >= BIG ? BIG : best + d;
                }
                var x = p2; p2 = p1; p1 = cur; cur = x;
            }
            double r = BIG; for (int j = 0; j < m; j++) r = Math.Min(r, p1[j]);
            return r / n;
        }

        public int Count(string w) { return Words.ContainsKey(w) ? Words[w].Count : 0; }
        public void Teach(string w, float[] s)
        {
            if (!Words.ContainsKey(w)) Words[w] = new List<float[][]>();
            Words[w].Add(Shape(s)); if (Words[w].Count > 5) Words[w].RemoveAt(0);
            own.Remove(w);
        }
        public void Forget(string w) { Words.Remove(w); own.Remove(w); }

        // how much the player's own sayings of the word differ from each other: what is still the same word
        double Own(string w)
        {
            double v; if (own.TryGetValue(w, out v)) return v;
            var l = Words[w]; double sum = 0; int n = 0;
            for (int i = 0; i < l.Count; i++) for (int j = 0; j < l.Count; j++) if (i != j) { sum += Match(l[i], l[j]); n++; }
            v = n > 0 ? sum / n : 1.2; own[w] = v; return v;
        }
        public double Score(string w, float[][] u)      // under 1: that was the word
        {
            if (Count(w) == 0) return 99;
            var d = new List<double>(); foreach (var t in Words[w]) d.Add(Match(t, u));
            d.Sort(); double two = d.Count > 1 ? (d[0] + d[1]) / 2 : d[0];
            return two / Math.Max(1.0, Math.Min(2.6, Own(w) * 1.6));
        }
        // the whole saying, or only its end: "okay, I'm ready... record"
        public double Best(string w, float[] s)
        {
            double x = Score(w, Shape(s)); if (Count(w) == 0) return x;
            int n = 0; foreach (var t in Words[w]) n = Math.Max(n, t.Length);
            int tail = (int)((n * 0.01 * 1.25 + 0.2) * Dsp.RATE); if (tail >= s.Length * 0.85) return x;
            var e = new float[tail]; Array.Copy(s, s.Length - tail, e, 0, tail); return Math.Min(x, Score(w, Shape(e)));
        }
        // the word that was said, or null
        public string Hear(float[] s, out double score)
        {
            string best = null; score = 99;
            foreach (var w in Words.Keys) { double x = Best(w, s); if (x < score) { score = x; best = w; } }
            return score <= 1 ? best : null;
        }

        public void Save(string path)
        {
            var b = new StringBuilder();
            foreach (var w in Words) foreach (var t in w.Value)
            {
                b.Append(w.Key).Append(' ').Append(t.Length);
                foreach (var f in t) foreach (var v in f) b.Append(' ').Append(v.ToString("0.##", C));
                b.Append('\n');
            }
            File.WriteAllText(path, b.ToString());
        }
        public void Load(string path)
        {
            Words.Clear(); own.Clear(); if (!File.Exists(path)) return;
            foreach (var line in File.ReadAllLines(path))
            {
                var p = line.Split(' '); int n; if (p.Length < 3 || !int.TryParse(p[1], out n) || p.Length != 2 + n * CEP) continue;
                var t = new float[n][]; for (int i = 0; i < n; i++) { t[i] = new float[CEP]; for (int c = 0; c < CEP; c++) t[i][c] = float.Parse(p[2 + i * CEP + c], C); }
                if (!Words.ContainsKey(p[0])) Words[p[0]] = new List<float[][]>(); Words[p[0]].Add(t);
            }
        }
    }

    // cuts what the microphone hears into sayings: from the first loud frame to 350 ms of quiet
    public class Sayings
    {
        const int HOP = Dsp.RATE / 50;
        readonly List<float> keep = new List<float>(); readonly Queue<float[]> before = new Queue<float[]>();
        readonly float[] frame = new float[HOP]; int fill, quiet, loud; double floor = -55; bool on;
        public double Level = -90; public bool Voice { get { return on; } }
        public Action<float[]> Said;

        public void Feed(float[] s, int n)
        {
            for (int i = 0; i < n; i++) { frame[fill++] = s[i]; if (fill == HOP) { fill = 0; Step(); } }
        }
        void Step()
        {
            double db = Dsp.Db(Dsp.Rms(frame, 0, HOP)); Level = db > Level ? db : Level + (db - Level) * 0.25;
            if (db < floor) floor += (db - floor) * 0.3; else if (!on) floor += Math.Min(0.25, (db - floor) * 0.02);
            floor = Math.Max(-80, Math.Min(-30, floor));
            bool hot = db > Math.Max(floor + 12, -46); var copy = (float[])frame.Clone();
            if (!on)
            {
                before.Enqueue(copy); if (before.Count > 8) before.Dequeue();
                loud = hot ? loud + 1 : 0;
                if (loud >= 3) { on = true; quiet = 0; keep.Clear(); foreach (var f in before) keep.AddRange(f); before.Clear(); }
                return;
            }
            keep.AddRange(copy); quiet = hot ? 0 : quiet + 1;
            if (quiet >= 17 || keep.Count > Dsp.RATE * 8)
            {
                on = false; loud = 0; int cut = Math.Max(0, (quiet - 5) * HOP);
                var s = keep.GetRange(0, Math.Max(0, keep.Count - cut)).ToArray(); keep.Clear();
                if (Said != null) Said(s);
            }
        }
        public void Reset() { on = false; loud = quiet = fill = 0; keep.Clear(); before.Clear(); Level = -90; }
    }
}
