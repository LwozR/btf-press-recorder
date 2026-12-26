// Before The Fall, press recorder: the picture. Films what the cameraman's viewfinder shows (a part of the game's window,
// its place comes from the game) and makes an MP4 of it, with what every Windows 10 and 11 has: Media Foundation for the
// H.264 and AAC, Direct3D 11 and GDI for the picture. Nothing to install, nothing downloaded.
//
// Two ways to see the game:
//   Desk     the game fills a whole screen and is in front: the picture that goes to that screen (desktop duplication).
//            A full screen game cannot be seen any other way. As soon as anything else is in front nothing is taken: the
//            film stands still on the last picture of the game.
//   Pane     the game in a window: that window alone (PrintWindow), whatever lies over it.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace BtfPress
{
    // objects of Windows are called by the place of the method in their table
    static class Com
    {
        public delegate int F0(IntPtr t);
        public delegate int FP(IntPtr t, IntPtr a);
        public delegate int FPV(IntPtr t, IntPtr a, uint b);
        public delegate int FO(IntPtr t, out IntPtr a);
        public delegate int FU(IntPtr t, uint a);
        public delegate int FL(IntPtr t, long a);
        public delegate int FLO(IntPtr t, out long a);
        public delegate int FUO(IntPtr t, uint a, out IntPtr b);
        public delegate int FUP(IntPtr t, uint a, IntPtr b);
        public delegate int FUPP(IntPtr t, uint a, IntPtr b, IntPtr c);
        public delegate int FUUO(IntPtr t, uint a, uint b, out IntPtr c);
        public delegate int FPO(IntPtr t, IntPtr a, out IntPtr b);
        public delegate int FPOu(IntPtr t, IntPtr a, out uint b);
        public delegate int FGU(IntPtr t, ref Guid k, uint v);
        public delegate int FGL(IntPtr t, ref Guid k, ulong v);
        public delegate int FGG(IntPtr t, ref Guid k, ref Guid v);
        public delegate int FGO(IntPtr t, ref Guid k, out IntPtr o);
        public delegate int FPPO(IntPtr t, IntPtr a, IntPtr b, out IntPtr c);
        public delegate int FLock(IntPtr t, out IntPtr p, out uint max, out uint cur);
        public delegate int FRead(IntPtr t, uint stream, uint flags, out uint actual, out uint f, out long time, out IntPtr sample);
        public delegate int FAcquire(IntPtr t, uint ms, IntPtr info, out IntPtr res);
        public delegate void FCopy(IntPtr t, IntPtr dst, uint ds, uint x, uint y, uint z, IntPtr src, uint ss, IntPtr box);
        public delegate int FMap(IntPtr t, IntPtr res, uint sub, uint type, uint flags, IntPtr mapped);
        public delegate void FUnmap(IntPtr t, IntPtr res, uint sub);
        public static T Fn<T>(IntPtr o, int slot) where T : class { return Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(o), slot * IntPtr.Size), typeof(T)) as T; }
        public static void Ok(int hr) { if (hr < 0) throw new COMException("", hr); }
        public static void Drop(ref IntPtr o) { if (o != IntPtr.Zero) { Marshal.Release(o); o = IntPtr.Zero; } }
        public static IntPtr Ask(IntPtr o, string iid) { Guid g = new Guid(iid); IntPtr r; Ok(Marshal.QueryInterface(o, ref g, out r)); return r; }
    }

    static class Win
    {
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int l, t, r, b; }
        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int x, y; }
        public delegate bool EnumProc(IntPtr h, IntPtr p);
        [DllImport("user32")] public static extern bool EnumWindows(EnumProc f, IntPtr p);
        [DllImport("user32")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32")] public static extern bool IsWindow(IntPtr h);
        [DllImport("user32")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32", CharSet = CharSet.Unicode)] public static extern int GetWindowTextW(IntPtr h, StringBuilder s, int n);
        [DllImport("user32")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32")] public static extern bool GetClientRect(IntPtr h, out RECT r);
        [DllImport("user32")] public static extern bool ClientToScreen(IntPtr h, ref POINT p);
        [DllImport("user32")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32")] public static extern IntPtr WindowFromPoint(POINT p);
        [DllImport("user32")] public static extern IntPtr GetAncestor(IntPtr h, uint how);
        [DllImport("user32")] public static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
        [DllImport("user32")] public static extern bool ShowWindowAsync(IntPtr h, int cmd);
        [DllImport("user32")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint flags);
        [DllImport("user32")] public static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32")] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("user32")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr c);
        [DllImport("gdi32")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32")] public static extern IntPtr CreateDIBSection(IntPtr dc, int[] head, uint use, out IntPtr bits, IntPtr sec, uint off);
        [DllImport("gdi32")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32")] public static extern bool DeleteObject(IntPtr o);
        [DllImport("gdi32")] public static extern bool DeleteDC(IntPtr dc);
        [DllImport("winmm")] public static extern int timeBeginPeriod(int ms);
        [DllImport("winmm")] public static extern int timeEndPeriod(int ms);
        [DllImport("ole32")] public static extern int CoInitializeEx(IntPtr r, uint how);
        // sizes in real pixels, also on a screen that is set to 125 % (older Windows does not know it: then nothing is lost)
        public static void RealPixels() { try { SetThreadDpiAwarenessContext((IntPtr)(-4)); } catch (EntryPointNotFoundException) { } }
        public static bool Client(IntPtr h, out RECT r)
        {
            r = new RECT(); RECT c; if (!IsWindow(h) || IsIconic(h) || !GetClientRect(h, out c) || c.r < 320 || c.b < 200) return false;
            var p = new POINT(); ClientToScreen(h, ref p); r.l = p.x; r.t = p.y; r.r = p.x + c.r; r.b = p.y + c.b; return true;
        }
        // the game's window: its title and its program both have to be right
        public static IntPtr Game(int pid)
        {
            IntPtr best = IntPtr.Zero, front = GetForegroundWindow();
            EnumWindows((h, _) =>
            {
                if (!IsWindowVisible(h)) return true;
                var s = new StringBuilder(64); GetWindowTextW(h, s, 64); if (!s.ToString().StartsWith("Project Zomboid")) return true;
                uint id; GetWindowThreadProcessId(h, out id); if (pid != 0 && id != pid) return true;
                try { using (var p = Process.GetProcessById((int)id)) { string n = p.ProcessName.ToLowerInvariant(); if (!n.StartsWith("projectzomboid") && n != "java" && n != "javaw") return true; } }
                catch (ArgumentException) { return true; } catch (InvalidOperationException) { return true; }
                if (best == IntPtr.Zero || h == front) best = h;
                return true;
            }, IntPtr.Zero);
            return best;
        }
    }

    // where the viewfinder is, as shares of the game's picture
    public class View
    {
        public double X, Y, W, H;
        // "x|y|w|h|screen width|screen height", in the game's own pixels
        public static View Parse(string s)
        {
            var p = (s ?? "").Split('|'); if (p.Length != 6) return null; var v = new int[6];
            for (int i = 0; i < 6; i++) if (!int.TryParse(p[i], out v[i]) || v[i] < 0 || v[i] > 20000) return null;
            if (v[4] < 320 || v[5] < 200 || v[2] < 160 || v[3] < 90 || v[0] + v[2] > v[4] || v[1] + v[3] > v[5]) return null;
            return new View { X = (double)v[0] / v[4], Y = (double)v[1] / v[5], W = (double)v[2] / v[4], H = (double)v[3] / v[5] };
        }
    }

    interface ILook : IDisposable { bool Take(byte[] nv12); }        // false: nothing new, or nothing that may be seen

    static unsafe class Pix
    {
        // blue-green-red-nothing to NV12 (the numbers of HD television); f x f points become one
        public static void Nv12(byte* s, int pitch, int w, int h, int f, byte[] o)
        {
            int n = w * h, ff = f * f;
            fixed (byte* d = o)
                for (int y = 0; y < h; y += 2)
                    for (int x = 0; x < w; x += 2)
                    {
                        int R = 0, G = 0, B = 0;
                        for (int j = 0; j < 2; j++) for (int i = 0; i < 2; i++)
                        {
                            int r, g, b; byte* p = s + (y + j) * f * pitch + (x + i) * f * 4;
                            if (f == 1) { b = p[0]; g = p[1]; r = p[2]; }
                            else { r = g = b = 0; for (int v = 0; v < f; v++) for (int u = 0; u < f; u++) { byte* q = p + v * pitch + u * 4; b += q[0]; g += q[1]; r += q[2]; } b /= ff; g /= ff; r /= ff; }
                            d[(y + j) * w + x + i] = (byte)(16 + ((47 * r + 157 * g + 16 * b + 128) >> 8)); R += r; G += g; B += b;
                        }
                        int c = n + (y / 2) * w + x;
                        d[c] = (byte)(128 + ((-26 * R - 86 * G + 112 * B + 512) >> 10)); d[c + 1] = (byte)(128 + ((112 * R - 102 * G - 10 * B + 512) >> 10));
                    }
        }
    }

    // the screen the game fills
    unsafe class Desk : ILook
    {
        [DllImport("dxgi")] static extern int CreateDXGIFactory1(ref Guid iid, out IntPtr f);
        [DllImport("d3d11")] static extern int D3D11CreateDevice(IntPtr adapter, int type, IntPtr soft, uint flags, IntPtr levels, uint n, uint sdk, out IntPtr dev, out int level, out IntPtr ctx);
        readonly IntPtr h; readonly int w, ht, f, sx, sy; int x, y; IntPtr output, dev, ctx, dup, stage; readonly IntPtr info = Marshal.AllocHGlobal(64), map = Marshal.AllocHGlobal(16), box = Marshal.AllocHGlobal(24);
        long retryAt;
        public Desk(IntPtr hwnd, int cx, int cy, int fw, int fh, int factor)
        {
            h = hwnd; w = fw; ht = fh; f = factor; sx = cx; sy = cy;
            try { Open(cx, cy); Again(); } catch { Dispose(); throw; }
        }
        void Open(int cx, int cy)
        {
            IntPtr mon = Win.MonitorFromWindow(h, 2), fac = IntPtr.Zero, ad = IntPtr.Zero; var g = new Guid("770aae78-f26f-4dba-a829-253c83d1b387"); Com.Ok(CreateDXGIFactory1(ref g, out fac));
            IntPtr d = Marshal.AllocHGlobal(96);
            try
            {
                for (uint a = 0; output == IntPtr.Zero && Com.Fn<Com.FUO>(fac, 7)(fac, a, out ad) >= 0; a++)
                {
                    IntPtr o;
                    for (uint i = 0; output == IntPtr.Zero && Com.Fn<Com.FUO>(ad, 7)(ad, i, out o) >= 0; i++)
                    {
                        Com.Ok(Com.Fn<Com.FP>(o, 7)(o, d));
                        // (a screen that stands on its side comes lying down: not for us)
                        if (Marshal.ReadIntPtr(d, 88) == mon && Marshal.ReadInt32(d, 84) <= 1)
                        {
                            x = cx - Marshal.ReadInt32(d, 64); y = cy - Marshal.ReadInt32(d, 68); output = Com.Ask(o, "00cddea8-939b-4b83-a340-a685226666cc"); int lv;
                            Com.Ok(D3D11CreateDevice(ad, 0, IntPtr.Zero, 0x20, IntPtr.Zero, 0, 7, out dev, out lv, out ctx));
                        }
                        Com.Drop(ref o);
                    }
                    Com.Drop(ref ad);
                }
            }
            finally { Marshal.FreeHGlobal(d); Com.Drop(ref ad); Com.Drop(ref fac); }
            if (output == IntPtr.Zero) throw new COMException("no screen");
            var t = new uint[] { (uint)(w * f), (uint)(ht * f), 1, 1, 87, 1, 0, 3, 0, 0x20000, 0 }; fixed (uint* p = t) Com.Ok(Com.Fn<Com.FPPO>(dev, 5)(dev, (IntPtr)p, IntPtr.Zero, out stage));
            var bx = new int[] { x, y, 0, x + w * f, y + ht * f, 1 }; Marshal.Copy(bx, 0, box, 6);
        }
        // nothing but the game may get on the film: it is in front, and the middle and the four corners of what is taken are its own
        bool Mine()
        {
            if (!Film.Force && Win.GetForegroundWindow() != h) return false; int a = w * f, b = ht * f;
            foreach (var p in new[] { new Win.POINT { x = sx + a / 2, y = sy + b / 2 }, new Win.POINT { x = sx + 4, y = sy + 4 }, new Win.POINT { x = sx + a - 5, y = sy + 4 }, new Win.POINT { x = sx + 4, y = sy + b - 5 }, new Win.POINT { x = sx + a - 5, y = sy + b - 5 } })
                if (Win.GetAncestor(Win.WindowFromPoint(p), 2) != h) return false;
            return true;
        }
        void Again() { Com.Drop(ref dup); Com.Ok(Com.Fn<Com.FPO>(output, 22)(output, dev, out dup)); }
        public bool Take(byte[] o)
        {
            if (!Mine()) return false;
            if (dup == IntPtr.Zero) { if (Environment.TickCount - retryAt < 500) return false; retryAt = Environment.TickCount; try { Again(); } catch (COMException) { return false; } }
            IntPtr res; int hr = Com.Fn<Com.FAcquire>(dup, 8)(dup, 20, info, out res);
            if (hr == unchecked((int)0x887A0027)) return false;                                  // nothing new on the screen
            if (hr < 0) { Com.Drop(ref dup); return false; }                                      // the screen changed its mode: once more from the start
            bool ok = false; IntPtr tex = IntPtr.Zero;
            try
            {
                if (Marshal.ReadInt64(info) != 0)
                {
                    tex = Com.Ask(res, "6f15aaf2-d208-4e89-9ab4-489535d34f9c"); Com.Fn<Com.FCopy>(ctx, 46)(ctx, stage, 0, 0, 0, 0, tex, 0, box);
                    if (Com.Fn<Com.FMap>(ctx, 14)(ctx, stage, 0, 1, 0, map) >= 0)
                    {
                        // still in front? else it may be something else that was seen
                        if (Mine()) { Pix.Nv12((byte*)Marshal.ReadIntPtr(map), Marshal.ReadInt32(map, 8), w, ht, f, o); ok = true; }
                        Com.Fn<Com.FUnmap>(ctx, 15)(ctx, stage, 0);
                    }
                }
            }
            finally { Com.Drop(ref tex); Com.Drop(ref res); if (Com.Fn<Com.F0>(dup, 14)(dup) < 0) Com.Drop(ref dup); }
            return ok;
        }
        public void Dispose() { Com.Drop(ref dup); Com.Drop(ref stage); Com.Drop(ref ctx); Com.Drop(ref dev); Com.Drop(ref output); Marshal.FreeHGlobal(info); Marshal.FreeHGlobal(map); Marshal.FreeHGlobal(box); }
    }

    // the game's window alone
    unsafe class Pane : ILook
    {
        readonly IntPtr h, dc, bmp, bits; readonly int W, H, x, y, w, ht, f;
        public Pane(IntPtr hwnd, int winW, int winH, int cx, int cy, int fw, int fh, int factor)
        {
            h = hwnd; W = winW; H = winH; x = cx; y = cy; w = fw; ht = fh; f = factor; IntPtr s = Win.GetDC(IntPtr.Zero); dc = Win.CreateCompatibleDC(s);
            bmp = Win.CreateDIBSection(s, new[] { 40, W, -H, 1 | 32 << 16, 0, 0, 0, 0, 0, 0 }, 0, out bits, IntPtr.Zero, 0); Win.ReleaseDC(IntPtr.Zero, s);
            if (bmp == IntPtr.Zero) throw new COMException("no picture"); Win.SelectObject(dc, bmp);
        }
        public bool Take(byte[] o)
        {
            Win.RECT r; if (!Win.Client(h, out r) || r.r - r.l != W || r.b - r.t != H || !Win.PrintWindow(h, dc, 3)) return false;
            Pix.Nv12((byte*)bits + y * W * 4 + x * 4, W * 4, w, ht, f, o); return true;
        }
        public void Dispose() { Win.DeleteDC(dc); Win.DeleteObject(bmp); }
    }

    // Media Foundation
    static class Mf
    {
        [DllImport("mfplat")] static extern int MFStartup(int v, int f);
        [DllImport("mfplat")] static extern int MFCreateMediaType(out IntPtr t);
        [DllImport("mfplat")] static extern int MFCreateAttributes(out IntPtr a, uint n);
        [DllImport("mfplat")] static extern int MFCreateSample(out IntPtr s);
        [DllImport("mfplat")] static extern int MFCreateMemoryBuffer(uint n, out IntPtr b);
        [DllImport("mfreadwrite", CharSet = CharSet.Unicode)] static extern int MFCreateSinkWriterFromURL(string url, IntPtr stream, IntPtr attr, out IntPtr w);
        [DllImport("mfreadwrite", CharSet = CharSet.Unicode)] static extern int MFCreateSourceReaderFromURL(string url, IntPtr attr, out IntPtr r);
        static readonly Guid MAJOR = new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f"), SUB = new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5"), RATE = new Guid("20332624-fb0d-4d9e-bd0d-cbf6786c102e"), INTER = new Guid("e2724bb8-e676-4806-b4b2-a8d6efb44ccd"),
            SIZE = new Guid("1652c33d-d6b2-4012-b834-72030849a37d"), FPS = new Guid("c459a2e8-3d2c-4e44-b132-fee5156c7bb0"), PAR = new Guid("c6376a1e-8d0a-4027-be45-6d9a0ad39bb6"), PROFILE = new Guid("ad76a80b-2d5c-4e0b-b375-64e520137036"),
            MATRIX = new Guid("3e23d450-2c75-4d25-a00e-b91670d12327"), RANGE = new Guid("c21b8ee5-b956-4071-8daf-325edf5cab11"), PRIM = new Guid("dbfbe4d7-0740-4ee0-8192-850ab0e21935"), TRANS = new Guid("5fb0fce9-be5c-4935-a811-ec838f8eed93"),
            BITS = new Guid("f2deb57f-40fa-4764-aa33-ed4f2d1ff669"), HZ = new Guid("5faeeae7-0290-4c31-9e8a-c534f68d9dba"), CH = new Guid("37e48bf5-645e-4c5b-89de-ada9e29b696a"), BPS = new Guid("1aab75c8-cfef-451c-ab95-ac034b8e1731"), ALIGN = new Guid("322de230-9eeb-43bd-ab7a-ff412251541d"),
            FREE = new Guid("08b845d8-2b74-4afe-9d53-be16d2d5ae4f"), CONTROL = new Guid("1c0608e9-370c-4710-8a58-cb6181c42423"), MEAN = new Guid("f7222374-2144-4815-b550-a37f8e12ee52"), MAX = new Guid("9651eae4-39b9-4ebf-85ef-d7f444ec7465"), GOP = new Guid("95f31b26-95a4-41aa-9303-246a7fc6eef1"), BPIC = new Guid("8d390aac-dc5c-4200-b57f-814d04babab2");
        static readonly Guid QUALITY = new Guid("fcbf57a3-7ea5-4b0c-9644-69b40c39c391"); const uint GOOD = 80;        // (of 100)
        static Guid Kind(string four) { return new Guid(four + "-0000-0010-8000-00AA00389B71"); }
        static readonly Guid VIDEO = Kind("73646976"), AUDIO = Kind("73647561"), H264 = Kind("34363248"), NV12 = Kind("3231564E"), PCM = Kind("00000001"), AAC = Kind("00001610");
        static bool up; static readonly object gate = new object();
        public static void Up() { lock (gate) if (!up) { Win.CoInitializeEx(IntPtr.Zero, 0); Com.Ok(MFStartup(0x20070, 1)); up = true; } }
        static void U(IntPtr t, Guid k, uint v) { Com.Ok(Com.Fn<Com.FGU>(t, 21)(t, ref k, v)); }
        static void L(IntPtr t, Guid k, uint a, uint b) { Com.Ok(Com.Fn<Com.FGL>(t, 22)(t, ref k, (ulong)a << 32 | b)); }
        static void G(IntPtr t, Guid k, Guid v) { Com.Ok(Com.Fn<Com.FGG>(t, 24)(t, ref k, ref v)); }

        public static IntPtr Writer(string file)
        {
            IntPtr a = IntPtr.Zero, w; try { Com.Ok(MFCreateAttributes(out a, 1)); U(a, FREE, 1); Com.Ok(MFCreateSinkWriterFromURL(file, IntPtr.Zero, a, out w)); return w; } finally { Com.Drop(ref a); }
        }
        static uint Add(IntPtr w, IntPtr type) { uint n; Com.Ok(Com.Fn<Com.FPOu>(w, 3)(w, type, out n)); return n; }
        static void Input(IntPtr w, uint n, IntPtr type, IntPtr how) { Com.Ok(Com.Fn<Com.FUPP>(w, 4)(w, n, type, how)); }
        public static uint Picture(IntPtr w, int width, int height, int fps, bool even)
        {
            IntPtr o = IntPtr.Zero, i = IntPtr.Zero, p = IntPtr.Zero;
            try
            {
                Com.Ok(MFCreateMediaType(out o)); Com.Ok(MFCreateMediaType(out i));
                foreach (var t in new[] { o, i })
                {
                    G(t, MAJOR, VIDEO); G(t, SUB, t == o ? H264 : NV12); U(t, INTER, 2); L(t, SIZE, (uint)width, (uint)height); L(t, FPS, (uint)fps, 1); L(t, PAR, 1, 1); U(t, MATRIX, 1); U(t, RANGE, 2); U(t, PRIM, 2); U(t, TRANS, 5);
                }
                uint bits = (uint)Math.Min(6000000.0, 5000000.0 * width * height / (1280 * 720)); U(o, RATE, bits); U(o, PROFILE, 100); uint n = Add(w, o);
                // even: every picture as good as the last one, and as many bits as that takes (a still street needs next to
                // none, a crowd in the rain ten times as many). Without it: a mean, with room above it.
                // Every second second a whole picture, none that waits for a later one
                Com.Ok(MFCreateAttributes(out p, 5)); if (even) { U(p, CONTROL, 3); U(p, QUALITY, GOOD); } else { U(p, CONTROL, 1); U(p, MEAN, bits); U(p, MAX, bits * 2); } U(p, GOP, (uint)fps * 2); U(p, BPIC, 0);
                Input(w, n, i, p); return n;
            }
            finally { Com.Drop(ref p); Com.Drop(ref o); Com.Drop(ref i); }
        }
        static uint Voice(IntPtr w)
        {
            IntPtr o = IntPtr.Zero, i = IntPtr.Zero;
            try
            {
                Com.Ok(MFCreateMediaType(out o)); Com.Ok(MFCreateMediaType(out i)); foreach (var t in new[] { o, i }) { G(t, MAJOR, AUDIO); G(t, SUB, t == o ? AAC : PCM); U(t, BITS, 16); U(t, HZ, Dsp.RATE); U(t, CH, 1); }
                U(o, BPS, 20000); U(i, ALIGN, 2); U(i, BPS, Dsp.RATE * 2); uint n = Add(w, o); Input(w, n, i, IntPtr.Zero); return n;
            }
            finally { Com.Drop(ref o); Com.Drop(ref i); }
        }
        public static void Begin(IntPtr w) { Com.Ok(Com.Fn<Com.F0>(w, 5)(w)); }
        public static void End(IntPtr w) { Com.Ok(Com.Fn<Com.F0>(w, 11)(w)); }
        public static void Write(IntPtr w, uint n, byte[] data, int len, long at, long dur)
        {
            IntPtr b = IntPtr.Zero, s = IntPtr.Zero, p; uint m, c;
            try
            {
                Com.Ok(MFCreateMemoryBuffer((uint)len, out b)); Com.Ok(Com.Fn<Com.FLock>(b, 3)(b, out p, out m, out c)); Marshal.Copy(data, 0, p, len); Com.Fn<Com.F0>(b, 4)(b); Com.Ok(Com.Fn<Com.FU>(b, 6)(b, (uint)len));
                Com.Ok(MFCreateSample(out s)); Com.Ok(Com.Fn<Com.FP>(s, 42)(s, b)); Com.Ok(Com.Fn<Com.FL>(s, 36)(s, at)); Com.Ok(Com.Fn<Com.FL>(s, 38)(s, dur)); Com.Ok(Com.Fn<Com.FUP>(w, 6)(w, n, s));
            }
            finally { Com.Drop(ref b); Com.Drop(ref s); }
        }

        // tests: the brightness of every picture of a film
        delegate int FSet(IntPtr t, uint st, IntPtr res, IntPtr type);
        public static void Decode(string file, int w, int h, Action<int, byte[]> each)
        {
            Up(); IntPtr r = IntPtr.Zero, s = IntPtr.Zero, t = IntPtr.Zero, b = IntPtr.Zero, p; int n = 0; var o = new byte[w * h];
            try
            {
                Com.Ok(MFCreateSourceReaderFromURL(file, IntPtr.Zero, out r)); Com.Ok(MFCreateMediaType(out t)); G(t, MAJOR, VIDEO); G(t, SUB, NV12); Com.Ok(Com.Fn<FSet>(r, 7)(r, 0xFFFFFFFC, IntPtr.Zero, t));
                while (true)
                {
                    uint a, f, m, c; long tm; Com.Ok(Com.Fn<Com.FRead>(r, 9)(r, 0xFFFFFFFC, 0, out a, out f, out tm, out s));
                    if (s != IntPtr.Zero) { Com.Ok(Com.Fn<Com.FO>(s, 41)(s, out b)); Com.Ok(Com.Fn<Com.FLock>(b, 3)(b, out p, out m, out c)); Marshal.Copy(p, o, 0, w * h); Com.Fn<Com.F0>(b, 4)(b); Com.Drop(ref b); Com.Drop(ref s); each(n++, o); }
                    if ((f & 2) != 0) break;
                }
            }
            finally { Com.Drop(ref b); Com.Drop(ref s); Com.Drop(ref t); Com.Drop(ref r); }
        }

        // tests: how many pictures are in a film, how long picture and sound last
        public static int Count(string file, out double picture, out double sound)
        {
            Up(); int n = 0; picture = sound = 0; IntPtr r = IntPtr.Zero, s = IntPtr.Zero;
            try
            {
                Com.Ok(MFCreateSourceReaderFromURL(file, IntPtr.Zero, out r));
                foreach (uint st in new[] { 0xFFFFFFFC, 0xFFFFFFFD })
                    while (true)
                    {
                        uint a, f; long t; if (Com.Fn<Com.FRead>(r, 9)(r, st, 0, out a, out f, out t, out s) < 0) break;
                        if (s != IntPtr.Zero) { long d; Com.Ok(Com.Fn<Com.FLO>(s, 37)(s, out d)); double e = (t + d) / 1e7; if (st == 0xFFFFFFFC) { n++; picture = Math.Max(picture, e); } else sound = Math.Max(sound, e); }
                        Com.Drop(ref s); if ((f & 2) != 0) break;
                    }
                return n;
            }
            finally { Com.Drop(ref s); Com.Drop(ref r); }
        }

        // the film as it is and a voice that begins voiceAt seconds into it, in one file that ends with the voice
        public static void Mix(string film, float[] voice, double voiceAt, string to)
        {
            Up(); const long SEC = 10000000; int skip = Math.Max(0, (int)(-voiceAt * Dsp.RATE)), lead = Math.Max(0, (int)(voiceAt * Dsp.RATE)), total = lead + Math.Max(0, voice.Length - skip); long end = (long)total * SEC / Dsp.RATE;
            IntPtr r = IntPtr.Zero, t = IntPtr.Zero, w = IntPtr.Zero, s = IntPtr.Zero; string tmp = to + ".part.mp4";
            try
            {
                Com.Ok(MFCreateSourceReaderFromURL(film, IntPtr.Zero, out r)); Com.Ok(Com.Fn<Com.FUUO>(r, 5)(r, 0xFFFFFFFC, 0, out t)); w = Writer(tmp); uint v = Add(w, t); Input(w, v, t, IntPtr.Zero); uint a = Voice(w); Begin(w);
                int at = 0; long pic = -1; bool more = true; var chunk = new byte[Dsp.RATE / 5 * 2];
                while (more || at < total)
                {
                    // the voice a little ahead of the picture
                    while (at < total && (!more || (long)at * SEC / Dsp.RATE <= pic + SEC / 2))
                    {
                        int n = Math.Min(chunk.Length / 2, total - at);
                        for (int i = 0; i < n; i++) { int k = at + i - lead + skip; float x = at + i < lead ? 0 : voice[k]; short q = (short)Math.Max(-32768, Math.Min(32767, x * 32767)); chunk[2 * i] = (byte)q; chunk[2 * i + 1] = (byte)(q >> 8); }
                        Write(w, a, chunk, n * 2, (long)at * SEC / Dsp.RATE, (long)n * SEC / Dsp.RATE); at += n;
                    }
                    if (!more) continue;
                    uint act, fl; long tm; Com.Ok(Com.Fn<Com.FRead>(r, 9)(r, 0xFFFFFFFC, 0, out act, out fl, out tm, out s));
                    if (s != IntPtr.Zero && tm < end) { Com.Ok(Com.Fn<Com.FUP>(w, 6)(w, v, s)); pic = tm; }
                    Com.Drop(ref s); if ((fl & 2) != 0 || tm >= end) more = false;
                }
                End(w); Com.Drop(ref w); if (File.Exists(to)) File.Delete(to); File.Move(tmp, to);
            }
            finally { Com.Drop(ref s); Com.Drop(ref t); Com.Drop(ref r); Com.Drop(ref w); try { if (File.Exists(tmp)) File.Delete(tmp); } catch (IOException) { } }
        }
    }

    // one take
    public class Film
    {
        public const int FPS = 24; const int LATE = 8;        // (a picture that is not there after so many turns is left out)
        public static int Pid; public static IntPtr Test; public static bool Quiet, Force;       // tests: this process, this window, open nothing, look at the screen though the window is small
        public string Error = ""; public int W, H, Real, Shown; public bool Full;
        readonly string file; readonly View view; readonly Stopwatch clock = new Stopwatch(); volatile bool stop; Thread thread; readonly Dictionary<int, byte[]> got = new Dictionary<int, byte[]>(); readonly Stack<byte[]> pool = new Stack<byte[]>(); int next;
        public Film(string to, View v) { file = to; view = v; }
        public double Now { get { return clock.Elapsed.TotalSeconds; } }
        public void Start() { clock.Start(); thread = new Thread(Shoot) { IsBackground = true, Priority = ThreadPriority.BelowNormal }; thread.Start(); }
        public void Stop() { stop = true; }
        public bool Wait(int ms) { return thread.Join(ms) && Error == ""; }

        byte[] Sheet() { lock (got) if (pool.Count > 0) return pool.Pop(); return new byte[W * H * 3 / 2]; }
        void Back(byte[] b) { lock (got) if (b != null && pool.Count < 12) pool.Push(b); }

        void Hand(ILook look)
        {
            Win.RealPixels();
            try
            {
                while (!stop)
                {
                    int n; lock (got) { n = Math.Max(next, (int)(Now * FPS)); next = n + 1; }
                    double wait = (double)n / FPS - Now; if (wait > 0) Thread.Sleep((int)(wait * 1000) + 1);
                    if (stop) break; var b = Sheet(); if (look.Take(b)) lock (got) { got[n] = b; Real++; } else Back(b);
                }
            }
            catch (Exception e) { Error = "picture " + What(e); } finally { look.Dispose(); }
        }

        void Shoot()
        {
            IntPtr w = IntPtr.Zero; var hands = new List<Thread>(); Win.timeBeginPeriod(1);
            try
            {
                Win.RealPixels(); IntPtr h = Test != IntPtr.Zero ? Test : Win.Game(Pid); Win.RECT r; if (h == IntPtr.Zero || !Win.Client(h, out r)) { Error = "nogame"; return; }
                int gw = r.r - r.l, gh = r.b - r.t, cw = (int)(view.W * gw), f = (cw + 1919) / 1920; W = cw / f & ~1; H = (int)(view.H * gh) / f & ~1; int x = (int)Math.Round(view.X * gw), y = (int)Math.Round(view.Y * gh);
                x = Math.Max(0, Math.Min(x, gw - W * f)); y = Math.Max(0, Math.Min(y, gh - H * f));
                // does it fill its screen? then only the screen itself can be looked at
                Full = Force || Fills(h, r); var looks = new List<ILook>();
                if (Full) try { looks.Add(new Desk(h, r.l + x, r.t + y, W, H, f)); } catch (COMException) { Full = false; }
                if (!Full) for (int i = 0; i < 3; i++) looks.Add(new Pane(h, gw, gh, x, y, W, H, f));       // (one waits for the next frame of the screen: three take turns)
                foreach (var l in looks) { var one = l; var t = new Thread(() => Hand(one)) { IsBackground = true, Priority = ThreadPriority.BelowNormal }; hands.Add(t); t.Start(); }
                Mf.Up(); uint st; w = Mf.Writer(file);
                try { st = Mf.Picture(w, W, H, FPS, true); Mf.Begin(w); }
                catch (COMException) { Com.Drop(ref w); w = Mf.Writer(file); st = Mf.Picture(w, W, H, FPS, false); Mf.Begin(w); }        // an encoder that knows no even quality
                byte[] last = null; int n = 0, first = -1; long seen = -1; const long SEC = 10000000;
                while (true)
                {
                    bool over = stop; int due = over ? (int)(Now * FPS) : (int)(Now * FPS) - LATE;
                    if (over) foreach (var t in hands) t.Join(500);
                    for (; n <= due; n++)
                    {
                        byte[] b; lock (got) { if (got.TryGetValue(n, out b)) got.Remove(n); }
                        if (b != null) { Back(last); last = b; long k = Sum(b); if (k != seen) { seen = k; Shown++; } }
                        if (last == null) continue; if (first < 0) first = n;
                        // (before the first picture came: that one)
                        long a = first == n ? 0 : (long)n * SEC / FPS; Mf.Write(w, st, last, last.Length, a, (long)(n + 1) * SEC / FPS - a);
                    }
                    if (over) break; Thread.Sleep(10);
                }
                if (first < 0) { Error = Error == "" ? "nopicture" : Error; return; }
                Mf.End(w); if (Shown < 3 && n > 3 * FPS) Error = "still";
            }
            catch (DllNotFoundException) { Error = "nomedia"; } catch (IOException) { Error = "file"; } catch (Exception e) { Error = "film " + What(e); }
            finally { stop = true; foreach (var t in hands) t.Join(1000); Com.Drop(ref w); Win.timeEndPeriod(1); if (Error != "") try { File.Delete(file); } catch (IOException) { } }
        }
        // opens it with whatever plays films on this computer. A full screen game has to step aside for that
        public static void Show(string mp4)
        {
            IntPtr h = Test != IntPtr.Zero ? Test : Win.Game(Pid); Win.RECT r; Win.RealPixels();
            if (h != IntPtr.Zero && Win.Client(h, out r) && Fills(h, r)) { Win.ShowWindowAsync(h, 6); Thread.Sleep(350); }
            if (!Quiet) try { Process.Start(new ProcessStartInfo(mp4) { UseShellExecute = true }); } catch (System.ComponentModel.Win32Exception) { Process.Start("explorer.exe", "/select,\"" + mp4 + "\""); }
        }
        static string What(Exception e) { var c = e as COMException; return c != null ? c.ErrorCode.ToString("x") : e.GetType().Name; }
        static long Sum(byte[] b) { long k = 17; for (int i = 0; i < b.Length; i += 97) k = k * 31 + b[i]; return k; }
        [StructLayout(LayoutKind.Sequential)] struct MON { public int size; public Win.RECT all, work; public int flags; }
        [DllImport("user32")] static extern bool GetMonitorInfoW(IntPtr m, ref MON i);
        static bool Fills(IntPtr h, Win.RECT r)
        {
            var m = new MON { size = Marshal.SizeOf(typeof(MON)) }; if (Win.GetForegroundWindow() != h || !GetMonitorInfoW(Win.MonitorFromWindow(h, 2), ref m)) return false;
            return r.l <= m.all.l && r.t <= m.all.t && r.r >= m.all.r && r.b >= m.all.b;
        }
    }
}
