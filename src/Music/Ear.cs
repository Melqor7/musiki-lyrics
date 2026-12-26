// Rhythm of the song: detects drum beats in Spotify's audio and the lyrics sway with them.
using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace MusikiLyrics
{
    [ComImport, Guid("72A22D78-CDE4-431D-B8CC-843A71199B6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IActivateOperation { void GetActivateResult(out int hr, [MarshalAs(UnmanagedType.IUnknown)] out object result); }

    [ComImport, Guid("41D949AB-9862-444A-80F6-C261334DA5EB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IActivateHandler { void ActivateCompleted(IActivateOperation op); }

    [ComImport, Guid("94EA2B94-E9CC-49E0-C0FF-EE64CA8F5B90"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IAgileObject { }

    [ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioClient
    {
        void Initialize(int mode, uint flags, long duration, long period, IntPtr format, IntPtr session);
        void GetBufferSize(out uint frames);
        void GetStreamLatency(out long latency);
        void GetCurrentPadding(out uint frames);
        void IsFormatSupported(int mode, IntPtr format, out IntPtr closest);
        void GetMixFormat(out IntPtr format);
        void GetDevicePeriod(out long def, out long min);
        void Start();
        void Stop();
        void Reset();
        void SetEventHandle(IntPtr h);
        void GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object service);
    }

    [ComImport, Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioCaptureClient
    {
        void GetBuffer(out IntPtr data, out uint frames, out uint flags, out ulong devicePos, out ulong qpc);
        void ReleaseBuffer(uint frames);
        void GetNextPacketSize(out uint frames);
    }

    public struct Beat { public bool On; public double Sway, Go, Heft, Bass; }

    // Turns drum beats into swaying left and right. Slowly comes to rest without beats.
    // Adapted from beat.rs in digit (github.com/altugcetin/digit, MIT).
    public class Ear
    {
        const double Late = 0.4, Swing = 0.52, Rest = 2.5, Pull = 4.6, Fast = 3;
        double at = -1, since, bass, usualBass, loud, usual, heft, x, v, to, turned, part, most;

        static void Spring(ref double x, ref double v, double to, double secs)
        {
            double a = x - to, b = v + Pull * a, left = Math.Exp(-Pull * secs);
            x = to + (a + b * secs) * left;
            v = (b - Pull * (a + b * secs)) * left;
        }

        // low: bass, level: overall loudness; both 0-1. now: seconds.
        public void Hear(double low, double level, double now)
        {
            if (at < 0 || now - at > Late * 4)
            {
                at = since = now; bass = usualBass = low; loud = usual = level;
                heft = x = v = to = turned = part = 0; most = 0.12;
            }
            double dt = Math.Max(0, Math.Min(2, now - at));
            Func<double, double, double, double> toward = (a, b, secs) => a + (b - a) * (1 - Math.Exp(-dt / secs));
            Spring(ref x, ref v, to, dt);
            double rise = low - bass;
            bass = low;
            usualBass = toward(usualBass, low, 0.9);
            double known = Math.Max(0.5, Math.Min(25, now - since));
            loud = toward(loud, level, 1.8);
            usual = toward(usual, level, known);
            heft = toward(heft, Math.Max(-1, Math.Min(1, (loud / Math.Max(usual, 0.03) - 1) * 2.4)) * Math.Min(1, known / 6), 0.8);
            if (rise > 0.09 && low > usualBass + 0.06 && now - turned > Swing)
            {
                double far = Math.Min(1, 0.45 + rise * 1.2); // a strong beat carries it further
                to = to > 0 ? -far : far;
                turned = now;
            }
            else if (now - turned > Rest) to = 0;
            most = Math.Max(0.12, Math.Max(low, most * Math.Exp(-dt / 14)));
            part = toward(part, low / most, low / most > part ? 0.04 : 0.3); // rises at once, falls slowly
            at = now;
        }

        public Beat Now(double now)
        {
            double age = now - at;
            if (at < 0 || age > Late) return new Beat();
            double there = 1 - Math.Max(0, Math.Min(1, (age - Late / 4) / (Late * 0.75))), px = x, pv = v;
            Spring(ref px, ref pv, to, Math.Max(0, age));
            return new Beat { On = true, Sway = px * there, Go = Math.Max(-1, Math.Min(1, pv / Fast)) * there, Heft = heft * there, Bass = part * there };
        }
    }

    // Listens to Spotify's audio only. The audio is never written or sent anywhere; 40 times a second it is reduced to two numbers
    // (bass power, loudness) and thrown away.
    public class Listener
    {
        class Handler : IActivateHandler, IAgileObject
        {
            public readonly ManualResetEvent Done = new ManualResetEvent(false);
            public int Hr; public object Result;
            public void ActivateCompleted(IActivateOperation op)
            {
                try { op.GetActivateResult(out Hr, out Result); }
                catch (Exception ex) { Hr = Marshal.GetHRForException(ex); }
                Done.Set();
            }
        }

        [DllImport("mmdevapi.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
        static extern void ActivateAudioInterfaceAsync(string path, ref Guid iid, IntPtr args, IActivateHandler handler, out IActivateOperation op);

        const int Rate = 8000, Block = 200;
        static readonly Stopwatch Watch = Stopwatch.StartNew();
        readonly Ear ear = new Ear();
        readonly object gate = new object();
        volatile bool wanted, running;
        public Action<short[], int> Heard; // raw piece of audio; only for that moment
        public string Error { get; private set; }

        public Beat Now() { lock (gate) return ear.Now(Watch.Elapsed.TotalSeconds); }

        // Starts listening when needed and stops completely when not.
        public void Want(bool on)
        {
            wanted = on;
            if (!on || running) return;
            running = true;
            var thread = new Thread(delegate()
            {
                int pause = 20;
                while (wanted)
                {
                    try { int id = SpotifyId(); if (id > 0) Capture(id); pause = 20; }
                    catch (Exception ex) { Error = ex.Message; pause = Math.Min(3000, Math.Max(300, pause * 2)); } // if the error persists, retry less and less often: 30 s - 5 min
                    for (int i = 0; i < pause && wanted; i++) Thread.Sleep(100); // Spotify closed or the audio device changed: try again
                }
                running = false;
            });
            thread.IsBackground = true;
            thread.SetApartmentState(ApartmentState.MTA);
            thread.Start();
        }

        static int SpotifyId()
        {
            Process main = Process.GetProcessesByName("Spotify").OrderBy(p => p.MainWindowHandle == IntPtr.Zero).ThenBy(p => p.Id).FirstOrDefault();
            return main == null ? 0 : main.Id;
        }

        void Capture(int processId)
        {
            IntPtr args = Marshal.AllocHGlobal(24), blob = Marshal.AllocHGlobal(12), format = Marshal.AllocHGlobal(18);
            try
            {
                Marshal.WriteInt32(blob, 0, 1); Marshal.WriteInt32(blob, 4, processId); Marshal.WriteInt32(blob, 8, 0);
                for (int i = 0; i < 24; i += 8) Marshal.WriteInt64(args, i, 0);
                Marshal.WriteInt16(args, 0, 65); Marshal.WriteInt32(args, 8, 12); Marshal.WriteIntPtr(args, 8 + IntPtr.Size, blob); // the pointer is aligned to its own size
                var handler = new Handler();
                Guid iid = typeof(IAudioClient).GUID;
                IActivateOperation op;
                ActivateAudioInterfaceAsync("VAD\\Process_Loopback", ref iid, args, handler, out op);
                if (!handler.Done.WaitOne(5000)) throw new TimeoutException("Ses arabirimi açılmadı");
                Marshal.ThrowExceptionForHR(handler.Hr);
                var client = (IAudioClient)handler.Result;
                Marshal.WriteInt16(format, 0, 1); Marshal.WriteInt16(format, 2, 1); Marshal.WriteInt32(format, 4, Rate);
                Marshal.WriteInt32(format, 8, Rate * 2); Marshal.WriteInt16(format, 12, 2); Marshal.WriteInt16(format, 14, 16); Marshal.WriteInt16(format, 16, 0);
                client.Initialize(0, 0x20000 | 0x80000000 | 0x08000000, 2000000, 0, format, IntPtr.Zero);
                Guid capId = typeof(IAudioCaptureClient).GUID;
                object service;
                client.GetService(ref capId, out service);
                var capture = (IAudioCaptureClient)service;
                client.Start();
                try { using (Process p = Process.GetProcessById(processId)) Read(capture, p); }
                finally { client.Stop(); Marshal.ReleaseComObject(capture); Marshal.ReleaseComObject(client); }
            }
            finally { Marshal.FreeHGlobal(args); Marshal.FreeHGlobal(blob); Marshal.FreeHGlobal(format); }
        }

        void Read(IAudioCaptureClient capture, Process source)
        {
            var chunk = new short[0];
            double a = 1 - Math.Exp(-2 * Math.PI * 130 / Rate), low1 = 0, low2 = 0, sumLow = 0, sum = 0, peakLow = 0.02, peak = 0.02;
            int n = 0, idle = 0;
            while (wanted)
            {
                Thread.Sleep(20);
                if (++idle > 150) { if (source.HasExited) return; idle = 0; }
                uint next;
                capture.GetNextPacketSize(out next);
                while (next > 0)
                {
                    IntPtr data; uint frames, flags; ulong pos, qpc;
                    capture.GetBuffer(out data, out frames, out flags, out pos, out qpc);
                    if (chunk.Length < frames) chunk = new short[frames];
                    if ((flags & 2) == 0) Marshal.Copy(data, chunk, 0, (int)frames); else Array.Clear(chunk, 0, (int)frames);
                    capture.ReleaseBuffer(frames);
                    if (Heard != null) Heard(chunk, (int)frames);
                    for (int i = 0; i < frames; i++)
                    {
                        double s = chunk[i] / 32768.0;
                        low1 += a * (s - low1); low2 += a * (low1 - low2); // keep only the bass
                        sumLow += low2 * low2; sum += s * s;
                        if (++n < Block) continue;
                        double rmsLow = Math.Sqrt(sumLow / n), rms = Math.Sqrt(sum / n);
                        // Whatever the volume, the highest of the last 20 seconds counts as 1.
                        peakLow = Math.Max(0.004, Math.Max(rmsLow, peakLow * 0.99875)); peak = Math.Max(0.004, Math.Max(rms, peak * 0.99875));
                        lock (gate) ear.Hear(rmsLow / peakLow, rms / peak, Watch.Elapsed.TotalSeconds);
                        n = 0; sumLow = sum = 0;
                    }
                    capture.GetNextPacketSize(out next);
                }
            }
        }
    }
}