using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;

namespace BraviaRemote
{
    // Live TV screen: "adb screenrecord" streams H.264 from the TV, ffmpeg decodes it to raw BGRA frames.
    // screenrecord stops after 3 minutes, so the pipeline restarts itself in a loop until Stop().
    class TvStream
    {
        public const int W = 1280, H = 720, FrameBytes = W * H * 4;

        readonly string adb, ffmpeg, target;
        readonly object gate = new object();
        byte[] latest = new byte[FrameBytes], back = new byte[FrameBytes];
        long frameNo;
        volatile bool running;
        Process rec, dec;
        Thread worker;

        public string Error { get; private set; }
        public long FrameNo { get { return Interlocked.Read(ref frameNo); } }

        public TvStream(string adb, string ffmpeg, string target)
        {
            this.adb = adb; this.ffmpeg = ffmpeg; this.target = target;
        }

        public static string FindFfmpeg()
        {
            var list = new List<string>
            {
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ffmpeg.exe")
            };
            foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
                if (dir.Trim().Length > 0) list.Add(Path.Combine(dir.Trim(), "ffmpeg.exe"));
            try
            {
                var winget = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WinGet\Packages");
                if (Directory.Exists(winget))
                    list.AddRange(Directory.GetDirectories(winget, "*FFmpeg*").SelectMany(d => Directory.GetFiles(d, "ffmpeg.exe", SearchOption.AllDirectories)));
            }
            catch { }
            list.Add(@"C:\Program Files\SteelSeries\GG\apps\moments\ffmpeg.exe");
            return list.FirstOrDefault(File.Exists);
        }

        // Copies the newest frame into dest; returns its number (0 = none yet).
        public long CopyLatest(byte[] dest)
        {
            lock (gate)
            {
                Buffer.BlockCopy(latest, 0, dest, 0, FrameBytes);
                return frameNo;
            }
        }

        public void Start()
        {
            if (running) return;
            running = true;
            worker = new Thread(Loop) { IsBackground = true, Name = "TvStream" };
            worker.Start();
        }

        public void Stop()
        {
            running = false;
            Kill();
        }

        void Kill()
        {
            foreach (var p in new[] { rec, dec })
                try { if (p != null && !p.HasExited) p.Kill(); } catch { }
        }

        static Process Launch(string exe, string args, bool stdin)
        {
            return Process.Start(new ProcessStartInfo(exe, args)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = stdin,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            });
        }

        void Loop()
        {
            while (running)
            {
                var gotFrame = false;
                try
                {
                    rec = Launch(adb, "-s " + target + " exec-out screenrecord --output-format=h264 --size " + W + "x" + H + " --bit-rate 8000000 --time-limit 180 -", false);
                    dec = Launch(ffmpeg, "-hide_banner -loglevel error -flags low_delay -probesize 32 -analyzeduration 0 -framerate 60 -f h264 -i - -f rawvideo -pix_fmt bgra -s " + W + "x" + H + " -", true);
                    rec.ErrorDataReceived += (s, e) => { };
                    rec.BeginErrorReadLine();
                    dec.ErrorDataReceived += (s, e) => { };
                    dec.BeginErrorReadLine();

                    var recOut = rec.StandardOutput.BaseStream;
                    var decIn = dec.StandardInput.BaseStream;
                    var pump = new Thread(() =>
                    {
                        var buf = new byte[65536];
                        try
                        {
                            int n;
                            while (running && (n = recOut.Read(buf, 0, buf.Length)) > 0) { decIn.Write(buf, 0, n); decIn.Flush(); }
                        }
                        catch { }
                        try { decIn.Close(); } catch { }
                    }) { IsBackground = true };
                    pump.Start();

                    var decOut = dec.StandardOutput.BaseStream;
                    while (running)
                    {
                        int got = 0;
                        while (got < FrameBytes)
                        {
                            var n = decOut.Read(back, got, FrameBytes - got);
                            if (n <= 0) break;
                            got += n;
                        }
                        if (got < FrameBytes) break;
                        lock (gate)
                        {
                            var t = latest; latest = back; back = t;
                            frameNo++;
                        }
                        gotFrame = true;
                        Error = null;
                    }
                }
                catch (Exception ex) { Error = ex.Message; }
                finally { Kill(); }
                if (!running) break;
                if (!gotFrame)
                {
                    if (Error == null) Error = "No video from the TV (is it on and is network debugging allowed?)";
                    Thread.Sleep(3000);
                }
            }
        }
    }
}
