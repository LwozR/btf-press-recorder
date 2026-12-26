// Before The Fall, press recorder: the program beside the game. The game cannot give a mod the sound of the microphone,
// only how loud it is; this program does the recording and the two talk through two small files in the mod's own storage
// folder (Zomboid\mod_storage\<mod>\press):
//   desk.txt      written by the game: mic=off|cue|rec, key=0|1 (the talk key), take=<id>, vol=<0..100>, view=<x|y|w|h|sw|sh>
//                 (where the viewfinder is on the screen), cmd=<n>|verb|a|b, beat, end=1
//   recorder.txt  written here: beat, mic, level, voice, cue and cut (how often the words were heard), miss, len, ready, play, done,
//                 film=on|off|rec, filmerr, made=<the film that was finished last>, end=1
//   takes\        <id>.wav, <id>_<filter>.wav, <id>.txt (what the voice did), <id>_film.mp4 (the picture alone, until the report is sent)
//   films\        <id>_<filter>.mp4: the finished reports, picture and voice
//   words.txt     the taught words, as numbers;  film.txt  is the picture filmed too?  mic.txt  the microphone that was chosen
// The microphone is open only while the game asks for it (cue, rec) and lives (its beat is younger than ALIVE_MS). The
// picture is taken only while a report is recorded, and only of the game (Film.cs).
// Nothing leaves the computer: there is no network code in here.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace BtfPress
{
    public class Recorder
    {
        public const int ALIVE_MS = 4000, MAX_S = 300;
        static readonly CultureInfo C = CultureInfo.InvariantCulture;
        public ISource Source; public readonly Player Out = new Player(); public readonly Cue Words = new Cue(); readonly Sayings ear = new Sayings();
        public string Dir, FixedDir, Mode = "off", Lang = "", Error = "", Ready = "", Learning = "", Playing = "";
        public bool Linked; public double Level, Len; public long LoudAt; public int CueN, CutN, MissN, Said;
        volatile bool quit; Thread thread; string take = ""; int done; bool key; long keyAt; double vol = 1; long lookAt, linkAt, stateAt;
        readonly List<float> rec = new List<float>(); int cutAt = -1; readonly float[] chunk = new float[1764];
        readonly Queue<Action> work = new Queue<Action>();
        public bool FilmOn = true; public string FilmErr = "", Made = ""; Film film; double voiceAt = -1; public bool Filming { get { return film != null; } }

        public static long Now() { return (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds; }
        public Recorder(ISource src) { Source = src; ear.Said = Heard; }

        // the newest desk.txt of any version of the mod
        static string Find()
        {
            string best = null; DateTime bt = DateTime.MinValue;
            try
            {
                string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Zomboid", "mod_storage");
                if (Directory.Exists(root)) foreach (var d in Directory.GetDirectories(root, "beforethefall*"))
                {
                    string f = Path.Combine(d, "press", "desk.txt"); if (!File.Exists(f)) continue;
                    var t = File.GetLastWriteTimeUtc(f); if (t > bt) { bt = t; best = Path.Combine(d, "press"); }
                }
            }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
            return best;
        }

        public static Dictionary<string, List<string>> ReadLines(string path)
        {
            try
            {
                string t; using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var r = new StreamReader(f)) t = r.ReadToEnd();
                var o = new Dictionary<string, List<string>>();
                foreach (var line in t.Replace("\r", "").Split('\n')) { int i = line.IndexOf('='); if (i < 1) continue; string k = line.Substring(0, i); if (!o.ContainsKey(k)) o[k] = new List<string>(); o[k].Add(line.Substring(i + 1)); }
                return o.ContainsKey("end") ? o : null;        // a file still being written has no end
            }
            catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; }
        }
        static string One(Dictionary<string, List<string>> d, string k, string v) { return d.ContainsKey(k) ? d[k][0] : v; }
        // names out of a file become parts of a path: letters, digits, _ and - only
        public static bool Plain(string s) { if (string.IsNullOrEmpty(s) || s.Length > 40) return false; foreach (char c in s) if (!(c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == '_' || c == '-')) return false; return true; }
        string TakeFile(string id, string end) { return Path.Combine(Dir, "takes", id + end); }

        public void Start() { thread = new Thread(Loop) { IsBackground = true, Priority = ThreadPriority.AboveNormal }; thread.Start(); var w = new Thread(Works) { IsBackground = true }; w.Start(); }
        public void Stop() { quit = true; if (thread != null) thread.Join(2000); }

        // the slow things (filters, files), one after the other, off the recording's thread
        void Works()
        {
            while (!quit)
            {
                Action a = null; lock (work) if (work.Count > 0) a = work.Dequeue();
                if (a == null) { Thread.Sleep(15); continue; }
                try { a(); } catch (Exception e) { Error = e.GetType().Name; }
            }
        }
        void Later(Action a) { lock (work) work.Enqueue(a); }

        void Loop()
        {
            while (!quit)
            {
                long now = Now();
                try
                {
                    if (now - linkAt >= 40) { linkAt = now; Link(now); }
                    int n; bool any = false;
                    while ((n = Source.Read(chunk)) > 0) { any = true; Sound(n); }
                    Out.Volume = vol; Out.Step(); if (!Out.Playing) Playing = "";
                    if (!Source.IsOpen) Level = 0;
                    if (Linked && now - stateAt >= 80) { stateAt = now; State(now); }
                    if (!any) Thread.Sleep(8);
                }
                catch (IOException) { Thread.Sleep(20); }
                catch (UnauthorizedAccessException) { Thread.Sleep(20); }
            }
            Source.Close(); Out.Stop();
        }

        void Sound(int n)
        {
            ear.Feed(chunk, n); Level = Math.Max(0, Math.Min(10, (ear.Level + 58) / 5));
            for (int i = 0; i < n; i++) if (chunk[i] > 0.985f || chunk[i] < -0.985f) { LoudAt = Now(); break; }       // more than the microphone can take
            if (Mode != "rec") return;
            if (voiceAt < 0 && film != null) voiceAt = Math.Max(0, film.Now - (double)n / Dsp.RATE);       // when the voice begins, on the film's clock
            for (int i = 0; i < n && rec.Count < MAX_S * Dsp.RATE; i++) rec.Add(chunk[i]);
            Len = (double)rec.Count / Dsp.RATE;
        }

        // one saying is over: a word to learn, or perhaps the word the cameraman waits for
        void Heard(float[] s)
        {
            double len = (double)s.Length / Dsp.RATE; Said++;
            if (Learning != "") { if (len > 0.25 && len < 2.2) { Words.Teach(Learning, s); string f = Path.Combine(Dir, "words.txt"); Words.Save(f); Learning = Words.Count(Learning) >= 3 ? "" : Learning; } return; }
            // only what was begun with the key held: a word may end a little after it, the next sentence is the report
            if (!key && Now() - (long)(len * 1000) - 450 > keyAt) return;
            string want = Mode == "rec" ? "cut" : "roll"; double score;
            // nothing taught yet: any short saying with the key held is the word
            bool ok = Words.Count(want) == 0 ? len > 0.2 && len < 2.4 : Words.Hear(s, out score) == want;
            if (!ok) { MissN++; return; }
            if (want == "roll") CueN++; else { CutN++; cutAt = Math.Max(0, rec.Count - s.Length - Dsp.RATE / 5); }
        }

        void Link(long now)
        {
            if (Dir == null || (!Linked && now - lookAt > 1500))
            {
                lookAt = now; string d = FixedDir ?? Find(); if (d == null || !File.Exists(Path.Combine(d, "desk.txt"))) return;
                if (d != Dir) { Dir = d; done = -1; Directory.CreateDirectory(Path.Combine(d, "takes")); Words.Load(Path.Combine(d, "words.txt")); FilmOn = !File.Exists(Path.Combine(d, "film.txt")) || File.ReadAllText(Path.Combine(d, "film.txt")).Trim() != "0"; }
            }
            var m = ReadLines(Path.Combine(Dir, "desk.txt")); if (m == null) return;
            double bt; double.TryParse(One(m, "beat", "0"), NumberStyles.Float, C, out bt); long beat = (long)bt; bool alive = Math.Abs(now - beat) < ALIVE_MS;
            Linked = alive; Lang = One(m, "lang", Lang);
            string want = alive ? One(m, "mic", "off") : "off"; string id = One(m, "take", ""); double v; if (double.TryParse(One(m, "vol", "100"), NumberStyles.Float, C, out v)) vol = Math.Max(0, Math.Min(1, v / 100));
            bool k = alive && One(m, "key", "0") == "1"; if (k) keyAt = now; key = k;
            if (!alive) Out.Stop();
            if (Learning != "" && alive) want = want == "off" ? "cue" : want;
            if (want != "cue" && want != "rec") want = "off";
            if (Mode == "rec" && (want != "rec" || id != take)) Finish();
            if (want == "rec" && Mode != "rec" && Plain(id)) { take = id; rec.Clear(); Len = 0; cutAt = -1; Mode = "rec"; voiceAt = -1; var seen = View.Parse(One(m, "view", "")); if (FilmOn && seen != null) { FilmErr = ""; Tidy(); film = new Film(TakeFile(id, "_film.mp4"), seen); film.Start(); } }
            else if (want != "rec") Mode = want;
            if (Mode == "off") { if (Source.IsOpen) { Source.Close(); ear.Reset(); } }
            else if (!Source.IsOpen) { if (Source.Open()) Error = ""; else { var mic = Source as Mic; Error = mic != null ? mic.Error : "mic"; } }
            if (done < 0) { done = 0; if (m.ContainsKey("cmd")) foreach (var line in m["cmd"]) { int o; if (int.TryParse(line.Split('|')[0], out o)) done = Math.Max(done, o); } return; }   // what was asked before this program was opened is over
            if (!m.ContainsKey("cmd")) return;
            foreach (var line in m["cmd"])
            {
                var p = line.Split('|'); int n; if (p.Length < 2 || !int.TryParse(p[0], out n)) continue;
                if (n <= done || !alive) continue;
                done = n; Do(p[1], p.Length > 2 ? p[2] : "", p.Length > 3 ? p[3] : "");
            }
        }

        void Finish()
        {
            int n = cutAt > Dsp.RATE / 2 ? Math.Min(cutAt, rec.Count) : rec.Count; var s = rec.GetRange(0, n).ToArray(); rec.Clear(); cutAt = -1; string id = take; take = ""; Mode = "off";
            var f = film; double at = Math.Max(0, voiceAt); film = null; if (f != null) f.Stop();
            if (s.Length < Dsp.RATE / 2) { if (f != null) Later(() => { f.Wait(4000); File.Delete(TakeFile(id, "_film.mp4")); }); return; }
            Later(() =>
            {
                Dsp.WriteWav(TakeFile(id, ".wav"), s); string t = Dsp.Analyse(s).Text();
                if (f != null) { bool ok = f.Wait(4000); if (!ok) FilmErr = f.Error == "" ? "late" : f.Error; else t = t.Replace("end=1", "film=1\nfilmw=" + f.W + "\nfilmh=" + f.H + "\nvoiceat=" + at.ToString("0.000", C) + "\nend=1"); }
                File.WriteAllText(TakeFile(id, ".txt"), t); Ready = id;
            });
        }

        float[] Rendered(string id, string filter)
        {
            string raw = TakeFile(id, ".wav"); if (!File.Exists(raw)) return null;
            if (filter == "" || filter == "raw") return Dsp.ReadWav(raw);
            string f = TakeFile(id, "_" + filter + ".wav"); if (File.Exists(f) && File.GetLastWriteTimeUtc(f) >= File.GetLastWriteTimeUtc(raw)) return Dsp.ReadWav(f);
            var s = Dsp.Filter(filter, Dsp.ReadWav(raw)); Dsp.WriteWav(f, s); return s;
        }

        // picture and voice in one file. A report that was sent stays in films\ and its raw picture goes
        string Mixed(string id, string filter, bool sent)
        {
            string raw = TakeFile(id, "_film.mp4"), dir = Path.Combine(Dir, sent ? "films" : "takes"), to = Path.Combine(dir, id + (sent ? "_" : "_watch_") + (filter == "" ? "raw" : filter) + ".mp4"); if (!File.Exists(raw)) return File.Exists(to) ? to : null;
            if (!File.Exists(to))
            {
                var d = ReadLines(TakeFile(id, ".txt")); double at = 0; if (d != null) double.TryParse(One(d, "voiceat", "0"), NumberStyles.Float, C, out at); var s = Rendered(id, filter); if (s == null) return null;
                Directory.CreateDirectory(dir);
                try { Mf.Mix(raw, s, at, to); } catch (System.Runtime.InteropServices.COMException e) { FilmErr = "mix " + e.ErrorCode.ToString("x"); return null; } catch (DllNotFoundException) { FilmErr = "nomedia"; return null; }
            }
            if (sent) { File.Delete(raw); Made = Path.GetFileNameWithoutExtension(to); }
            return to;
        }
        // films that were only looked at
        void Tidy() { string d = Path.Combine(Dir, "takes"); Later(() => { foreach (var f in Directory.GetFiles(d, "*_watch_*.mp4")) try { File.Delete(f); } catch (IOException) { } }); }
        public void SetFilm(bool on) { FilmOn = on; if (Dir != null) try { File.WriteAllText(Path.Combine(Dir, "film.txt"), on ? "1" : "0"); } catch (IOException) { } }

        void Do(string verb, string a, string b)
        {
            switch (verb)
            {
                case "filter": if (Plain(a) && Plain(b)) Later(() => Rendered(a, b)); break;
                case "play": if (Plain(a) && (b == "" || Plain(b))) Later(() => { var s = Rendered(a, b); if (s != null) { PendingId = a; Pending = s; } }); break;
                case "stop": Out.Stop(); break;
                case "film": SetFilm(a != "0"); break;
                case "watch": if (Plain(a) && (b == "" || Plain(b))) Later(() => { string f = Mixed(a, b, false); if (f != null) Film.Show(f); }); break;
                case "send": if (Plain(a) && (b == "" || Plain(b))) Later(() => Mixed(a, b, true)); break;
                case "learn": if (a == "roll" || a == "cut") { Words.Forget(a); Learning = a; ear.Reset(); } break;
                case "nolearn": Learning = ""; break;
                case "forget": if (a == "roll" || a == "cut") { Words.Forget(a); Words.Save(Path.Combine(Dir, "words.txt")); } break;
                case "drop": if (Plain(a)) Later(() => { foreach (var f in Directory.GetFiles(Path.Combine(Dir, "takes"), a + "*")) { string nm = Path.GetFileNameWithoutExtension(f); if (nm == a || nm.StartsWith(a + "_")) File.Delete(f); } }); break;
            }
        }
        volatile float[] Pending; volatile string PendingId = "";

        void State(long now)
        {
            var p = Pending; if (p != null) { Pending = null; if (Out.Start(p)) Playing = PendingId; else Error = "speaker"; }
            var b = new StringBuilder("v=1\n");
            b.Append("beat=").Append(now).Append("\nmic=").Append(Source.IsOpen ? Mode : "off").Append("\nlevel=").Append(Level.ToString("0.0", C)).Append("\nvoice=").Append(ear.Voice ? 1 : 0)
             .Append("\ncue=").Append(CueN).Append("\ncut=").Append(CutN).Append("\nmiss=").Append(MissN).Append("\nsaid=").Append(Said).Append("\nlen=").Append(Len.ToString("0.00", C))
             .Append("\nready=").Append(Ready).Append("\nplay=").Append(Playing).Append("\nlearning=").Append(Learning).Append("\nroll=").Append(Words.Count("roll")).Append("\ncuts=").Append(Words.Count("cut"))
             .Append("\nfilm=").Append(film != null ? "rec" : FilmOn ? "on" : "off").Append("\nfilmerr=").Append(FilmErr).Append("\nmade=").Append(Made)
             .Append("\ndone=").Append(done).Append("\nerr=").Append(Error).Append("\nend=1\n");
            using (var f = new FileStream(Path.Combine(Dir, "recorder.txt"), FileMode.Create, FileAccess.Write, FileShare.ReadWrite)) { var x = Encoding.ASCII.GetBytes(b.ToString()); f.Write(x, 0, x.Length); }
        }
    }
}
