using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using V3 = System.Numerics.Vector3;
using V4 = System.Numerics.Vector4;

namespace OFFalloutEditor
{
    /// <summary>Makes the moves of a character from a 3D model, in the background.</summary>
    public sealed class ModelMaker
    {
        /// <summary>Pixels a walk and a run of the game cover while they play once; everybody of the game moves this far.</summary>
        public const int WalkStep = 69, RunStep = 128;
        private const int Climb = 41;
        private static ModelMoves moves;
        private readonly CancellationTokenSource stop = new CancellationTokenSource();
        private readonly ConcurrentDictionary<string, FrmAnimation> made = new ConcurrentDictionary<string, FrmAnimation>();
        private Task work;
        public readonly List<string> Codes;

        /// <summary>The moves the editor brings along. The first call has to come from Unity's own thread.</summary>
        public static ModelMoves Moves
        {
            get
            {
                if (ModelWeapon.Arms == null) ModelWeapon.Arms = ModelArms.Read(Resources.Load<TextAsset>("CritterArms").bytes);
                return moves ?? (moves = ModelMoves.Read(Resources.Load<TextAsset>("CritterMoves").bytes));
            }
        }

        public static ModelFile Read(byte[] glb) { return ModelFile.Read(glb, Decode); }

        /// <summary>A PNG or JPG of a model.</summary>
        private static ModelPicture Decode(byte[] bytes)
        {
            bool known = bytes.Length > 8 && (bytes[0] == 0x89 && bytes[1] == 'P' || bytes[0] == 0xFF && bytes[1] == 0xD8);
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!known || !tex.LoadImage(bytes)) return null;
                Color32[] px = tex.GetPixels32();
                int w = tex.width, h = tex.height;
                var p = new ModelPicture { Width = w, Height = h, Pixels = new V4[px.Length] };
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        Color32 c = px[(h - 1 - y) * w + x];
                        p.Pixels[y * w + x] = new V4(c.r, c.g, c.b, c.a) / 255f;
                    }
                return p;
            }
            finally { UnityEngine.Object.DestroyImmediate(tex); }
        }

        public static ModelRender Render(ModelLook look, uint[] palette)
        {
            var colours = new GameColours(palette);
            return new ModelRender(look, c => colours.Of((uint)(c.X * 255) << 16 | (uint)(c.Y * 255) << 8 | (uint)(c.Z * 255)));
        }

        /// <summary>One move, placed on the hex. With "only" from 0 to 5 just that direction is drawn, and the others are the same.</summary>
        public static FrmAnimation Make(ModelActor actor, ModelRender render, string code, int only = -1, CancellationToken stop = default)
        {
            ModelRecipe r = ModelRecipe.Of(code);
            var frames = new List<byte[]>[6];
            for (int d = 0; d < 6; d++) frames[d] = new List<byte[]>();
            for (int i = 0; i < r.Frames; i++)
            {
                stop.ThrowIfCancellationRequested();
                ModelShape[] shapes = actor.Set(code, i);
                for (int d = 0; d < 6 && !stop.IsCancellationRequested; d++) if (only < 0 || only == d) frames[d].Add(render.Draw(d, shapes));
            }
            stop.ThrowIfCancellationRequested();
            var a = new FrmAnimation { Fps = r.Fps, Action = r.Action };
            for (int d = 0; d < 6; d++)
                if (only < 0 || only == d)
                {
                    a.Dirs[d] = SpriteSheet.Trim(frames[d], ModelRender.Width, ModelRender.Height, ModelRender.FootX, ModelRender.FootY);
                    if (a.Dirs[d] == null) throw new InvalidDataException("Nothing of the model can be seen.");
                    if (CritterCodes.IsWalk(code)) SpriteSheet.SetMoves(a.Dirs[d], SheetTravel.Moves(d, CritterCodes.IsRun(code) ? RunStep
                        : WalkStep, r.Frames));
                    if (code == "ae") for (int i = 1; i < r.Frames; i++) a.Dirs[d][i].OffsetY = -(Climb * i / (r.Frames - 1) - Climb * (i - 1) / (r.Frames - 1));
                }
            if (only >= 0) for (int d = 0; d < 6; d++) a.Dirs[d] = a.Dirs[only];
            return a;
        }

        public ModelMaker(ModelBody body, ModelSetup setup, uint[] palette, List<string> codes)
        {
            Codes = codes;
            ModelLook look = setup.Look();
            string style = setup.Style;
            ModelMoves with = Moves;
            // Two thirds of the computer: the editor and everything else go on.
            int hands = Math.Max(1, Math.Min(8, Environment.ProcessorCount * 2 / 3));
            var queue = new ConcurrentQueue<string>(codes);
            work = Task.WhenAll(Enumerable.Range(0, hands).Select(_ => Task.Factory.StartNew(() =>
            {
                var actor = new ModelActor(body, with, style);
                ModelRender render = Render(look, palette);
                try { while (queue.TryDequeue(out string code)) made[code] = Make(actor, render, code, -1, stop.Token); }
                catch (OperationCanceledException) { }
            }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default)));
        }

        public int Finished { get { return made.Count; } }
        public bool Done { get { return work.IsCompleted; } }
        public void Stop() { stop.Cancel(); }
        public void Wait() { try { work.Wait(); } catch (AggregateException) { } }
        public string Error { get { return work.IsFaulted ? work.Exception.GetBaseException().Message : ""; } }

        /// <summary>
        /// Puts the moves into the character. FRM files the user added stay, and moves of weapons no longer wanted go. The places in
        /// these files are those on the hex, not those for the game: the move before one of them may be a picture of the user.
        /// </summary>
        public int Put(CharacterProject p)
        {
            foreach (string old in p.Model.Made) p.Files.RemoveAll(f => f.Name == old + ".frm");
            p.Model.Made.Clear();
            foreach (string code in Codes)
            {
                if (p.Files.Any(f => f.Name.StartsWith(code))) continue;
                p.Files.Add(new CharacterFile { Name = code + ".frm", Picture = p.Keep(made[code].Write()) });
                p.Model.Made.Add(code);
                p.Borrowed.Remove(code);
            }
            return p.Model.Made.Count;
        }
    }
}
