// The recorder's own tests: synthetic voices only, no microphone. Test.exe <empty folder> [words | voice | link | key]
using System;
using System.Collections.Generic;
using System.IO;
using System.Speech.AudioFormat;
using System.Speech.Synthesis;
using System.Threading;

namespace BtfPress
{
    class Moving : System.Windows.Forms.Form
    {
        readonly System.Windows.Forms.Timer t = new System.Windows.Forms.Timer { Interval = 15 }; int n;
        public Moving(bool top = false) { Top = top; DoubleBuffered = true; Text = "press film test"; ClientSize = new System.Drawing.Size(960, 540); StartPosition = System.Windows.Forms.FormStartPosition.Manual; Location = new System.Drawing.Point(30, 30); ShowInTaskbar = false; t.Tick += delegate { n++; Invalidate(); }; t.Start(); }
        protected override bool ShowWithoutActivation { get { return true; } }
        public bool Top; protected override System.Windows.Forms.CreateParams CreateParams { get { var c = base.CreateParams; if (Top) c.ExStyle |= 8; return c; } }      // (TopMost does nothing for a window that is shown without being activated)
        protected override void OnPaint(System.Windows.Forms.PaintEventArgs e) { e.Graphics.Clear(System.Drawing.Color.SteelBlue); e.Graphics.FillEllipse(System.Drawing.Brushes.Gold, n * 5 % 800, 150, 160, 160); }
    }
    static class Test
    {
        static int ok, bad;
        static void Check(string what, bool v, string got) { if (v) ok++; else bad++; Console.WriteLine((v ? "ok   " : "FAIL ") + what + (v ? "" : "") + "  [" + got + "]"); }
        static string dir; static int nr;
        static float[] Say(string ssmlText, string rate, string pitch, double vol, int seed)
        {
            string f = Path.Combine(dir, "say" + (nr++) + ".wav");
            using (var s = new SpeechSynthesizer()) { s.SetOutputToWaveFile(f, new SpeechAudioFormatInfo(44100, AudioBitsPerSample.Sixteen, AudioChannel.Mono)); s.SpeakSsml("<speak version='1.0' xmlns='http://www.w3.org/2001/10/synthesis' xml:lang='en-US'><prosody rate='" + rate + "' pitch='" + pitch + "'>" + ssmlText + "</prosody></speak>"); }
            var x = Dsp.ReadWav(f); File.Delete(f); int a = 0, z = x.Length - 1; while (a < z && Math.Abs(x[a]) < 0.01) a++; while (z > a && Math.Abs(x[z]) < 0.01) z--;
            var r = new Random(seed); int pad = 3000; var o = new float[z - a + 1 + 2 * pad]; for (int i = 0; i < o.Length; i++) o[i] = (float)((i >= pad && i < pad + z - a + 1 ? x[a + i - pad] * vol : 0) + (r.NextDouble() - 0.5) * 0.004);
            return o;
        }
        static float[] Join(params float[][] p) { int n = 0; foreach (var x in p) n += x.Length; var o = new float[n]; int at = 0; foreach (var x in p) { x.CopyTo(o, at); at += x.Length; } return o; }
        static float[] Quiet(double s) { var r = new Random(5); var o = new float[(int)(s * Dsp.RATE)]; for (int i = 0; i < o.Length; i++) o[i] = (float)((r.NextDouble() - 0.5) * 0.004); return o; }
        static double BandDb(float[] s, double lo, double hi) { return Dsp.Db(Dsp.Rms(Dsp.Band(s, lo, hi), 0, s.Length)); }

