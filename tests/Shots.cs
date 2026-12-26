// Pictures of the window in all its states, for the page of the project. Nothing is shown on the screen and no microphone
// is opened: the window is painted into a picture. Shots.exe <folder> [scale]
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace BtfPress
{
    static class Shots
    {
        const BindingFlags ALL = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
        static readonly MethodInfo paint = typeof(Control).GetMethod("OnPaint", ALL);
        static void Do(object o, string name, params object[] a) { o.GetType().GetMethod(name, ALL).Invoke(o, a); }
        static object Get(object o, string name) { return o.GetType().GetField(name, ALL).GetValue(o); }
        static void Put(object o, string name, object v) { o.GetType().GetField(name, ALL).SetValue(o, v); }

        static void Save(MainWindow w, string file)
        {
            int listing = (int)Get(w, "listing"); var reports = (Report[])Get(w, "reports");
            using (var all = new Bitmap(w.ClientSize.Width, w.ClientSize.Height)) using (var g = Graphics.FromImage(all))
            {
                paint.Invoke(w, new object[] { new PaintEventArgs(g, w.ClientRectangle) });
                foreach (Control c in w.Controls)
                {
                    if (c is Report && Array.IndexOf(reports, (Report)c) >= listing) continue;
                    using (var one = new Bitmap(c.Width, c.Height)) { using (var h = Graphics.FromImage(one)) paint.Invoke(c, new object[] { new PaintEventArgs(h, c.ClientRectangle) }); g.DrawImageUnscaled(one, c.Location); }
                }
                all.Save(file, ImageFormat.Png);
            }
        }

        [STAThread] static void Main(string[] a)
        {
            string to = Path.GetFullPath(a[0]); float k = a.Length > 1 ? float.Parse(a[1], CultureInfo.InvariantCulture) : 1; string press = Path.Combine(Path.GetTempPath(), "btf_press_shots");
            foreach (var d in new[] { "takes", "films" }) Directory.CreateDirectory(Path.Combine(press, d));
            int n = 0; foreach (var f in new[] { "s1_studio|0:41", "s2_radio|1:12", "s3_tv|2:24" })
            {
                var p = f.Split('|'); var t = p[1].Split(':'); string mp4 = Path.Combine(press, "films", p[0] + ".mp4"); File.WriteAllText(mp4, ""); File.SetLastWriteTime(mp4, new DateTime(1993, 7, 4, 13, 8, 0).AddHours(5 * n++));
                File.WriteAllText(Path.Combine(press, "takes", p[0].Split('_')[0] + ".txt"), "len=" + (int.Parse(t[0]) * 60 + int.Parse(t[1])) + "\nend=1\n");
            }
            foreach (var lang in new[] { "EN", "TR" }) foreach (var state in new[] { "waiting", "idle", "listening", "learning", "recording", "loud", "nomic" })
            {
                var mic = new Mic(); var r = new Recorder(mic) { Lang = lang, Linked = state != "waiting", Mode = state == "listening" ? "cue" : state == "recording" || state == "loud" ? "rec" : "off", Learning = state == "learning" ? "cut" : "", Error = state == "nomic" ? "nomic" : "", Len = 27.4 };
                if (state != "waiting") r.Dir = press; if (state != "waiting" && state != "learning") for (int i = 0; i < 3; i++) r.Words.Teach("roll", Tone(i)); else if (state == "learning") for (int i = 0; i < 4; i++) r.Words.Teach(i < 3 ? "roll" : "cut", Tone(i));
                if (r.Mode == "rec") { r.LoudAt = state == "loud" ? Recorder.Now() : 0; Put(r, "film", new Film("", null)); }
                using (var w = new MainWindow(r, mic))
                {
                    ((Timer)Get(w, "clock")).Stop(); Do(w, "Fit", k); var ran = new Random(3); double v = 0;
                    for (int i = 0; i < 120; i++) { double say = Math.Sin(i * 0.23) + Math.Sin(i * 0.081 + 1) > -0.5 ? 1 : 0; v += ((ran.NextDouble() * 6 + 3.2) * say - v) * 0.75; r.Level = state == "loud" && i > 100 ? 9.8 : v; Do(w, "Turn"); }
                    if (state != "waiting") { Put(w, "listed", DateTime.MinValue); Do(w, "List"); }
                    while (Environment.TickCount / 500 % 2 != 0) System.Threading.Thread.Sleep(10);        // (the red light is on)
                    Save(w, Path.Combine(to, state + "_" + lang.ToLowerInvariant() + ".png"));
                }
            }
            Directory.Delete(press, true);
        }
        // something a word can be made of
        static float[] Tone(int k) { var s = new float[Dsp.RATE / 2]; for (int i = 0; i < s.Length; i++) s[i] = (float)(0.4 * Math.Sin(i * (0.03 + 0.004 * k) * (1 + i / 40000.0))); return s; }
    }
}
