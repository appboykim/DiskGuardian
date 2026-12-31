using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace DiskGuardian
{
    class BenchResult
    {
        public double? SeqRead, SeqWrite, RandRead, RandWrite; // MB/s (10진)
        public string Drive = "";
        public DateTime Time;
        public static string Text(double? v) { return v == null ? "N/A" : v.Value.ToString(v.Value >= 100 ? "N0" : "N1") + " MB/s"; }
    }

    // Windows 캐시를 거치지 않고 임시 파일을 읽고 쓴다. 기존 파일은 건드리지 않는다.
    class Bench
    {
        private const int SeqBlock = 1 << 20, RandBlock = 4096, SeqThreads = 8;
        public volatile bool Cancel;
        public Action<string, int> Progress = delegate { };
        public double SecondsPerTest = 5;

        public static long FileSize(long free) { return free >= 3L << 30 ? 1L << 30 : free >= 768L << 20 ? 256L << 20 : 0; }

        public BenchResult Run(string folder, long size)
        {
            if (size < 64L << 20) throw new InvalidOperationException("빈 공간이 부족합니다. 768MB 이상 필요합니다.");
            string path = Path.Combine(folder, "DiskGuardian_" + Guid.NewGuid().ToString("N") + ".tmp");
            var r = new BenchResult { Drive = folder, Time = DateTime.Now };
            try
            {
                using (var f = new FileStream(path, FileMode.CreateNew)) f.SetLength(size);
                Progress("순차 쓰기", 0);
                long written;
                r.SeqWrite = Measure(path, true, SeqBlock, SeqThreads, size, true, out written);
                // 느린 디스크는 제한 시간 안에 쓴 부분만 이후 시험에 쓴다
                long area = Math.Max(written, SeqBlock);
                long ignore;
                Progress("순차 읽기", 25);
                r.SeqRead = Measure(path, false, SeqBlock, SeqThreads, area, true, out ignore);
                Progress("4K 랜덤 읽기", 50);
                r.RandRead = Measure(path, false, RandBlock, 1, area, false, out ignore);
                Progress("4K 랜덤 쓰기", 75);
                r.RandWrite = Measure(path, true, RandBlock, 1, area, false, out ignore);
                Progress("완료", 100);
                return r;
            }
            finally { try { File.Delete(path); } catch (Exception ex) { Program.LogException(ex); } }
        }

        private double Measure(string path, bool write, int block, int threads, long area, bool sequential, out long bytes)
        {
            long next = -1, done = 0;
            long blocks = area / block;
            int error = 0;
            var ready = new CountdownEvent(threads);
            var go = new ManualResetEvent(false);
            var clock = new Stopwatch();
            var workers = new List<Thread>();
            for (int t = 0; t < threads; t++)
            {
                int seed = Environment.TickCount * 31 + t;
                var w = new Thread(delegate()
                {
                    using (var buf = new AlignedBuffer(block))
                    using (SafeFileHandle h = Native.Open(path, write ? Native.Write : Native.Read, Native.NoBuffering | (write ? Native.WriteThrough : 0)))
                    {
                        if (h.IsInvalid) Interlocked.CompareExchange(ref error, Math.Max(1, Marshal.GetLastWin32Error()), 0);
                        var rnd = new Random(seed);
                        var data = new byte[block];
                        rnd.NextBytes(data); // 압축하는 SSD 에서 부풀지 않게 난수를 쓴다
                        buf.Fill(data);
                        ready.Signal();
                        go.WaitOne();
                        while (!Cancel && Thread.VolatileRead(ref error) == 0 && clock.Elapsed.TotalSeconds < SecondsPerTest)
                        {
                            long i = sequential ? Interlocked.Increment(ref next) : (long)(rnd.NextDouble() * blocks);
                            if (sequential && i >= blocks)
                            {
                                if (write) break;       // 쓰기는 파일 크기만큼 한 번만
                                i %= blocks;
                            }
                            int e = Native.Transfer(h, write, i * block, buf.Ptr, block);
                            if (e != 0) { Interlocked.CompareExchange(ref error, e, 0); break; }
                            Interlocked.Add(ref done, block);
                        }
                    }
                });
                w.IsBackground = true;
                workers.Add(w);
                w.Start();
            }
            ready.Wait();
            clock.Start();
            go.Set();
            foreach (Thread w in workers) w.Join();
            clock.Stop();
            if (Cancel) throw new OperationCanceledException();
            if (error != 0) throw new IOException("속도 측정 중 오류: " + Native.Message(error));
            bytes = done;
            return done / 1e6 / clock.Elapsed.TotalSeconds;
        }
    }
}
