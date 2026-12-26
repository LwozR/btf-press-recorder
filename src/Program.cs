// Before The Fall, press recorder: the start of the program.
using System;
using System.Threading;
using System.Windows.Forms;

namespace BtfPress
{
    static class Program
    {
        // --dir <folder>: the press folder to use; --wav <file>: this instead of the microphone, --mute, --seconds <n>: without
        // a window, --pid <n>: this game, --quiet: opens nothing (tests)
        [STAThread] static int Main(string[] args)
        {
            string dir = null, wav = null; int secs = 0; bool mute = false;
            for (int i = 0; i < args.Length; i++)
            {
                bool more = i + 1 < args.Length;
                if (args[i] == "--dir" && more) dir = args[++i]; else if (args[i] == "--wav" && more) wav = args[++i]; else if (args[i] == "--seconds" && more) secs = int.Parse(args[++i]);
                else if (args[i] == "--pid" && more) Film.Pid = int.Parse(args[++i]); else if (args[i] == "--mute") mute = true; else if (args[i] == "--quiet") Film.Quiet = true;
            }
            var mic = new Mic(); var r = new Recorder(wav != null ? (ISource)new WavSource(wav) : mic) { FixedDir = dir }; r.Out.Mute = mute;
            if (secs > 0) { r.Start(); Thread.Sleep(secs * 1000); r.Stop(); return 0; }
            bool first; using (var one = new Mutex(true, "BTF_Press_Recorder", out first))
            {
                if (!first) { MessageBox.Show("The press recorder is already open.", "BTF Press Recorder"); return 1; }
                Application.EnableVisualStyles(); r.Start(); Application.Run(new MainWindow(r, mic));
            }
            return 0;
        }
    }
}