        static int Main(string[] a)
        {
            dir = a[0]; Directory.CreateDirectory(dir); string part = a.Length > 1 ? a[1] : "all"; double z;
            string[] rates = { "-8%", "+0%", "+10%", "+18%", "-14%" }, pitches = { "+0%", "+8%", "-6%", "+4%", "-9%" };
            if (part == "words" || part == "all") {
            foreach (var word in new[] { "recording", "ka yeut", "roll it", "action" })
            {
                var c = new Cue(); for (int i = 0; i < 3; i++) c.Teach("roll", Say(word, rates[i], pitches[i], 0.8, i));
                int hit = 0, n = 0; double worst = 0;
                for (int i = 0; i < 5; i++) foreach (var v in new[] { 0.35, 0.9 }) { double s = c.Best("roll", Say(word, rates[i], pitches[(i + 2) % 5], v, 40 + i)); worst = Math.Max(worst, s); n++; if (s <= 1) hit++; }
                Check("the word is known again: " + word, hit >= n - 1, hit + "/" + n + " worst " + worst.ToString("0.00"));
                double sc = c.Best("roll", Join(Say("okay I am ready", "+0%", "+0%", 0.8, 3), Say(word, "+5%", "+3%", 0.8, 4))); Check("  at the end of a sentence", sc <= 1, sc.ToString("0.00"));
                int wrong = 0, m = 0; double near = 99; string which = "";
                foreach (var o in new[] { "good morning", "camera", "wait a second", "hello", "where are we", "no", "muldraugh", "over there", "stand still please", "microphone", "what do you think", "yes" }) { double s = c.Best("roll", Say(o, "+0%", "+0%", 0.8, 9)); m++; if (s < near) { near = s; which = o; } if (s <= 1) wrong++; }
                Check("  other words are not it", wrong <= 1, wrong + "/" + m + " nearest " + near.ToString("0.00") + " " + which);
            }
            var t = new Cue(); for (int i = 0; i < 3; i++) { t.Teach("roll", Say("recording", rates[i], pitches[i], 0.8, i)); t.Teach("cut", Say("cut it", rates[i], pitches[i], 0.8, i)); }
            Check("two words are told apart", t.Hear(Say("cut it", "+4%", "+2%", 0.7, 50), out z) == "cut" && t.Hear(Say("recording", "+4%", "+2%", 0.7, 51), out z) == "roll", z.ToString("0.00"));
            string wf = Path.Combine(dir, "w.txt"); t.Save(wf); var t2 = new Cue(); t2.Load(wf); Check("the words come back from the file", t2.Count("roll") == 3 && t2.Count("cut") == 3 && t2.Hear(Say("recording", "+0%", "+2%", 0.7, 52), out z) == "roll", z.ToString("0.00"));

            }
            if (part == "voice" || part == "all") {
            string text = "Good evening. This is Muldraugh, Kentucky, where a fire broke out an hour ago. <break time='900ms'/> The neighbours say they heard a loud bang. Nobody was hurt.";
            var slow = Say(text, "-30%", "+0%", 0.7, 1); var fast = Say(text.Replace("<break time='900ms'/>", ""), "+60%", "+0%", 0.7, 1); var ra = Dsp.Analyse(slow); var rb = Dsp.Analyse(fast);
            Check("fast speech has more syllables a second", rb.Rate > ra.Rate * 1.25 && ra.Rate > 1.5 && rb.Rate < 9, ra.Rate.ToString("0.0") + " / " + rb.Rate.ToString("0.0"));
            Check("the pause is found", ra.Pauses >= 1 && ra.Longest > 0.7 && ra.Longest < 2.5, ra.Pauses + ", " + ra.Longest.ToString("0.00") + " s");
            foreach (var hz in new[] { 98.0, 131.0, 220.0, 311.0 })
            {
                // a buzz like that of the vocal cords, through the mouth's first two tones
                var bz = Quiet(2); double ph0 = 0; for (int i = 0; i < bz.Length; i++) { ph0 += hz / Dsp.RATE; if (ph0 >= 1) { ph0 -= 1; bz[i] += 0.9f; } }
                bz = Dsp.Normal(Dsp.Peak(Dsp.Peak(Dsp.LowPass(bz, 1200), 600, 3, 14), 1100, 4, 10), 0.5); var rp = Dsp.Analyse(Join(Quiet(1), bz, Quiet(1))); Check("the pitch of " + hz, Math.Abs(rp.Pitch - hz) < hz * 0.03, rp.Pitch.ToString("0"));
            }
            Check("share of speech", ra.Talk > 0.6 && ra.Talk <= 1, ra.Talk.ToString("0.00"));
            var q = Dsp.Analyse(Quiet(5)); Check("silence is silence", q.Talk < 0.05 && q.Rate == 0, q.Talk.ToString("0.00"));
            var ld = Dsp.Analyse(Say("This is very loud", "+0%", "+0%", 1.0, 1)); var so = Dsp.Analyse(Say("This is very loud", "+0%", "+0%", 0.1, 1)); Check("loud and soft", ld.Rms - so.Rms > 15, ld.Rms.ToString("0") + " / " + so.Rms.ToString("0"));
            var stutter = new System.Text.StringBuilder(); Check("a wave of 100 steps", ra.Wave.Length == 100, ra.Wave);

            foreach (var id in Dsp.FILTERS) { var f = Dsp.Filter(id, slow); float pk = 0; bool nan = false; foreach (var v in f) { pk = Math.Max(pk, Math.Abs(v)); nan |= float.IsNaN(v); } Dsp.WriteWav(Path.Combine(dir, "filter_" + id + ".wav"), f); Check("filter " + id, f.Length == slow.Length && !nan && pk > 0.5 && pk <= 0.9, "peak " + pk.ToString("0.00") + ", 300-3000 " + BandDb(f, 300, 3000).ToString("0") + ", above 5000 " + BandDb(f, 5000, 12000).ToString("0")); }
            var ph = Dsp.Filter("phone", slow); var st = Dsp.Filter("studio", slow); Check("a phone has no treble", BandDb(ph, 5000, 12000) - BandDb(ph, 300, 3000) < BandDb(st, 5000, 12000) - BandDb(st, 300, 3000) - 6, "");

            }
            if (part == "link" || part == "all") {
            // the whole way: the game's file in, the recorder's file out
            string press = Path.Combine(dir, "press"); Directory.CreateDirectory(Path.Combine(press, "takes"));
            var lesson = Join(Quiet(0.8), Say("recording", rates[0], pitches[0], 0.8, 1), Quiet(0.8), Say("recording", rates[1], pitches[1], 0.8, 2), Quiet(0.8), Say("recording", rates[2], pitches[2], 0.8, 3), Quiet(1.0), Say("good morning", "+0%", "+0%", 0.8, 5), Quiet(0.8), Say("recording", "+5%", "+2%", 0.8, 6), Quiet(0.6), Say("This is Triple N with the evening news from Muldraugh.", "+0%", "+0%", 0.8, 7), Quiet(6));
            string lw = Path.Combine(dir, "lesson.wav"); Dsp.WriteWav(lw, lesson);
            var r = new Recorder(new WavSource(lw)) { FixedDir = press }; r.Out.Mute = true; int cmdN = 0; string cmds = "";
            Action<string, string, string> desk = (mic, key, take) => File.WriteAllText(Path.Combine(press, "desk.txt"), "beat=" + Recorder.Now() + "\nmic=" + mic + "\nkey=" + key + "\ntake=" + take + "\nvol=50\n" + cmds + "end=1\n");
            Action<string> cmd = x => { cmdN++; cmds = "cmd=" + cmdN + "|" + x + "\n"; };
            desk("off", "0", ""); r.Start(); Thread.Sleep(200); Check("the microphone stays shut", !r.Source.IsOpen && r.Linked, r.Mode);
            cmd("learn|roll"); DateTime t0 = DateTime.UtcNow; Func<double> el = () => (DateTime.UtcNow - t0).TotalSeconds;
            while (el() < 9 && !(r.Words.Count("roll") == 3 && r.Learning == "")) { desk("cue", "0", ""); Thread.Sleep(60); } Check("three times taught", r.Words.Count("roll") == 3, r.Words.Count("roll") + " after " + el().ToString("0.0") + " s");
            while (el() < 16 && r.CueN == 0) { desk("cue", "1", ""); Thread.Sleep(60); } Check("the cue is heard, the greeting is not", r.CueN == 1 && r.MissN == 1, "cue " + r.CueN + ", miss " + r.MissN);
            double at = el(); while (el() < at + 3.2) { desk("rec", "0", "t1"); Thread.Sleep(60); } Check("it records", r.Mode == "rec" && r.Len > 2.5, r.Len.ToString("0.0"));
            while (el() < at + 5 && r.Ready != "t1") { desk("off", "0", ""); Thread.Sleep(60); } var an = Recorder.ReadLines(Path.Combine(press, "takes", "t1.txt")); Check("the take and what the voice did", File.Exists(Path.Combine(press, "takes", "t1.wav")) && an != null && double.Parse(an["talk"][0], System.Globalization.CultureInfo.InvariantCulture) > 0.3, an == null ? "none" : an["talk"][0] + ", rate " + an["rate"][0]);
            cmd("play|t1|tv"); bool played = false; at = el(); while (el() < at + 3 && !played) { desk("off", "0", ""); Thread.Sleep(40); var s = Recorder.ReadLines(Path.Combine(press, "recorder.txt")); played = s != null && s["play"][0] == "t1"; } Check("it plays through the filter", played && File.Exists(Path.Combine(press, "takes", "t1_tv.wav")), "");
            cmd("play|..\\..\\x|tv"); desk("off", "0", ""); Thread.Sleep(150); Check("no name leads out of the folder", !Recorder.Plain("..\\x") && !Recorder.Plain("a/b") && Recorder.Plain("t1_a"), r.Error);
            desk("cue", "1", ""); Thread.Sleep(300); bool was = r.Source.IsOpen; Thread.Sleep(Recorder.ALIVE_MS + 400); Check("the game is gone: the microphone shuts", was && !r.Source.IsOpen && !r.Linked, r.Mode); r.Stop();
            }
            if (part == "key" || part == "all") {
            // nothing taught: the word is said with the key held and the key let go at its last sound; the report's first short sentence is no "cut"
            string press = Path.Combine(dir, "pkey"); Directory.CreateDirectory(Path.Combine(press, "takes"));
            var word = Say("recording", "+0%", "+0%", 0.8, 1); var hello = Say("Good afternoon.", "+0%", "+0%", 0.8, 2); var end = Say("cut it", "+0%", "+0%", 0.8, 3);
            string kw = Path.Combine(dir, "key.wav"); Dsp.WriteWav(kw, Join(Quiet(0.6), word, Quiet(2), hello, Quiet(1.2), end, Quiet(1.5)));
            var r = new Recorder(new WavSource(kw)) { FixedDir = press }; r.Out.Mute = true; double w1 = 0.6 + (double)word.Length / Dsp.RATE, w2 = w1 + 2 + (double)hello.Length / Dsp.RATE;
            Action<string, string, string> desk = (mic, key, take) => File.WriteAllText(Path.Combine(press, "desk.txt"), "beat=" + Recorder.Now() + "\nmic=" + mic + "\nkey=" + key + "\ntake=" + take + "\nvol=50\nend=1\n");
            desk("off", "0", ""); r.Start(); Thread.Sleep(200); while (!r.Source.IsOpen) { desk("cue", "1", ""); Thread.Sleep(30); }
            DateTime t0 = DateTime.UtcNow; Func<double> el = () => (DateTime.UtcNow - t0).TotalSeconds;
            while (el() < w1) { desk("cue", "1", ""); Thread.Sleep(40); } while (el() < w1 + 0.7) { desk("cue", "0", ""); Thread.Sleep(40); }
            Check("the word counts though the key is up before its end", r.CueN == 1, "cue " + r.CueN + ", miss " + r.MissN);
            while (el() < w2 + 0.6) { desk("rec", "0", "k1"); Thread.Sleep(40); } Check("a short sentence without the key does not cut", r.CutN == 0 && r.Said >= 2, "cut " + r.CutN + ", said " + r.Said);
            while (el() < w2 + 4 && r.CutN == 0) { desk("rec", "1", "k1"); Thread.Sleep(40); } Check("with the key it does", r.CutN == 1, "cut " + r.CutN); r.Stop();
            }
            if (part == "desk" || part == "all") {
            // the way for a full screen game: the screen itself is looked at, here only where a small window of the test lies on top
            IntPtr hw = IntPtr.Zero; var ui = new Thread(() => { var form = new Moving(true); form.Show(); hw = form.Handle; System.Windows.Forms.Application.Run(form); }); ui.SetApartmentState(ApartmentState.STA); ui.IsBackground = true; ui.Start(); while (hw == IntPtr.Zero) Thread.Sleep(20); Thread.Sleep(400);
            Film.Test = hw; Film.Force = true; string to = Path.Combine(dir, "desk_film.mp4"); var f = new Film(to, View.Parse("100|60|640|360|960|540")); f.Start(); Thread.Sleep(4000); f.Stop(); bool done = f.Wait(4000); Film.Force = false; Film.Test = IntPtr.Zero; double pic = 0, snd;
            // something lies over it: not one picture is taken
            Film.Test = hw; Film.Force = true; IntPtr lid = IntPtr.Zero; var ui2 = new Thread(() => { var form = new Moving(true); form.Show(); lid = form.Handle; System.Windows.Forms.Application.Run(form); }); ui2.SetApartmentState(ApartmentState.STA); ui2.IsBackground = true; ui2.Start(); while (lid == IntPtr.Zero) Thread.Sleep(20); Thread.Sleep(300);
            var g = new Film(Path.Combine(dir, "lid_film.mp4"), View.Parse("100|60|640|360|960|540")); g.Start(); Thread.Sleep(1200); g.Stop(); g.Wait(3000); Film.Force = false; Film.Test = IntPtr.Zero; Check("nothing is taken of what lies over the game", g.Real == 0 && g.Error == "nopicture" && !File.Exists(Path.Combine(dir, "lid_film.mp4")), g.Real + " taken, " + g.Error);
            int n = File.Exists(to) ? Mf.Count(to, out pic, out snd) : 0; Check("the screen is filmed", done && f.Full && n > 90 && f.Shown > 80, f.Error + " full " + f.Full + ", " + n + " pictures, " + f.Real + " taken, " + f.Shown + " different, " + pic.ToString("0.00") + " s");
            }
            if (part == "film" || part == "all") {
            // a window that moves stands for the game: picture and voice of a take end up in one film
            string press = Path.Combine(dir, "pfilm"); if (Directory.Exists(press)) Directory.Delete(press, true); Directory.CreateDirectory(Path.Combine(press, "takes")); string fw = Path.Combine(dir, "film.wav"); Dsp.WriteWav(fw, Join(Quiet(0.5), Say("This is a report from the middle of the town. Nobody here knows what is going on.", "+0%", "+0%", 0.8, 4), Quiet(20)));
            Check("a viewfinder that makes no sense is none", View.Parse("0|0|100|50|1600|900") == null && View.Parse("900|0|1000|500|1600|900") == null && View.Parse("a|0|1|1|1|1") == null && View.Parse("") == null && View.Parse("160|90|1280|720|1600|900") != null, "");
            IntPtr hw = IntPtr.Zero; System.Windows.Forms.Form form = null; var ui = new Thread(() => { form = new Moving(); form.Show(); hw = form.Handle; System.Windows.Forms.Application.Run(form); }); ui.SetApartmentState(ApartmentState.STA); ui.IsBackground = true; ui.Start(); while (hw == IntPtr.Zero) Thread.Sleep(20); Thread.Sleep(300);
            Film.Test = hw; Film.Quiet = true; var r = new Recorder(new WavSource(fw)) { FixedDir = press }; r.Out.Mute = true; int cmdN = 0; string cmds = "", view = "view=100|60|640|360|960|540\n";
            Action<string, string> desk = (mic, take) => File.WriteAllText(Path.Combine(press, "desk.txt"), "beat=" + Recorder.Now() + "\nmic=" + mic + "\nkey=0\ntake=" + take + "\nvol=50\n" + view + cmds + "end=1\n");
            Action<string> cmd = x => { cmdN++; cmds = "cmd=" + cmdN + "|" + x + "\n"; }; Action<double, Func<bool>> until = (s, f) => { var t0 = DateTime.UtcNow; while ((DateTime.UtcNow - t0).TotalSeconds < s && !f()) { desk("off", ""); Thread.Sleep(40); } };
            Action<string, double> take2 = (id, s) => { var t0 = DateTime.UtcNow; while ((DateTime.UtcNow - t0).TotalSeconds < 0.4) { desk("cue", ""); Thread.Sleep(40); } while ((DateTime.UtcNow - t0).TotalSeconds < 0.4 + s) { desk("rec", id); Thread.Sleep(40); } until(5, () => r.Ready == id); };
            Func<string, string> tf = n => Path.Combine(press, "takes", n), ff = n => Path.Combine(press, "films", n); double pic, snd;
            desk("off", ""); r.Start(); Thread.Sleep(200); take2("f1", 3.5); var an = Recorder.ReadLines(tf("f1.txt")); bool has = an != null && an.ContainsKey("film") && File.Exists(tf("f1_film.mp4"));
            Check("the picture is there and says how large", has && an["filmw"][0] == "640" && an["filmh"][0] == "360", r.FilmErr + " " + r.Error); int pn = has ? Mf.Count(tf("f1_film.mp4"), out pic, out snd) : 0; Check("24 pictures a second", pn > 3.3 * 24 && pn < 4.2 * 24, pn.ToString());
            cmd("watch|f1|tv"); until(4, () => File.Exists(tf("f1_watch_tv.mp4"))); double len = double.Parse(an["len"][0], System.Globalization.CultureInfo.InvariantCulture); pic = snd = 0; if (File.Exists(tf("f1_watch_tv.mp4"))) Mf.Count(tf("f1_watch_tv.mp4"), out pic, out snd);
            Check("to look at: voice and picture end together", Math.Abs(pic - snd) < 0.12 && Math.Abs(snd - len) < 0.2 && len > 3, pic.ToString("0.00") + " " + snd.ToString("0.00") + " " + len.ToString("0.00") + " " + r.FilmErr);
            cmd("send|f1|radio"); until(4, () => r.Made == "f1_radio"); Check("sent: a finished film, the raw one is gone", File.Exists(ff("f1_radio.mp4")) && !File.Exists(tf("f1_film.mp4")), r.FilmErr + " " + r.Error);
            cmd("film|0"); until(0.4, () => false); take2("f2", 1.5); Check("switched off: the voice alone", !File.Exists(tf("f2_film.mp4")) && File.Exists(tf("f2.wav")) && !Recorder.ReadLines(tf("f2.txt")).ContainsKey("film") && File.ReadAllText(Path.Combine(press, "film.txt")) == "0", "");
            cmd("film|1"); until(0.4, () => false); take2("f3", 1.5); cmd("drop|f3"); until(1, () => !File.Exists(tf("f3_film.mp4"))); Check("thrown away with its picture", !File.Exists(tf("f3_film.mp4")) && !File.Exists(tf("f3.wav")) && !File.Exists(tf("f1_watch_tv.mp4")), "");
            Film.Test = IntPtr.Zero; Film.Pid = 1; take2("f4", 1.5); Check("no game to be seen: the voice all the same", r.FilmErr == "nogame" && File.Exists(tf("f4.wav")) && !File.Exists(tf("f4_film.mp4")), r.FilmErr); r.Stop();
            }
            if (part == "sharp" || part == "all") {
            // a busy picture (small patches that all move their own way) stays as good as a still one, at both sizes a viewfinder has
            foreach (var size in new[] { new[] { 1152, 648 }, new[] { 1920, 1080 } })
            {
                int w = size[0], h = size[1], N = 48; string to = Path.Combine(dir, "sharp" + w + ".mp4"); if (File.Exists(to)) File.Delete(to); var ran = new Random(2); var seed = new byte[256 * 256]; ran.NextBytes(seed);
                Func<int, byte[]> pic = n =>
                {
                    var o = new byte[w * h * 3 / 2]; for (int i = w * h; i < o.Length; i++) o[i] = 128; int m = Math.Max(0, n - 16);
                    for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int k = (x / 48 * 7 + y / 48 * 13) % 9 - 4, u = x + k * m, v = y + (k * k % 5 - 2) * m; o[y * w + x] = (byte)(60 + (seed[((v >> 3) & 255) * 256 + ((u >> 3) & 255)] >> 1) + ((u ^ v) & 7) * 3); }
                    return o;
                };
                Mf.Up(); IntPtr f = Mf.Writer(to); uint st = Mf.Picture(f, w, h, Film.FPS, true); Mf.Begin(f); for (int n = 0; n < N; n++) { var o = pic(n); long at = (long)n * 10000000 / Film.FPS; Mf.Write(f, st, o, o.Length, at, 10000000 / Film.FPS); } Mf.End(f); Com.Drop(ref f);
                double low = 99, still = 0; int seen = 0; Mf.Decode(to, w, h, (n, got) => { seen++; var o = pic(n); double e = 0; for (int i = 0; i < w * h; i++) { int d = got[i] - o[i]; e += d * d; } double q = 10 * Math.Log10(255.0 * 255 * w * h / Math.Max(1, e)); if (n < 16) still = Math.Max(still, q); low = Math.Min(low, q); });
                Check("a busy picture is as sharp as a still one, " + w + "x" + h, seen == N && low > 38 && still - low < 6, seen + " pictures, still " + still.ToString("0.0") + ", worst " + low.ToString("0.0") + " dB, " + (new FileInfo(to).Length * 8 / 1e6 / 2).ToString("0.0") + " Mbit/s");
            }
            }
            Console.WriteLine(ok + " passed, " + bad + " failed"); return bad;
        }
    }
}
