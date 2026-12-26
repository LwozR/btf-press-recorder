// Before The Fall, press recorder: its window. It says plainly when the microphone is open and when the game is filmed.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace BtfPress
{
    class MainWindow : Form
    {
        public const string VERSION = "1.1";
        const int W = 780, H = 446, SHOWN = 3;

        readonly Recorder r; readonly Mic mic;
        readonly Stage stage = new Stage();
        readonly Taught roll = new Taught(), cut = new Taught();
        readonly Choice pick = new Choice();
        readonly Switch film = new Switch();
        readonly Report[] reports = new Report[SHOWN];
        readonly Knob films = new Knob { Sign = Skin.VIDEO, Golden = true }, voices = new Knob { Sign = Skin.WAVE };
        readonly Corner small = new Corner { Sign = Skin.MINIMISE }, shut = new Corner { Sign = Skin.CLOSE, Shuts = true };
        readonly System.Windows.Forms.Timer clock = new System.Windows.Forms.Timer { Interval = 40 };
        string lang = "", dir, device = ""; bool own; int turn, listing; DateTime listed = DateTime.MinValue;

        bool Tr { get { return lang == "TR"; } }
        string S(string en, string tr) { return Tr ? tr : en; }

        public MainWindow(Recorder rec, Mic m)
        {
            r = rec; mic = m; lang = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "tr" ? "TR" : "EN";
            Text = "BTF Press Recorder"; FormBorderStyle = FormBorderStyle.None; AutoScaleMode = AutoScaleMode.None; StartPosition = FormStartPosition.Manual; BackColor = Skin.Back; ForeColor = Skin.Text;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (ArgumentException) { } catch (IOException) { }

            for (int i = 0; i < SHOWN; i++) { reports[i] = new Report { Visible = false }; reports[i].Click += delegate(object o, EventArgs e) { Watch(((Report)o).Path); }; }
            pick.Click += delegate { Devices(); };
            film.CheckedChanged += delegate { if (!own) r.SetFilm(film.Checked); };
            films.Click += delegate { Folder("films"); }; voices.Click += delegate { Folder("takes"); };
            small.Click += delegate { WindowState = FormWindowState.Minimized; }; shut.Click += delegate { Close(); };
            Controls.AddRange(new Control[] { stage, roll, cut, pick, film }); Controls.AddRange(reports); Controls.AddRange(new Control[] { films, voices, small, shut });

            Texts(); Fit(Dpi(IntPtr.Zero)); var area = Screen.FromPoint(Cursor.Position).WorkingArea; Location = new Point(area.X + (area.Width - Width) / 2, area.Y + (area.Height - Height) / 2);
            clock.Tick += delegate { Turn(); }; Turn(); clock.Start();
        }

        // ---- where everything is

        void Fit(float k)
        {
            Skin.K = k; ClientSize = new Size(Skin.Px(W), Skin.Px(H));
            Put(shut, W - 44, 13, 32, 30); Put(small, W - 78, 13, 32, 30);
            Put(stage, 20, 56, 440, 258); Put(roll, 20, 324, 215, 60); Put(cut, 245, 324, 215, 60);
            Put(pick, 476, 56, 284, 60); Put(film, 476, 124, 284, 60);
            for (int i = 0; i < SHOWN; i++) Put(reports[i], 476, 222 + i * 37, 284, 33);
            Put(films, 476, 344, 137, 40); Put(voices, 623, 344, 137, 40);
            Invalidate(true);
        }
        static void Put(Control c, double x, double y, double w, double h) { c.SetBounds(Skin.Px(x), Skin.Px(y), Skin.Px(w), Skin.Px(h)); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.Clear(Skin.Back); Skin.Ready(g);
            Skin.Station(g, 20, 17, 44, 23); Skin.Say(g, S("PRESS RECORDER", "KAYIT PROGRAMI"), Skin.Bold(15), Skin.Text, Skin.Box(76, 14, 300, 29));
            Skin.Say(g, S("LATEST REPORTS", "SON HABERLER"), Skin.Bold(12), Skin.Dim, Skin.Box(478, 194, 280, 22));
            if (listing == 0) { Skin.Edge(g, Skin.Box(476, 222, 284, 107), 8, Skin.Line); Skin.Say(g, S("Reports you sent to the station\nshow up here.", "Merkeze gönderdiğin haberler\nburada görünür."), Skin.Plain(12.5f), Skin.Faint, Skin.Box(496, 258, 244, 40), StringAlignment.Center, true); }
            Skin.Say(g, Skin.LOCK, Skin.Signs(12), Skin.Green, Skin.Box(21, 402, 16, 20));
            Skin.Say(g, S("The microphone opens only when the game asks for it. Everything stays on this computer.", "Mikrofon yalnızca oyun istediğinde açılır. Her şey bu bilgisayarda kalır."), Skin.Plain(12.5f), Skin.Dim, Skin.Box(42, 402, 610, 20));
            Skin.Say(g, VERSION, Skin.Plain(11.5f), Skin.Faint, Skin.Box(W - 100, 402, 80, 20), StringAlignment.Far);
            Skin.Edge(g, new RectangleF(0, 0, Width, Height), 0.1f, Skin.Line);
        }

        // ---- what it says

        void Texts()
        {
            film.Text = S("Film the picture too", "Görüntüyü de çek"); film.Under = S("the game alone, while REC is on", "yalnız oyunu, REC yanarken"); film.AccessibleDescription = film.Under;
            roll.Head = S("Word to start", "Başlangıç kelimesi"); cut.Head = S("Word to stop", "Bitiş kelimesi");
            films.Text = S("Reports", "Haberler"); voices.Text = S("Voices", "Sesler"); films.AccessibleDescription = S("Opens the folder of the finished films", "Biten videoların klasörünü açar"); voices.AccessibleDescription = S("Opens the folder of the voice recordings", "Ses kayıtlarının klasörünü açar");
            small.AccessibleName = S("Minimise", "Küçült"); shut.AccessibleName = S("Close", "Kapat"); pick.Head = S("Microphone", "Mikrofon"); Named(); listed = DateTime.MinValue; Invalidate(true);
        }
        void Named() { pick.Text = device == "" ? S("The one Windows uses", "Windows'un kullandığı") : device; }

        void Turn()
        {
            turn++; bool said = false;
            if (r.Lang != "" && r.Lang != lang) { lang = r.Lang; Texts(); }
            if (r.Dir != dir) { dir = r.Dir; Remembered(); }

            string head, under, tag; Doing now;
            if (!r.Linked) { now = Doing.Waiting; tag = S("no game", "oyun yok"); head = S("Waiting for the game", "Oyun bekleniyor"); under = S("Start a shift as a reporter and leave this window open.", "Oyunda muhabir olarak işe başla, bu pencere açık kalsın."); }
            else if (r.Learning != "") { now = Doing.Learning; tag = S("listening", "dinliyor"); head = S("Say the word", "Kelimeyi söyle"); under = S("Three times, with a short pause between.", "Üç kere, arada kısa bir duraklama ile."); }
            else if (r.Mode == "rec") { now = Doing.Recording; tag = "REC"; head = S("You are being recorded", "Kaydediliyorsun"); under = ""; }
            else if (r.Mode == "cue") { now = Doing.Listening; tag = S("listening", "dinliyor"); head = S("Waiting for your word", "Kelimen bekleniyor"); under = S("Nothing is saved yet.", "Henüz hiçbir şey kaydedilmiyor."); }
            else { now = Doing.Idle; tag = S("connected", "bağlı"); head = S("Microphone off", "Mikrofon kapalı"); under = S("It opens while you hold the talk key near your cameraman.", "Kameramanın yanında konuşma tuşunu basılı tutunca açılır."); }

            bool wrong = true;
            if (r.Error == "nomic") under = S("No microphone found.", "Mikrofon bulunamadı."); else if (r.Error != "") under = S("Problem: ", "Sorun: ") + r.Error;
            else if (r.FilmErr != "" && now == Doing.Idle) under = S("The last report has its sound but no picture (", "Son haberin sesi var ama görüntüsü alınamadı (") + r.FilmErr + ").";
            else wrong = false;
            bool loud = (now == Doing.Recording || now == Doing.Listening) && Recorder.Now() - r.LoudAt < 2500;
            if (loud && now == Doing.Listening && !wrong) under = S("Too loud: a little further from the microphone.", "Ses çok yüksek: mikrofondan biraz uzaklaş.");

            string sound = loud ? S("Voice: too loud", "Ses: çok yüksek") : S("Voice: recording", "Ses: kaydediliyor"), picture = r.Filming ? S("Picture: filming", "Görüntü: çekiliyor") : S("Picture: off", "Görüntü: yok");
            said = stage.Now != now || stage.Head != head || stage.Under != under || stage.Wrong != wrong;
            stage.Now = now; stage.Sign = tag; stage.Head = head; stage.Under = under; stage.Wrong = wrong; stage.Loud = loud; stage.Sound = sound; stage.Picture = picture; stage.Filming = r.Filming; stage.Len = r.Len; stage.Learnt = r.Learning != "" ? r.Words.Count(r.Learning) : 0;
            stage.Push(r.Level); if (stage.Live || said || turn % 8 == 0) stage.Invalidate();
            if (said) { stage.AccessibleName = head + ". " + under; Text = now == Doing.Recording ? "REC - BTF Press Recorder" : "BTF Press Recorder"; }

            Word(roll, "roll"); Word(cut, "cut");
            if (film.Checked != r.FilmOn) { own = true; film.Checked = r.FilmOn; own = false; }
            if (films.Enabled != (dir != null)) films.Enabled = voices.Enabled = dir != null;
            if (turn % 25 == 1) List();
        }
        void Word(Taught t, string which)
        {
            int n = r.Words.Count(which); bool busy = r.Learning == which;
            string s = n >= 3 ? S("learnt", "öğrendi") : busy ? S("say it now", "şimdi söyle") : S("any short word will do", "kısa herhangi bir kelime olur");
            if (t.Count == n && t.Busy == busy && t.Under == s) return;
            t.Count = n; t.Busy = busy; t.Under = s; t.AccessibleName = t.Head + ": " + s; t.Invalidate();
        }

        // ---- the finished reports

        void List()
        {
            string d = dir == null ? null : Path.Combine(dir, "films"); if (d == null || !Directory.Exists(d)) return;
            var at = Directory.GetLastWriteTimeUtc(d); if (at == listed) return; listed = at;
            var all = new List<FileInfo>(); foreach (var f in new DirectoryInfo(d).GetFiles("*.mp4")) if (!f.Name.EndsWith(".part.mp4")) all.Add(f);
            all.Sort((a, b) => b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc));
            listing = Math.Min(SHOWN, all.Count);
            for (int i = 0; i < SHOWN; i++)
            {
                var b = reports[i]; b.Visible = i < all.Count; if (i >= all.Count) continue;
                string name = Path.GetFileNameWithoutExtension(all[i].Name); int cutAt = name.LastIndexOf('_'); string filter = cutAt > 0 ? name.Substring(cutAt + 1) : "", id = cutAt > 0 ? name.Substring(0, cutAt) : name;
                var told = Recorder.ReadLines(Path.Combine(dir, "takes", id + ".txt")); double len; string time = "";
                if (told != null && told.ContainsKey("len") && double.TryParse(told["len"][0], NumberStyles.Float, CultureInfo.InvariantCulture, out len)) time = "   " + TimeSpan.FromSeconds(len).ToString(@"m\:ss");
                b.Path = all[i].FullName; b.Text = all[i].LastWriteTime.ToString("d MMM HH:mm", CultureInfo.GetCultureInfo(Tr ? "tr-TR" : "en-GB")); b.Under = Filter(filter) + time; b.AccessibleDescription = b.Under; b.Invalidate();
            }
            Invalidate();
        }
        string Filter(string f)
        {
            switch (f)
            {
                case "raw": return S("As it was", "Ham ses"); case "studio": return S("Studio", "Stüdyo"); case "tv": return S("Television", "Televizyon"); case "radio": return S("Radio", "Radyo"); case "phone": return S("Telephone", "Telefon");
                case "walkie": return S("Walkie-talkie", "Telsiz"); case "vhs": return S("Old tape", "Eski kaset"); case "street": return S("Street", "Sokak"); case "speaker": return S("Loudspeaker", "Megafon"); case "signal": return S("Bad signal", "Kötü sinyal");
            }
            return f;
        }
        static void Watch(string file) { if (File.Exists(file)) ThreadPool.QueueUserWorkItem(delegate { Film.Show(file); }); }
        void Folder(string sub) { if (dir == null) return; string d = Path.Combine(dir, sub); Directory.CreateDirectory(d); Process.Start("explorer.exe", "\"" + d + "\""); }

        // ---- the microphones

        void Devices()
        {
            var list = new ContextMenuStrip { Renderer = new Menu(), Font = Skin.Plain(13), ShowCheckMargin = true, ShowImageMargin = false, BackColor = Skin.Card }; var names = Mic.Names(); names.Insert(0, "");
            foreach (var n in names)
            {
                string name = n; var item = new ToolStripMenuItem(n == "" ? S("The one Windows uses", "Windows'un kullandığı") : n.Replace("&", "&&")) { Checked = n == device, Padding = new Padding(0, Skin.Px(4), 0, Skin.Px(4)) };
                item.Click += delegate { Use(name); if (dir != null) try { File.WriteAllText(Path.Combine(dir, "mic.txt"), name); } catch (IOException) { } }; list.Items.Add(item);
            }
            list.Closed += delegate { BeginInvoke((Action)list.Dispose); };
            list.Show(pick, 0, pick.Height + Skin.Px(3));
        }
        void Use(string name) { device = name; mic.Device = name == "" ? -1 : Mic.Names().IndexOf(name); if (mic.Device < 0) device = ""; Named(); pick.Invalidate(); }
        void Remembered() { string f = Path.Combine(dir, "mic.txt"); try { if (File.Exists(f)) Use(File.ReadAllText(f).Trim()); } catch (IOException) { } }

        // ---- a window without the frame of Windows: moved by its head, sharp on every screen

        [DllImport("dwmapi")] static extern int DwmSetWindowAttribute(IntPtr h, int what, ref int v, int size);
        [DllImport("user32")] static extern uint GetDpiForWindow(IntPtr h);
        [DllImport("user32")] static extern uint GetDpiForSystem();
        static float Dpi(IntPtr h)
        {
            float k = 1; try { k = (h == IntPtr.Zero ? GetDpiForSystem() : GetDpiForWindow(h)) / 96f; } catch (EntryPointNotFoundException) { }
            return Math.Max(1, k);
        }
        protected override CreateParams CreateParams { get { var c = base.CreateParams; c.Style |= 0x20000 | 0x80000; c.ClassStyle |= 0x20000; return c; } }      // (minimised from the task bar; a shadow)
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e); int round = 2; try { DwmSetWindowAttribute(Handle, 33, ref round, 4); } catch (DllNotFoundException) { }
            float k = Dpi(Handle); if (Math.Abs(k - Skin.K) > 0.01) Fit(k);
        }
        protected override void WndProc(ref Message m)
        {
            const int HITTEST = 0x84, DPICHANGED = 0x2E0;
            base.WndProc(ref m);
            if (m.Msg == HITTEST && (int)m.Result == 1 && PointToClient(new Point((short)(long)m.LParam, (short)((long)m.LParam >> 16))).Y < Skin.Px(52)) m.Result = (IntPtr)2;
            if (m.Msg == DPICHANGED) { Fit(((long)m.WParam & 0xFFFF) / 96f); Location = new Point(Marshal.ReadInt32(m.LParam), Marshal.ReadInt32(m.LParam, 4)); }
        }
        protected override void OnFormClosed(FormClosedEventArgs e) { clock.Stop(); r.Stop(); base.OnFormClosed(e); }
    }
}
