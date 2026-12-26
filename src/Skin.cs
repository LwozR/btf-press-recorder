// Before The Fall, press recorder: how its window is drawn. The colours and shapes of the reporter's windows in the game.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace BtfPress
{
    static class Skin
    {
        public static readonly Color Back = Rgb(0x0E1014), Card = Rgb(0x1A1E25), Over = Rgb(0x242A33), Line = Rgb(0x303742), Glass = Rgb(0x090B0E);
        public static readonly Color Text = Rgb(0xF4F1EC), Dim = Rgb(0x9EA8B6), Faint = Rgb(0x6D7683), Ink = Rgb(0x121317);
        public static readonly Color Gold = Rgb(0xF6C658), Red = Rgb(0xEC453C), Green = Rgb(0x6ED193), Blue = Rgb(0x214B99);

        // signs of the font that every Windows 10 and 11 has
        public const string MIC = "\uE720", VIDEO = "\uE714", PLAY = "\uE768", FOLDER = "\uE8B7", WAVE = "\uE8D6", LOCK = "\uE72E", DOWN = "\uE70D", MINIMISE = "\uE921", CLOSE = "\uE8BB", TICK = "\uE73E";

        public static float K = 1;                      // pixels of the screen for one of the window's own
        static readonly string bold = Has("Bahnschrift SemiBold", "Segoe UI Semibold");
        static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();
        static Color Rgb(int v) { return Color.FromArgb(v >> 16 & 255, v >> 8 & 255, v & 255); }
        static string Has(string want, string other) { using (var f = new Font(want, 12, GraphicsUnit.Pixel)) return f.Name == want ? want : other; }

        public static int Px(double v) { return (int)Math.Round(v * K); }
        public static RectangleF Box(double x, double y, double w, double h) { return new RectangleF((float)x * K, (float)y * K, (float)w * K, (float)h * K); }
        public static Font Plain(float size) { return Get("Segoe UI", size); }
        public static Font Bold(float size) { return Get(bold, size); }
        public static Font Signs(float size) { return Get("Segoe MDL2 Assets", size); }
        static Font Get(string name, float size)
        {
            float px = Math.Max(6, size * K); string key = name + px; Font f;
            if (!fonts.TryGetValue(key, out f)) fonts[key] = f = new Font(name, px, FontStyle.Regular, GraphicsUnit.Pixel);
            return f;
        }

        public static void Ready(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
        }
        public static Color Mix(Color a, Color b, double k)
        {
            return Color.FromArgb((int)(a.R + (b.R - a.R) * k), (int)(a.G + (b.G - a.G) * k), (int)(a.B + (b.B - a.B) * k));
        }
        public static GraphicsPath Round(RectangleF r, float rad)
        {
            var p = new GraphicsPath(); float d = Math.Max(0.1f, Math.Min(rad * K, Math.Min(r.Width, r.Height) / 2) * 2);
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure(); return p;
        }
        public static void Fill(Graphics g, RectangleF r, float rad, Color c)
        {
            using (var p = Round(r, rad)) using (var b = new SolidBrush(c)) g.FillPath(b, p);
        }
        public static void Edge(Graphics g, RectangleF r, float rad, Color c, float width = 1)
        {
            float w = width * K; r.Inflate(-w / 2, -w / 2);
            using (var p = Round(r, rad)) using (var b = new Pen(c, w)) g.DrawPath(b, p);
        }
        public static void Dot(Graphics g, double x, double y, double size, Color c)
        {
            using (var b = new SolidBrush(c)) g.FillEllipse(b, Box(x - size / 2, y - size / 2, size, size));
        }
        // one line of writing in the middle of the height of r, cut with dots where it does not fit
        public static void Say(Graphics g, string s, Font f, Color c, RectangleF r, StringAlignment at = StringAlignment.Near, bool lines = false)
        {
            using (var b = new SolidBrush(c)) using (var form = new StringFormat(StringFormat.GenericTypographic))
            {
                form.Alignment = at; form.LineAlignment = lines ? StringAlignment.Near : StringAlignment.Center; form.Trimming = StringTrimming.EllipsisCharacter;
                form.FormatFlags = lines ? 0 : StringFormatFlags.NoWrap; g.DrawString(s, f, b, r, form);
            }
        }
        public static float Wide(Graphics g, string s, Font f) { return g.MeasureString(s, f, 4000, StringFormat.GenericTypographic).Width / K; }
        // the station's sign: white letters between two lines on blue
        public static void Station(Graphics g, double x, double y, double w, double h)
        {
            Fill(g, Box(x, y, w, h), 3, Blue);
            using (var p = new Pen(Color.FromArgb(150, 255, 255, 255), K)) { g.DrawLine(p, (float)(x + 4) * K, (float)(y + 3) * K, (float)(x + w - 4) * K, (float)(y + 3) * K); g.DrawLine(p, (float)(x + 4) * K, (float)(y + h - 3) * K, (float)(x + w - 4) * K, (float)(y + h - 3) * K); }
            Say(g, "NNN", Bold((float)(h * 0.62)), Color.White, Box(x, y + 0.5, w, h), StringAlignment.Center);
        }
    }

    // Something to press. A real button underneath: the tab key, the space bar and screen readers know it.
    abstract class Press : Button
    {
        protected bool Hot, Held;
        protected Press()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Skin.Back; Cursor = Cursors.Hand;
        }
        protected override void OnMouseEnter(EventArgs e) { Hot = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { Hot = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { Held = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { Held = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor); Skin.Ready(e.Graphics); var all = new RectangleF(0, 0, Width, Height);
            Draw(e.Graphics, all, Width / Skin.K, Height / Skin.K);
            if (Focused && ShowFocusCues) Skin.Edge(e.Graphics, all, 7, Skin.Gold, 1.5f);
        }
        protected abstract void Draw(Graphics g, RectangleF all, double w, double h);
    }

    class Knob : Press
    {
        public string Sign = ""; public bool Golden;
        protected override void Draw(Graphics g, RectangleF all, double w, double h)
        {
            Color back = Golden ? Skin.Mix(Skin.Gold, Color.White, Hot ? 0.18 : 0) : Hot ? Skin.Over : Skin.Card, ink = Golden ? Skin.Ink : Skin.Text;
            if (Held) back = Skin.Mix(back, Color.Black, 0.15);
            if (!Enabled) { back = Skin.Card; ink = Skin.Faint; }
            Skin.Fill(g, all, 7, back); if (!Golden || !Enabled) Skin.Edge(g, all, 7, Skin.Line);
            double t = Skin.Wide(g, Text, Skin.Bold(13.5f)), x = Math.Max(8, (w - t - 24) / 2);
            Skin.Say(g, Sign, Skin.Signs(15), ink, Skin.Box(x, -0.5, 18, h), StringAlignment.Center);
            Skin.Say(g, Text, Skin.Bold(13.5f), ink, Skin.Box(x + 24, 0, w - x - 28, h));
        }
    }

    // the two of the window's frame
    class Corner : Press
    {
        public string Sign = ""; public bool Shuts;
        public Corner() { TabStop = false; Cursor = Cursors.Default; }
        protected override void Draw(Graphics g, RectangleF all, double w, double h)
        {
            if (Hot) Skin.Fill(g, all, 6, Shuts ? Skin.Red : Skin.Over);
            Skin.Say(g, Sign, Skin.Signs(10.5f), Hot ? Color.White : Skin.Dim, Skin.Box(0, 0, w, h), StringAlignment.Center);
        }
    }

    // which microphone; opens a list
    class Choice : Press
    {
        public string Head = "";
        protected override void Draw(Graphics g, RectangleF all, double w, double h)
        {
            Skin.Fill(g, all, 8, Hot ? Skin.Over : Skin.Card); Skin.Dot(g, 30, h / 2, 32, Skin.Gold);
            Skin.Say(g, Skin.MIC, Skin.Signs(16), Skin.Ink, Skin.Box(14, 0.5, 32, h), StringAlignment.Center);
            Skin.Say(g, Head, Skin.Plain(11.5f), Skin.Dim, Skin.Box(58, h / 2 - 18, w - 90, 16));
            Skin.Say(g, Text, Skin.Bold(13.5f), Skin.Text, Skin.Box(58, h / 2 - 1, w - 90, 19));
            Skin.Say(g, Skin.DOWN, Skin.Signs(11), Skin.Dim, Skin.Box(w - 30, 0, 18, h), StringAlignment.Center);
        }
    }

    // a finished report
    class Report : Press
    {
        public string Path = "", Under = "";
        protected override void Draw(Graphics g, RectangleF all, double w, double h)
        {
            Skin.Fill(g, all, 7, Hot ? Skin.Over : Skin.Card); Skin.Dot(g, 22, h / 2, 22, Hot ? Skin.Gold : Skin.Line);
            Skin.Say(g, Skin.PLAY, Skin.Signs(10), Hot ? Skin.Ink : Skin.Text, Skin.Box(12, 0, 21, h), StringAlignment.Center);
            double t = Skin.Wide(g, Under, Skin.Plain(11.5f));
            Skin.Say(g, Text, Skin.Bold(13), Skin.Text, Skin.Box(42, 0, w - t - 62, h));
            Skin.Say(g, Under, Skin.Plain(11.5f), Skin.Dim, Skin.Box(w - t - 13, 0, t + 3, h));
        }
    }

    // on or off, with a line that says what it does
    class Switch : CheckBox
    {
        public string Under = ""; bool hot;
        public Switch()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Skin.Back; Cursor = Cursors.Hand; AutoSize = false;
        }
        protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hot = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.Clear(BackColor); Skin.Ready(g); var all = new RectangleF(0, 0, Width, Height); double w = Width / Skin.K, h = Height / Skin.K;
            Skin.Fill(g, all, 8, hot ? Skin.Over : Skin.Card);
            Skin.Say(g, Skin.VIDEO, Skin.Signs(17), Checked ? Skin.Green : Skin.Faint, Skin.Box(14, 0, 32, h), StringAlignment.Center);
            Skin.Say(g, Text, Skin.Bold(13.5f), Skin.Text, Skin.Box(58, h / 2 - 19, w - 114, 19));
            Skin.Say(g, Under, Skin.Plain(11.5f), Skin.Dim, Skin.Box(58, h / 2 + 1, w - 114, 16));
            Skin.Fill(g, Skin.Box(w - 48, h / 2 - 9.5, 35, 19), 10, Checked ? Skin.Green : Skin.Line);
            Skin.Dot(g, Checked ? w - 22.5 : w - 38.5, h / 2, 13, Checked ? Skin.Ink : Skin.Dim);
            if (Focused && ShowFocusCues) Skin.Edge(g, all, 8, Skin.Gold, 1.5f);
        }
    }

    // the list of the microphones
    class Menu : ToolStripRenderer
    {
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { e.Graphics.Clear(Skin.Card); }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { using (var p = new Pen(Skin.Line)) e.Graphics.DrawRectangle(p, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1); }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e) { if (e.Item.Selected) using (var b = new SolidBrush(Skin.Over)) e.Graphics.FillRectangle(b, 1, 0, e.Item.Width - 2, e.Item.Height); }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) { e.TextColor = ((ToolStripMenuItem)e.Item).Checked ? Skin.Gold : Skin.Text; base.OnRenderItemText(e); }
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e) { Skin.Ready(e.Graphics); Skin.Say(e.Graphics, Skin.TICK, Skin.Signs(12), Skin.Gold, e.ImageRectangle, StringAlignment.Center); }
    }
}
