using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// Counts where the original maps lay blockers round each piece of art. The self test uses it to rebuild the table that
    /// SolidShapes ships with, and to measure how good that table is.
    /// </summary>
    internal sealed partial class BlockerLearn
    {
        internal sealed class Seen
        {
            public string Key, Name;
            public int Total, Near;
            /// <summary>Offset -> times a blocker lay there, and times something else already stood there.</summary>
            public readonly Dictionary<Vector2Int, int> Hits = new Dictionary<Vector2Int, int>(), Taken = new Dictionary<Vector2Int, int>();
            public List<Vector2Int> Box;
            public FrmFrame Frame;
            public bool Container { get { return Key[0] == '+'; } }
        }

        /// <summary>An art needs this many placements before the maps decide; a hex needs a blocker in half of them.</summary>
        private const int MinSeen = 5, Pocket = 8, NameSeen = 12, Up = 60, Down = 8, Side = 8;
        private const float Share = 0.5f, NearShare = 0.35f, OpenShare = 0.25f;
        public readonly Dictionary<string, Seen> Art = new Dictionary<string, Seen>();
        public int MapsRead;

        /// <summary>The untouched game: master.dat and critter.dat alone, no mods and no loose files.</summary>
        internal static GameFileSystem OpenOriginal(string root)
        {
            var flags = BindingFlags.NonPublic | BindingFlags.Instance;
            var vfs = (GameFileSystem)Activator.CreateInstance(typeof(GameFileSystem), true);
            MethodInfo add = typeof(GameFileSystem).GetMethod("AddArchive", flags);
            foreach (string dat in new[] { "critter.dat", "master.dat" }) add.Invoke(vfs, new object[] { Path.Combine(root, dat), null, null });
            return vfs;
        }

        internal static List<FalloutMap> ReadMaps(GameFileSystem vfs, ProtoDatabase db)
        {
            var maps = new List<FalloutMap>();
            foreach (string name in vfs.ListMapNames())
                try { maps.Add(FalloutMapIO.ReadBytes(vfs.ReadMapForEdit(name), db.SubtypeOf)); maps[maps.Count - 1].Name = name; } catch (Exception) { }
            return maps;
        }

        internal static void Occupied(FalloutMap map, int e, ProtoDatabase db, out HashSet<int> blockers, out HashSet<int> taken)
        {
            blockers = new HashSet<int>(map.Objects[e].Where(o => BuildingTemplate.IsBlocker(db, o.Pid)).Select(o => o.Tile));
            HashSet<int> b = blockers;
            taken = new HashSet<int>(map.Objects[e].Where(o => o.ObjectType == ObjectType.Wall || (o.ObjectType == ObjectType.Scenery && (o.Flags & 0x11) == 0)).Select(o => o.Tile).Where(t => !b.Contains(t)));
            // Hexes shut in between blockers, like the middle of a car: nobody can walk there, so they count as blocked too.
            var areas = new HexAreas(blockers.Concat(taken).ToList());
            for (int t = 0; t < MapConstants.HexCount; t++) if (areas.At[t] >= 0 && areas.Sizes[areas.At[t]] <= Pocket) blockers.Add(t);
        }

        public void Add(FalloutMap map, ProtoDatabase db, GameArt art)
        {
            MapsRead++;
            foreach (int e in map.PresentElevations())
            {
                Occupied(map, e, db, out HashSet<int> blockers, out HashSet<int> taken);
                foreach (MapObject o in map.Objects[e])
                {
                    FrmFrame frame = art.GetObjectFrame(o.Fid, o.Rotation, 0);
                    if (o.Tile < 0 || frame == null || frame.Direction != 0 || !SolidShapes.Candidate(db, o, frame)) continue;
                    string key = SolidShapes.Key(o.ObjectType == ObjectType.Item, frame.Path);
                    if (!Art.TryGetValue(key, out Seen seen))
                    {
                        db.TryGet(o.Pid, out ProtoInfo p);
                        Art[key] = seen = new Seen { Key = key, Name = p.Name, Frame = frame };
                        seen.Box = Box(frame, seen.Container);
                    }
                    seen.Total++;
                    foreach (Vector2Int off in seen.Box)
                    {
                        int t = HexLattice.Step(o.Tile, off);
                        if (blockers.Contains(t)) Inc(seen.Hits, off);
                        else if (taken.Contains(t)) Inc(seen.Taken, off);
                    }
                    if (seen.Container ? blockers.Contains(o.Tile) : HexLattice.Ring1(o.Tile).Any(blockers.Contains)) seen.Near++;
                }
            }
        }

        private static void Inc(Dictionary<Vector2Int, int> d, Vector2Int k) { d[k] = d.TryGetValue(k, out int n) ? n + 1 : 1; }

        /// <summary>The hexes round the foot of a picture where a blocker can belong to it.</summary>
        private static List<Vector2Int> Box(FrmFrame f, bool container)
        {
            float left = f.ArtOffsetX + f.OffsetX - f.Width * 0.5f, base_ = f.ArtOffsetY + f.OffsetY;
            var box = new List<Vector2Int>();
            for (int y = -16; y <= 16; y++)
                for (int x = -14; x <= 14; x++)
                {
                    if (((x + y) & 1) != 0) continue;
                    var off = new Vector2Int(x * 16, y * 12);
                    if (off == Vector2Int.zero) { if (container) box.Add(off); continue; }
                    if (f.Width < SolidShapes.MinWidth) continue;
                    if (off.x >= left - Side && off.x <= left + f.Width + Side && off.y >= base_ - Up && off.y <= base_ + Down && HexLattice.Step(20100, off) >= 0) box.Add(off);
                }
            return box;
        }

        /// <summary>The hexes the maps ask for, or null when they do not say (seen too rarely, or blocked in no steady shape).</summary>
        public static List<Vector2Int> Answer(Seen s)
        {
            if (s.Total < MinSeen) return null;
            var list = s.Box.Where(o => s.Hits.TryGetValue(o, out int n) && n >= 2 && n >= Share * (s.Total - (s.Taken.TryGetValue(o, out int t) ? t : 0))).ToList();
            // A hex far from the rest belongs to something else.
            list.RemoveAll(o => !HexLattice.Offsets.Any(step => o + step == Vector2Int.zero || list.Contains(o + step)) && o != Vector2Int.zero);
            if (list.Count == 0 && (float)s.Near / s.Total >= NearShare) return null;
            return Joined(list, s.Frame);
        }

        /// <summary>Half of the placements can leave a gap in the outline of a car. The picture closes it: first with the hexes beside two of the shape, then with all of its own.</summary>
        private static List<Vector2Int> Joined(List<Vector2Int> shape, FrmFrame frame)
        {
            if (shape.Count == 0 || frame.Width < SolidShapes.MinWidth) return shape;
            Vector2Int[] ring = HexLattice.Offsets.Take(6).ToArray();
            List<Vector2Int> picture = SolidShapes.Guess(frame);
            while (true)
            {
                var all = new HashSet<Vector2Int>(shape) { Vector2Int.zero };
                var reached = new HashSet<Vector2Int> { Vector2Int.zero };
                var queue = new Queue<Vector2Int>(reached);
                while (queue.Count > 0) { Vector2Int at = queue.Dequeue(); foreach (Vector2Int r in ring) if (all.Contains(at + r) && reached.Add(at + r)) queue.Enqueue(at + r); }
                if (reached.Count == all.Count) return shape;
                List<Vector2Int> more = picture.Where(p => !all.Contains(p) && ring.Count(r => all.Contains(p + r)) >= 2).ToList();
                if (more.Count == 0) return shape.Union(picture).ToList();
                shape = shape.Concat(more).ToList();
            }
        }

        public Dictionary<string, List<Vector2Int>> Shapes()
        {
            return Art.Values.Select(s => (s.Key, answer: Answer(s))).Where(a => a.answer != null).ToDictionary(a => a.Key, a => a.answer);
        }

        /// <summary>Names of things placed often and mostly left open.</summary>
        public List<string> OpenNames()
        {
            return Art.Values.GroupBy(s => SolidShapes.Key(s.Container, s.Name)).Where(g => g.Sum(s => s.Total) >= NameSeen && g.Sum(s => s.Near) < OpenShare * g.Sum(s => s.Total)).Select(g => g.Key).OrderBy(n => n, StringComparer.Ordinal).ToList();
        }
    }
}
