using System;
using System.Collections.Generic;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// Decides which critters on screen play their standing animation, and which frame each one shows. It only reads the map:
    /// the frames go to the painter as poses, never into the objects.
    /// </summary>
    public sealed class IdleCritters
    {
        /// <summary>The pace, in seconds. Each critter starts again this long after its last start.</summary>
        public const float MinGap = 2f, MaxGap = 5f;
        /// <summary>The shortest rest after a long animation.</summary>
        public const float MinRest = 0.5f;
        /// <summary>Critters that may start in one screen refresh, so that reading their art never stalls the editor.</summary>
        private const int StartsAtOnce = 3;
        private const double Never = double.MaxValue;

        public sealed class Actor
        {
            public MapObject Object;
            public MapScene.Sprite Rest;
            public bool Playing;
            /// <summary>The picture in the box must be made again.</summary>
            public bool Changed;
            public int Frame;
            /// <summary>The screen pixels all its frames can touch.</summary>
            public RectInt Box;
            public Texture2D Patch;
            internal double Start, Next;
            internal int Fid, Rotation, FrameMs;
            internal ScenePose[] Frames;
        }

        public readonly List<Actor> Actors = new List<Actor>();
        /// <summary>What the playing critters show now, for the painter.</summary>
        public readonly Dictionary<MapObject, ScenePose> Poses = new Dictionary<MapObject, ScenePose>();
        /// <summary>Called when a critter stops, so its picture can be used again.</summary>
        public Action<Actor> Stopped;

        private readonly System.Random random;
        private readonly Dictionary<MapObject, Actor> byObject = new Dictionary<MapObject, Actor>();
        private readonly List<RectInt> moved = new List<RectInt>();
        private MapObject playNow;
        private double lastTick;

        public IdleCritters(System.Random random) { this.random = random; }

        /// <summary>As the game's own idle animation: a critter that is alive, not hidden and standing.</summary>
        public static bool Stands(MapObject o)
        {
            if (o == null || o.ObjectType != ObjectType.Critter || (o.Flags & 0x01) != 0) return false;
            if (((o.Fid >> 24) & 0x0F) != (int)ObjectType.Critter || ((o.Fid >> 16) & 0xFF) != 0) return false;
            // Words 4 and 8 are the combat results (0x80: dead) and the hit points.
            return o.Data == null || o.Data.Length <= 8 || ((o.Data[4] & 0x80) == 0 && o.Data[8] > 0);
        }

        /// <summary>The next refresh starts this critter, without a wait.</summary>
        public void PlayNow(MapObject o) { playNow = o; }

        /// <summary>Takes over a new picture of the map. Critters that are still there go on playing.</summary>
        public void SetScene(MapScene scene, GameArt art, double now)
        {
            var gone = new HashSet<MapObject>(byObject.Keys);
            Actors.Clear();
            foreach (MapScene.Sprite s in scene.Sprites)
            {
                if (!s.Stands) continue;
                gone.Remove(s.Object);
                if (!byObject.TryGetValue(s.Object, out Actor a)) byObject[s.Object] = a = new Actor { Object = s.Object, Next = now + random.NextDouble() * MaxGap };
                a.Rest = s;
                Actors.Add(a);
                // Covered critters and still art get another chance: a roof may be off now.
                if (a.Next == Never) a.Next = now + random.NextDouble() * MaxGap;
                if (!a.Playing) continue;
                if (a.Fid != s.Object.Fid || a.Rotation != s.Object.Rotation || !Load(a, scene, art)) { Stop(a, now); continue; }
                Poses[a.Object] = a.Frames[a.Frame];
                a.Changed = true;
            }
            foreach (MapObject o in gone) { Stop(byObject[o], now); byObject.Remove(o); }
        }

        /// <summary>All critters go back to rest and wait again.</summary>
        public void StopAll(double now)
        {
            foreach (Actor a in Actors) if (a.Playing || a.Next < now) Stop(a, now);
        }

        private void Stop(Actor a, double now)
        {
            a.Playing = a.Changed = false;
            Poses.Remove(a.Object);
            a.Next = now + random.NextDouble() * MaxGap;
            Stopped?.Invoke(a);
        }

        /// <summary>Moves the clock on. Afterwards Changed marks every picture that must be made again.</summary>
        public void Tick(double now, MapScene scene, GameArt art, uint[] still)
        {
            // After another screen or another program was in front, all critters would be due at the same time.
            if (now < lastTick || now - lastTick > 1.0) StopAll(now);
            lastTick = now;
            moved.Clear();
            int starts = 0;
            foreach (Actor a in Actors)
            {
                if (a.Playing) Advance(a, now);
                else if (a.Object == playNow || (now >= a.Next && starts < StartsAtOnce)) { starts++; Begin(a, now, scene, art, still); }
            }
            playNow = null;
            // Where two critters overlap, both pictures show both, so one that moves changes the other's.
            foreach (Actor a in Actors)
            {
                if (!a.Playing || a.Changed) continue;
                foreach (RectInt box in moved) if (box.Overlaps(a.Box)) { a.Changed = true; break; }
            }
        }

        private void Begin(Actor a, double now, MapScene scene, GameArt art, uint[] still)
        {
            a.Next = Never;
            a.Fid = a.Object.Fid;
            a.Rotation = a.Object.Rotation;
            if (!Load(a, scene, art) || Covered(a, scene, still)) return;
            a.Playing = true;
            a.Start = now;
            a.Frame = 0;
            Advance(a, now);
        }

        private void Advance(Actor a, double now)
        {
            // The game shows frame 1 at once, and rests after the last frame had its time.
            int frame = 1 + (int)((now - a.Start) * 1000.0 / a.FrameMs);
            if (frame == a.Frame) return;
            moved.Add(a.Box);
            if (frame >= a.Frames.Length)
            {
                double start = a.Start;
                Stop(a, now);
                a.Next = Math.Max(start + MinGap + random.NextDouble() * (MaxGap - MinGap), now + MinRest);
                return;
            }
            a.Frame = frame;
            a.Changed = true;
            Poses[a.Object] = a.Frames[frame];
        }

        /// <summary>Works out where each frame goes. False for art with one frame.</summary>
        private static bool Load(Actor a, MapScene scene, GameArt art)
        {
            FrmAnimation animation = art == null ? null : art.GetObjectAnimation(a.Fid);
            if (animation == null || animation.Count < 2) return false;
            FrmFrame[] frames = animation.Dirs[a.Rotation < 0 || a.Rotation >= FrmAnimation.Directions ? 0 : a.Rotation];
            a.FrameMs = Math.Max(1, 1000 / Math.Max(1, animation.Fps));
            a.Frames = new ScenePose[frames.Length];
            scene.ScreenBox(a.Rest.Frame, a.Rest.Left, a.Rest.Top, out int x0, out int y0, out int x1, out int y1);
            float x = 0f, y = 0f;
            for (int i = 0; i < frames.Length; i++)
            {
                // Each frame moves on from the one before it.
                x += frames[i].OffsetX;
                y += frames[i].OffsetY;
                MapScenePainter.FramePlace(a.Object, frames[i], x, y, out float left, out float top);
                a.Frames[i] = new ScenePose { Frame = frames[i], Left = left, Top = top };
                if (!scene.ScreenBox(frames[i], left, top, out int fx0, out int fy0, out int fx1, out int fy1)) continue;
                x0 = Math.Min(x0, fx0); y0 = Math.Min(y0, fy0); x1 = Math.Max(x1, fx1); y1 = Math.Max(y1, fy1);
            }
            // One more pixel on each side, so that a smoothed picture ends see-through.
            x0 = Math.Max(0, x0 - 1); y0 = Math.Max(0, y0 - 1); x1 = Math.Min(scene.Width, x1 + 1); y1 = Math.Min(scene.Height, y1 + 1);
            a.Box = new RectInt(x0, y0, x1 - x0, y1 - y0);
            return true;
        }

        /// <summary>True when the map looks the same without the critter: a roof or a wall hides all of it.</summary>
        private static bool Covered(Actor a, MapScene scene, uint[] still)
        {
            RectInt b = a.Box;
            var without = new uint[b.width * b.height];
            scene.DrawBox(without, b.x, b.y, b.width, b.height, new Dictionary<MapObject, ScenePose> { [a.Object] = new ScenePose() });
            for (int y = 0; y < b.height; y++)
                for (int x = 0; x < b.width; x++)
                    if (((without[y * b.width + x] ^ still[(b.y + y) * scene.Width + b.x + x]) & 0xFFFFFFu) != 0) return false;
            return true;
        }
    }
}
