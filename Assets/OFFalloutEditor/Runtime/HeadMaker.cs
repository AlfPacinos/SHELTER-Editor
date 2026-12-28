using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using V3 = System.Numerics.Vector3;

namespace OFFalloutEditor
{
    /// <summary>Draws the 117 pictures of a talking head in the background. The preview shows them, and the game gets the same ones.</summary>
    public sealed class HeadMaker
    {
        private static readonly ConcurrentBag<HeadRender> pool = new ConcurrentBag<HeadRender>();
        private readonly HeadMesh head;
        private readonly HeadLook look;
        private readonly Func<V3, byte> match;
        private readonly Dictionary<string, HeadPose[]> poses = new Dictionary<string, HeadPose[]>();
        private readonly Dictionary<string, byte[][]> made = new Dictionary<string, byte[][]>();
        private readonly List<(string File, int Frame)> queue = new List<(string, int)>();
        private readonly CancellationTokenSource stop = new CancellationTokenSource();
        private readonly Task work;
        private int finished;
        public readonly string Key;
        public int Count { get; private set; }

        /// <summary>"first" is the file whose pictures are needed first.</summary>
        public HeadMaker(HeadMesh head, HeadProject p, uint[] palette, string key, string first)
        {
            this.head = head;
            Key = key;
            look = p.Look();
            var colours = new GameColours(palette);
            match = c => colours.Of((uint)(c.X * 255) << 16 | (uint)(c.Y * 255) << 8 | (uint)(c.Z * 255));
            foreach (string f in HeadActs.Files.OrderBy(f => f == first ? 0 : f == "nf1" ? 1 : f[1] == 'f' && f[0] == first[0] ? 2 : 3))
            {
                poses[f] = HeadActs.Poses(f, head, p.Mood / 100f, p.Mouth / 100f, p.Moves / 100f, p.Manner);
                made[f] = new byte[poses[f].Length][];
                for (int i = 0; i < poses[f].Length; i++) queue.Add((f, i));
            }
            Count = queue.Count;
            head.Ready();
            int hands = Math.Max(1, Math.Min(8, Environment.ProcessorCount * 2 / 3));
            work = Task.WhenAll(Enumerable.Range(0, hands).Select(_ => Task.Factory.StartNew(Work, CancellationToken.None,
                TaskCreationOptions.LongRunning, TaskScheduler.Default)));
        }

        private void Work()
        {
            if (!pool.TryTake(out HeadRender render)) render = new HeadRender();
            try
            {
                render.Use(look, match);
                V3[] points = new V3[head.Points.Length], normals = new V3[head.Points.Length];
                while (!stop.IsCancellationRequested)
                {
                    (string File, int Frame) next;
                    lock (queue)
                    {
                        if (queue.Count == 0) return;
                        next = queue[0];
                        queue.RemoveAt(0);
                    }
                    head.Set(poses[next.File][next.Frame], points, normals);
                    byte[] picture = render.Draw(head, points, normals);
                    lock (made) made[next.File][next.Frame] = picture;
                    Interlocked.Increment(ref finished);
                }
            }
            finally { pool.Add(render); }
        }

        /// <summary>Brings the pictures of a file to the front.</summary>
        public void Want(string file)
        {
            lock (queue)
            {
                List<(string, int)> now = queue.Where(q => q.File == file).ToList();
                if (now.Count == 0 || queue[0].File == file) return;
                queue.RemoveAll(q => q.File == file);
                queue.InsertRange(0, now);
            }
        }

        /// <summary>388 by 200 colours, 0 see-through; null while it is not drawn yet.</summary>
        public byte[] Picture(string file, int frame) { lock (made) return made[file][Math.Min(frame, made[file].Length - 1)]; }
        public int FramesOf(string file) { return poses[file].Length; }
        public int Finished { get { return Volatile.Read(ref finished); } }
        public bool Done { get { return work.IsCompleted; } }
        public string Error { get { return work.IsFaulted ? work.Exception.GetBaseException().Message : ""; } }
        public void Stop() { stop.Cancel(); }
        public void Wait() { try { work.Wait(); } catch (AggregateException) { } }

        /// <summary>The 16 files by the ends of their names. All pictures of a head have one width, with the middle of the window in the
        /// middle, because the game puts each in the middle.</summary>
        public Dictionary<string, byte[]> Frms()
        {
            if (!Done || Error.Length > 0 || Finished < Count) throw new InvalidOperationException("The pictures are not ready.");
            int half = 0;
            foreach (byte[] p in made.Values.SelectMany(f => f))
                for (int x = 0; x < HeadRender.Width; x++)
                {
                    int far = x < HeadRender.Width / 2 ? HeadRender.Width / 2 - x : x + 1 - HeadRender.Width / 2;
                    if (far <= half) continue;
                    for (int y = 0; y < HeadRender.Height; y++) if (p[y * HeadRender.Width + x] != 0) { half = far; break; }
                }
            if (half == 0) throw new InvalidDataException("Nothing of the head can be seen.");
            var files = new Dictionary<string, byte[]>();
            foreach (string f in HeadActs.Files)
            {
                var a = new FrmAnimation { Fps = HeadActs.Fps };
                FrmFrame[] frames = made[f].Select(p => Cut(p, half)).ToArray();
                for (int d = 0; d < FrmAnimation.Directions; d++) a.Dirs[d] = frames;
                files[f] = a.Write();
            }
            return files;
        }

        private static FrmFrame Cut(byte[] p, int half)
        {
            var f = new FrmFrame { Width = half * 2, Height = HeadRender.Height, Pixels = new byte[half * 2 * HeadRender.Height] };
            for (int y = 0; y < f.Height; y++) Array.Copy(p, y * HeadRender.Width + HeadRender.Width / 2 - half, f.Pixels, y * f.Width, f.Width);
            return f;
        }
    }
}
