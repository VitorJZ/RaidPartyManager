using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using Unity.Collections;

namespace RaidPartyManager.Presentation
{
    // One encoded timeline is shared by all phones. Only the worker writes to the encoder pipe.
    internal sealed class StageEncoder : IDisposable
    {
        internal const int Width = 1280, Height = 720, Fps = 30;
        const int FrameBytes = Width * Height * 4;
        readonly object videoLock = new(), audioLock = new();
        byte[] writing = new byte[FrameBytes], latest = new byte[FrameBytes], encoding = new byte[FrameBytes];
        bool newFrame;
        readonly short[] samples;
        readonly int sampleRate;
        readonly bool topDown;
        int readSample, queued;
        readonly Process process;
        readonly Thread writer;
        readonly string folder;
        volatile bool stopping;
        internal volatile string Failure;
        public StageEncoder(string executable, string folder, bool windows, int sampleRate, bool topDown)
        {
            this.folder = folder;
            this.sampleRate = sampleRate;
            this.topDown = topDown;
            samples = new short[sampleRate / 5 * 2];
            Directory.CreateDirectory(folder);
            var codec = windows ? "h264_mf -pix_fmt nv12" : "h264_videotoolbox -allow_sw 1 -realtime 1 -pix_fmt yuv420p";
            process = new Process { StartInfo = new ProcessStartInfo
            {
                FileName = executable, WorkingDirectory = folder,
                Arguments = "-hide_banner -loglevel error -nostats -nostdin -f avi -probesize 32 -analyzeduration 0 -i pipe:0 " +
                    "-map 0:v -map 0:a -c:v " + codec + " -b:v 2200k -g 30 -bf 0 -force_key_frames expr:gte(t,n_forced*1) " +
                    "-c:a aac -ar 48000 -b:a 96k -f hls -hls_time 1 -hls_list_size 6 -hls_delete_threshold 5 " +
                    "-hls_segment_type fmp4 -hls_flags independent_segments+delete_segments+temp_file " +
                    "-hls_segment_filename seg%09d.m4s live.m3u8",
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardError = true
            }};
            process.ErrorDataReceived += (_, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) lastError = e.Data; };
            try
            {
                process.Start();
                process.BeginErrorReadLine();
                writer = new Thread(Encode) { IsBackground = true, Name = "Stage broadcast encoder" };
                writer.Start();
            }
            catch
            {
                Dispose();
                throw;
            }
        }
        volatile string lastError;
        internal void Picture(NativeArray<byte> pixels)
        {
            if (stopping || pixels.Length != FrameBytes) return;
            pixels.CopyTo(writing);
            lock (videoLock)
            {
                (writing, latest) = (latest, writing);
                newFrame = true;
                Monitor.Pulse(videoLock);
            }
        }
        internal void Audio(float[] input, int channels)
        {
            if (stopping || channels < 1) return;
            lock (audioLock)
            {
                for (int i = 0; i + channels <= input.Length; i += channels)
                {
                    if (queued == samples.Length)
                    {
                        readSample = (readSample + 2) % samples.Length;
                        queued -= 2;
                    }
                    int index = (readSample + queued) % samples.Length;
                    samples[index] = Pcm(input[i]);
                    samples[index + 1] = Pcm(input[channels == 1 ? i : i + 1]);
                    queued += 2;
                }
            }
        }
        static short Pcm(float value) => (short)(Math.Max(-1f, Math.Min(1f, value)) * 32767);
        void TakeAudio(byte[] output, int bytes)
        {
            lock (audioLock)
            {
                int count = Math.Min(queued, bytes / 2), first = Math.Min(count, samples.Length - readSample);
                Buffer.BlockCopy(samples, readSample * 2, output, 0, first * 2);
                Buffer.BlockCopy(samples, 0, output, first * 2, (count - first) * 2);
                Array.Clear(output, count * 2, bytes - count * 2);
                readSample = (readSample + count) % samples.Length;
                queued -= count;
            }
        }
        void Encode()
        {
            try
            {
                using var pipe = new BinaryWriter(process.StandardInput.BaseStream, Encoding.ASCII);
                WriteHeader(pipe, sampleRate, topDown);
                lock (videoLock)
                {
                    while (!stopping && !newFrame) Monitor.Wait(videoLock);
                }
                // Discard audio recorded while the first GPU readback was still pending.
                lock (audioLock)
                {
                    int discard = Math.Max(0, queued - sampleRate / Fps * 2);
                    readSample = (readSample + discard) % samples.Length;
                    queued -= discard;
                }
                var pcm = new byte[((sampleRate + Fps - 1) / Fps) * 4];
                var timer = Stopwatch.StartNew();
                double next = 0;
                int samplePhase = 0;
                while (!stopping)
                {
                    double wait = next - timer.Elapsed.TotalMilliseconds;
                    if (wait > 1) Thread.Sleep((int)wait);
                    if (stopping) break;
                    lock (videoLock)
                    {
                        if (newFrame) (encoding, latest) = (latest, encoding);
                        newFrame = false;
                    }
                    samplePhase += sampleRate;
                    int bytes = samplePhase / Fps * 4;
                    samplePhase %= Fps;
                    TakeAudio(pcm, bytes);
                    pipe.Write(0x62643030); // 00db (uncompressed video)
                    pipe.Write(FrameBytes);
                    pipe.Write(encoding);
                    pipe.Write(0x62773130); // 01wb (PCM)
                    pipe.Write(bytes);
                    pipe.Write(pcm, 0, bytes);
                    next = Math.Max(next + 1000.0 / Fps, timer.Elapsed.TotalMilliseconds);
                }
            }
            catch (Exception e) { if (!stopping) Failure = lastError ?? e.Message; }
        }

