// Before The Fall, press recorder: the microphone and the loudspeaker, straight from Windows (winmm). Nothing to install.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace BtfPress
{
    static class Native
    {
        [StructLayout(LayoutKind.Sequential)] public struct Fmt { public short tag, ch; public int rate, bps; public short align, bits, extra; }
        [StructLayout(LayoutKind.Sequential)] public struct Hdr { public IntPtr data; public int len, used; public IntPtr user; public int flags, loops; public IntPtr next, res; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] public struct InCaps { public short mid, pid; public int ver; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string name; public int formats; public short ch, res; }
        [DllImport("winmm")] public static extern int waveInGetNumDevs();
        [DllImport("winmm", CharSet = CharSet.Unicode)] public static extern int waveInGetDevCapsW(IntPtr id, ref InCaps c, int size);
        [DllImport("winmm")] public static extern int waveInOpen(out IntPtr h, int dev, ref Fmt f, IntPtr cb, IntPtr inst, int flags);
        [DllImport("winmm")] public static extern int waveInPrepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm")] public static extern int waveInUnprepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm")] public static extern int waveInAddBuffer(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm")] public static extern int waveInStart(IntPtr h);
        [DllImport("winmm")] public static extern int waveInReset(IntPtr h);
        [DllImport("winmm")] public static extern int waveInClose(IntPtr h);
        [DllImport("winmm")] public static extern int waveOutOpen(out IntPtr h, int dev, ref Fmt f, IntPtr cb, IntPtr inst, int flags);
        [DllImport("winmm")] public static extern int waveOutPrepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm")] public static extern int waveOutUnprepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm")] public static extern int waveOutWrite(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm")] public static extern int waveOutReset(IntPtr h);
        [DllImport("winmm")] public static extern int waveOutClose(IntPtr h);
        public const int DONE = 1, PREPARED = 2;
        public static readonly int HDR = Marshal.SizeOf(typeof(Hdr));
        public static Fmt Mono() { return new Fmt { tag = 1, ch = 1, rate = Dsp.RATE, bps = Dsp.RATE * 2, align = 2, bits = 16, extra = 0 }; }

        public class Buf
        {
            public IntPtr hdr, data; public int size;
            public Buf(int bytes)
            {
                size = bytes; data = Marshal.AllocHGlobal(bytes); hdr = Marshal.AllocHGlobal(HDR);
                Marshal.StructureToPtr(new Hdr { data = data, len = bytes }, hdr, false);
            }
            public Hdr Get() { return (Hdr)Marshal.PtrToStructure(hdr, typeof(Hdr)); }
            public void Free() { Marshal.FreeHGlobal(data); Marshal.FreeHGlobal(hdr); }
        }
    }

    public interface ISource { bool Open(); void Close(); bool IsOpen { get; } int Read(float[] into); }

    public class Mic : ISource
    {
        public int Device = -1; public string Error = "";
        const int N = 1764;                       // 40 ms; a second of them lies ready, for when the computer is busy
        IntPtr h; readonly List<Native.Buf> bufs = new List<Native.Buf>(); int next;
        public bool IsOpen { get { return h != IntPtr.Zero; } }
        public static List<string> Names()
        {
            var o = new List<string>();
            for (int i = 0; i < Native.waveInGetNumDevs(); i++) { var c = new Native.InCaps(); Native.waveInGetDevCapsW((IntPtr)i, ref c, Marshal.SizeOf(c)); o.Add(c.name); }
            return o;
        }
        public bool Open()
        {
            if (IsOpen) return true;
            var f = Native.Mono(); int e = Native.waveInOpen(out h, Device, ref f, IntPtr.Zero, IntPtr.Zero, 0);
            if (e != 0) { h = IntPtr.Zero; Error = e == 2 || e == 6 ? "nomic" : "mic" + e; return false; }
            next = 0;
            for (int i = 0; i < 25; i++) { var b = new Native.Buf(N * 2); Native.waveInPrepareHeader(h, b.hdr, Native.HDR); Native.waveInAddBuffer(h, b.hdr, Native.HDR); bufs.Add(b); }
            e = Native.waveInStart(h);
            if (e != 0) { Error = "mic" + e; Close(); return false; }
            Error = ""; return true;
        }
        public int Read(float[] into)
        {
            if (!IsOpen) return 0;
            var b = bufs[next]; var k = b.Get(); if ((k.flags & Native.DONE) == 0) return 0;
            int n = Math.Min(into.Length, k.used / 2); var raw = new short[Math.Max(1, k.used / 2)]; Marshal.Copy(b.data, raw, 0, k.used / 2);
            for (int i = 0; i < n; i++) into[i] = raw[i] / 32768f;
            Native.waveInUnprepareHeader(h, b.hdr, Native.HDR);
            Marshal.StructureToPtr(new Native.Hdr { data = b.data, len = b.size }, b.hdr, false);
            Native.waveInPrepareHeader(h, b.hdr, Native.HDR); Native.waveInAddBuffer(h, b.hdr, Native.HDR);
            next = (next + 1) % bufs.Count; return n;
        }
        public void Close()
        {
            if (!IsOpen) return;
            Native.waveInReset(h); foreach (var b in bufs) { Native.waveInUnprepareHeader(h, b.hdr, Native.HDR); b.Free(); }
            bufs.Clear(); Native.waveInClose(h); h = IntPtr.Zero;
        }
    }

    // a wav file in place of the microphone, at the speed of the clock (the tests)
    public class WavSource : ISource
    {
        readonly float[] s; int at; DateTime t0; bool open; public WavSource(string path) { s = Dsp.ReadWav(path); }
        public bool IsOpen { get { return open; } }
        public bool Open() { if (!open) { open = true; t0 = DateTime.UtcNow.AddSeconds(-(double)at / Dsp.RATE); } return true; }
        public void Close() { open = false; }
        public int Read(float[] into)
        {
            int due = (int)((DateTime.UtcNow - t0).TotalSeconds * Dsp.RATE) - at, n = Math.Min(into.Length, 1764); if (!open || due < n) return 0;
            for (int i = 0; i < n; i++) into[i] = at + i < s.Length ? s[at + i] : 0; at += n; return n;
        }
    }

    // plays one recording; the loudness follows the game (how far the television is)
    public class Player
    {
        IntPtr h; float[] s; int at, next; readonly List<Native.Buf> bufs = new List<Native.Buf>(); readonly bool[] sent = new bool[4];
        public double Volume = 1; const int N = 1764; public bool Mute;
        public bool Playing { get { return s != null; } }
        public bool Start(float[] what)
        {
            Stop(); s = what; at = next = 0;
            if (Mute) return true;
            var f = Native.Mono(); if (Native.waveOutOpen(out h, -1, ref f, IntPtr.Zero, IntPtr.Zero, 0) != 0) { h = IntPtr.Zero; s = null; return false; }
            for (int i = 0; i < 4; i++) { var b = new Native.Buf(N * 2); Native.waveOutPrepareHeader(h, b.hdr, Native.HDR); bufs.Add(b); sent[i] = false; }
            Step(); return true;
        }
        public void Step()
        {
            if (s == null) return;
            if (Mute) { at += N / 2; if (at >= s.Length) s = null; return; }
            for (int k = 0; k < 4; k++)
            {
                var b = bufs[next]; if (sent[next] && (b.Get().flags & Native.DONE) == 0) return;
                if (at >= s.Length) { bool all = true; for (int i = 0; i < 4; i++) if (sent[i] && (bufs[i].Get().flags & Native.DONE) == 0) all = false; if (all) Stop(); return; }
                var raw = new short[N]; for (int i = 0; i < N; i++) raw[i] = (short)(at + i < s.Length ? Math.Max(-1, Math.Min(1, s[at + i] * Volume)) * 32767 : 0);
                Marshal.Copy(raw, 0, b.data, N); at += N; Native.waveOutWrite(h, b.hdr, Native.HDR); sent[next] = true; next = (next + 1) % 4;
            }
        }
        public void Stop()
        {
            s = null; if (h == IntPtr.Zero) return;
            Native.waveOutReset(h); foreach (var b in bufs) { Native.waveOutUnprepareHeader(h, b.hdr, Native.HDR); b.Free(); }
            bufs.Clear(); Native.waveOutClose(h); h = IntPtr.Zero;
        }
    }
}
