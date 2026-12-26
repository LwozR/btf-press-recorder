// Before The Fall, press recorder: the large picture of the window, drawn like the cameraman's viewfinder. What the
// recorder is doing is said here, and it is never quiet about an open microphone.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace BtfPress
{
    enum Doing { Waiting, Idle, Listening, Learning, Recording }

    class Stage : Control
    {
        public Doing Now; public string Head = "", Under = "", Sign = "", Sound = "", Picture = ""; public bool Filming, Wrong, Loud; public double Len; public int Learnt;
        const int BARS = 88; readonly float[] wave = new float[BARS]; int at;
        static readonly int[] test = { 0xC8C8C8, 0xC8C03A, 0x3AC0C0, 0x3AB84A, 0xB83AB0, 0xC03A36, 0x3444B8 };

        public Stage() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); TabStop = false; }
        public bool Live { get { return Now >= Doing.Listening; } }
        // how loud it is now, 0 to 10
        public void Push(double level) { at = (at + 1) % BARS; wave[at] = (float)(Live ? Math.Max(0, Math.Min(1, level / 10)) : 0); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.Clear(Skin.Back); Skin.Ready(g); double w = Width / Skin.K, h = Height / Skin.K; var all = new RectangleF(0, 0, Width, Height);
            Skin.Fill(g, all, 10, Skin.Glass);
            if (Now == Doing.Waiting) TestCard(g, all, w, h);
            Marks(g, w, h);

            Color c = Now == Doing.Recording ? Skin.Red : Live ? Skin.Gold : Now == Doing.Idle ? Skin.Green : Skin.Dim; bool lit = Now != Doing.Recording || Environment.TickCount / 500 % 2 == 0;
            double t = Skin.Wide(g, Sign, Skin.Bold(12.5f));
            Skin.Fill(g, Skin.Box(28, 26, t + 34, 25), 13, Color.FromArgb(225, 22, 25, 31)); Skin.Dot(g, 41, 38.5, 9, lit ? c : Skin.Mix(c, Skin.Glass, 0.7)); Skin.Say(g, Sign, Skin.Bold(12.5f), Skin.Text, Skin.Box(52, 26, t + 6, 25));
            if (Now == Doing.Recording) Skin.Say(g, TimeSpan.FromSeconds(Len).ToString(@"m\:ss"), Skin.Bold(30), Skin.Text, Skin.Box(w - 156, 22, 120, 34), StringAlignment.Far);
            if (Now == Doing.Learning) for (int i = 0; i < 3; i++) Skin.Dot(g, w - 80 + i * 20, 38.5, 12, i < Learnt ? Skin.Gold : Skin.Line);
            if (Now != Doing.Waiting) Wave(g, w, h * 0.45);

            Skin.Say(g, Head, Skin.Bold(23), Now == Doing.Recording ? Skin.Text : Live ? Skin.Gold : Skin.Text, Skin.Box(30, h - 86, w - 60, 30));
            if (Now == Doing.Recording && !Wrong)
            {
                double x = 30; Color s = Loud ? Skin.Gold : Skin.Green; Skin.Say(g, Skin.MIC, Skin.Signs(13), s, Skin.Box(x, h - 52, 16, 18)); Skin.Say(g, Sound, Skin.Plain(13), s, Skin.Box(x + 21, h - 53, 170, 18)); x += 40 + Skin.Wide(g, Sound, Skin.Plain(13));
                Color p = Filming ? Skin.Green : Skin.Faint; Skin.Say(g, Skin.VIDEO, Skin.Signs(13), p, Skin.Box(x, h - 52, 16, 18)); Skin.Say(g, Picture, Skin.Plain(13), p, Skin.Box(x + 22, h - 53, w - x - 50, 18));
            }
            else Skin.Say(g, Under, Skin.Plain(13), Wrong ? Skin.Red : Skin.Mix(Skin.Dim, Skin.Text, 0.35), Skin.Box(30, h - 54, w - 60, 36), StringAlignment.Near, true);
        }

        // no game yet: what a station sends when it has nothing to send
        static void TestCard(Graphics g, RectangleF all, double w, double h)
        {
            var was = g.Clip;
            using (var p = Skin.Round(all, 10))
            {
                g.SetClip(p, CombineMode.Intersect);
                for (int i = 0; i < 7; i++) using (var b = new SolidBrush(Skin.Mix(Skin.Glass, Color.FromArgb(255, Color.FromArgb(test[i])), 0.42))) g.FillRectangle(b, Skin.Box(w / 7 * i, 0, w / 7 + 1, h * 0.72));
                using (var b = new LinearGradientBrush(Skin.Box(0, h * 0.2, w, h * 0.54), Color.FromArgb(0, Skin.Glass), Skin.Glass, 90f)) g.FillRectangle(b, Skin.Box(0, h * 0.21, w, h * 0.53));
                using (var b = new SolidBrush(Color.FromArgb(34, 0, 0, 0))) for (double y = 0; y < h; y += 4) g.FillRectangle(b, Skin.Box(0, y, w, 1.6));
            }
            g.Clip = was;
        }

        static void Marks(Graphics g, double w, double h)
        {
            using (var p = new Pen(Color.FromArgb(225, 255, 255, 255), 2.2f * Skin.K) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
                foreach (var a in new[] { 0, 1, 2, 3 })
                {
                    double x = a % 2 == 0 ? 14 : w - 14, y = a < 2 ? 14 : h - 14, dx = a % 2 == 0 ? 20 : -20, dy = a < 2 ? 20 : -20; float k = Skin.K;
                    g.DrawLines(p, new[] { new PointF((float)(x + dx) * k, (float)y * k), new PointF((float)x * k, (float)y * k), new PointF((float)x * k, (float)(y + dy) * k) });
                }
        }

        void Wave(Graphics g, double w, double mid)
        {
            double left = 30, step = (w - 60) / BARS;
            for (int i = 0; i < BARS; i++)
            {
                float v = wave[(at + 1 + i) % BARS]; double high = Math.Max(2, v * v * 74); Color c = !Live || v < 0.12 ? Skin.Line : v > 0.93 ? Skin.Red : v > 0.72 ? Skin.Gold : Skin.Green;
                Skin.Fill(g, Skin.Box(left + i * step, mid - high / 2, step * 0.56, high), 1.5f, c);
            }
        }
    }

    // the two words the cameraman knows
    class Taught : Control
    {
        public string Head = "", Under = ""; public int Count; public bool Busy;
        public Taught() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true); TabStop = false; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.Clear(Skin.Back); Skin.Ready(g); double w = Width / Skin.K, h = Height / Skin.K; var all = new RectangleF(0, 0, Width, Height);
            Skin.Fill(g, all, 8, Skin.Card); if (Busy) Skin.Edge(g, all, 8, Skin.Gold);
            Skin.Say(g, Head, Skin.Bold(13.5f), Skin.Text, Skin.Box(14, h / 2 - 19, w - 78, 19));
            Skin.Say(g, Under, Skin.Plain(11.5f), Count >= 3 ? Skin.Green : Busy ? Skin.Gold : Skin.Dim, Skin.Box(14, h / 2 + 1, w - 28, 16));
            for (int i = 0; i < 3; i++) Skin.Dot(g, w - 46 + i * 14, h / 2 - 9, 8, i < Count ? Count >= 3 ? Skin.Green : Skin.Gold : Skin.Line);
        }
    }
}