        // Streaming AVI wraps the two clocked tracks in a single, non-seekable, private stdin.
        static void WriteHeader(BinaryWriter pipe, int rate, bool topDown)
        {
            using var buffer = new MemoryStream();
            using var w = new BinaryWriter(buffer, Encoding.ASCII, true);
            void Tag(string id) => w.Write(Encoding.ASCII.GetBytes(id));
            void Chunk(string id, Action body)
            {
                Tag(id);
                long sizeAt = buffer.Position;
                w.Write(0); body();
                long end = buffer.Position;
                buffer.Position = sizeAt; w.Write((int)(end - sizeAt - 4)); buffer.Position = end;
            }
            void StreamHeader(string type, int scale, int frequency, int size)
            {
                Chunk("strh", () =>
                {
                    Tag(type); w.Write(0); w.Write(0); w.Write(0); w.Write(0); w.Write(scale); w.Write(frequency);
                    w.Write(0); w.Write(0); w.Write(0); w.Write(-1); w.Write(size); w.Write(0L);
                });
            }
            Tag("RIFF"); w.Write(uint.MaxValue); Tag("AVI ");
            Chunk("LIST", () =>
            {
                Tag("hdrl");
                Chunk("avih", () =>
                {
                    foreach (int x in new[] { 1000000 / Fps, 0, 0, 0x100, 0, 0, 2, 0, Width, Height, 0, 0, 0, 0 }) w.Write(x);
                });
                Chunk("LIST", () =>
                {
                    Tag("strl"); StreamHeader("vids", 1, Fps, 0);
                    Chunk("strf", () =>
                    {
                        w.Write(40); // BITMAPINFOHEADER size
                        w.Write(Width);
                        w.Write(topDown ? -Height : Height);
                        w.Write((short)1); // planes
                        w.Write((short)32); // BGRA
                        foreach (int x in new[] { 0, FrameBytes, 0, 0, 0, 0 }) w.Write(x);
                    });
                });
                Chunk("LIST", () =>
                {
                    Tag("strl"); StreamHeader("auds", 4, rate * 4, 4);
                    Chunk("strf", () =>
                    {
                        w.Write((short)1); // PCM
                        w.Write((short)2); // stereo
                        w.Write(rate);
                        w.Write(rate * 4);
                        w.Write((short)4); // bytes per stereo sample
                        w.Write((short)16);
                    });
                });
            });
            Tag("LIST"); w.Write(uint.MaxValue); Tag("movi");
            pipe.Write(buffer.ToArray());
        }
        public void Dispose()
        {
            if (stopping) return;
            stopping = true;
            lock (videoLock) Monitor.Pulse(videoLock);
            try { if (!process.HasExited) process.Kill(); } catch (InvalidOperationException) { }
            // Release a blocked pipe off the render thread, including when a scene is shutting down.
            new Thread(() =>
            {
                writer?.Join();
                try { process.WaitForExit(); } catch (InvalidOperationException) { }
                process.Dispose();
                try { Directory.Delete(folder, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }) { IsBackground = true }.Start();
        }
    }
}
