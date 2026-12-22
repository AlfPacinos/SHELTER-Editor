using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>
    /// The sprites one kind of building is made of. Walls stand on odd hexes: along a row a wide piece (odd hex) and a narrow
    /// one (even hex) take turns; along a column any piece fits. Only sprites named here are ever used for the style.
    /// </summary>
    public sealed class BuildingKit
    {
        public const int Back = 0, Front = 1, Left = 2, Right = 3;

        public string Key = "", Label = "";
        /// <summary>Made from one of your own tilesets.</summary>
        public bool IsOwn { get { return Key.StartsWith("own:", StringComparison.Ordinal); } }
        /// <summary>Wall art by side. Rows are written as "wide narrow" pairs.</summary>
        public readonly string[][] Walls = new string[4][];
        /// <summary>Corner art: back left, back right, front left, front right.</summary>
        public string[] Corners = new string[4];
        /// <summary>Adobe corners that point into the house, where two buildings are joined; the same order. Null for other styles.</summary>
        public string[] InnerCorners;
        /// <summary>The narrow piece right after the front left corner, when the style has its own.</summary>
        public string FrontFirst;
        /// <summary>Other straight wall art of the style, never drawn but accepted beside a door or window.</summary>
        public string[] Extra = new string[0];
        /// <summary>Door frames and window pieces.</summary>
        public string[] Openings = new string[0];
        /// <summary>Doors, and windows that are scenery.</summary>
        public string[] Doors = new string[0];
        /// <summary>Rounded ends: the piece below a standing wall, and the one that touches a standing wall on its right. Null for most styles.</summary>
        public string FromAbove, ToRight;
        /// <summary>First hex of the left and right walls below the back corners.</summary>
        public int LeftStart = 2, RightStart = 2;
        /// <summary>Rounded adobe walls: the narrow front pieces stand one row further out, and the corners differ.</summary>
        public bool Adobe;
        /// <summary>The pieces where walls meet; null when the style has none (your own tilesets).</summary>
        public BuildingJoints Joints;
        /// <summary>Which of the openings and doors are windows. The table of the game's own window art unless a tileset brings its own.</summary>
        public HashSet<string> WindowArt = BuildingKits.WindowArt;

        /// <summary>Art name to prototype, for every sprite of the style.</summary>
        public readonly Dictionary<string, ProtoInfo> Protos = new Dictionary<string, ProtoInfo>();
        private readonly HashSet<int>[] straight = { new HashSet<int>(), new HashSet<int>(), new HashSet<int>(), new HashSet<int>() };
        private readonly HashSet<int> all = new HashSet<int>(), openings = new HashSet<int>(), doors = new HashSet<int>(), windows = new HashSet<int>(), drawn = new HashSet<int>();

        public bool SameRows { get { return Walls[Back].SequenceEqual(Walls[Front]); } }
        public bool SameColumns { get { return Walls[Left].SequenceEqual(Walls[Right]); } }

        /// <summary>Plain wall of a side: a piece the style draws there, or one of its extra pieces.</summary>
        public bool IsWall(int side, int pid) { return straight[side].Contains(pid); }
        public bool IsOpening(int pid) { return openings.Contains(pid); }
        public bool IsDoorOrWindow(int pid) { return doors.Contains(pid); }
        public bool IsWindow(int pid) { return windows.Contains(pid); }
        /// <summary>A frame piece people walk through.</summary>
        public bool IsDoorway(int pid) { return openings.Contains(pid) && !windows.Contains(pid); }
        /// <summary>Any sprite of the style, doors included.</summary>
        public bool Owns(int pid) { return all.Contains(pid); }

        /// <summary>The wall art on a hex of a row or column. "along" is the map hex; "from" is where the side starts.</summary>
        public string WallAt(int side, int along, int from)
        {
            string[] list = Walls[side];
            if (side >= Left) return list[BuildingTemplates.Mod(along - from, list.Length)];
            // Pairs start on an odd hex, so a pair is never split into halves that do not belong together.
            int pair = BuildingTemplates.Mod((along - (from | 1)) >> 1, list.Length / 2);
            return list[pair * 2 + ((along & 1) == 1 ? 0 : 1)];
        }

        /// <summary>Finds the prototypes. False when the game lacks a wall or corner of the style.</summary>
        public bool Resolve(Dictionary<string, ProtoInfo> byArt)
        {
            var needed = Walls.SelectMany(w => w).Concat(Corners).Concat(FrontFirst == null ? new string[0] : new[] { FrontFirst }).Distinct().ToList();
            if (needed.Any(n => !byArt.ContainsKey(n))) return false;
            foreach (string n in needed.Concat(Extra).Concat(Openings).Concat(Doors).Concat(Joints == null ? new string[0] : Joints.Names).Distinct())
                if (byArt.TryGetValue(n, out ProtoInfo p)) { Protos[n] = p; all.Add(p.Pid); }
            if (InnerCorners != null) foreach (string n in InnerCorners) if (byArt.TryGetValue(n, out ProtoInfo p)) { Protos[n] = p; all.Add(p.Pid); drawn.Add(p.Pid); }
            if (Joints != null) foreach (string n in BuildingGlass.Panes) if (byArt.TryGetValue(n, out ProtoInfo p)) { Protos[n] = p; all.Add(p.Pid); }
            foreach (string n in Openings) if (Protos.TryGetValue(n, out ProtoInfo p)) openings.Add(p.Pid);
            foreach (string n in Doors) if (Protos.TryGetValue(n, out ProtoInfo p)) doors.Add(p.Pid);
            foreach (string n in Openings.Concat(Doors)) if (WindowArt.Contains(n) && Protos.TryGetValue(n, out ProtoInfo p)) windows.Add(p.Pid);
            for (int side = 0; side < 4; side++)
            {
                foreach (string n in Walls[side]) straight[side].Add(Protos[n].Pid);
                foreach (string n in Extra) if (Protos.TryGetValue(n, out ProtoInfo p)) straight[side].Add(p.Pid);
            }
            if (FrontFirst != null) straight[Front].Add(Protos[FrontFirst].Pid);
            foreach (string n in needed) drawn.Add(Protos[n].Pid);
            return true;
        }

        /// <summary>The piece where walls meet, or null when the style or the game has none.</summary>
        public string JointAt(int arms, bool facesRoom)
        {
            string n = Joints == null ? null : Joints.At(arms, facesRoom);
            // Your own styles have only their four corners.
            int corner = Joints != null || Adobe ? -1 : Array.IndexOf(BuildingJoints.Corners, arms);
            if (corner >= 0) return Corners[corner];
            return n != null && n.Split('+').All(Protos.ContainsKey) ? n : null;
        }

        /// <summary>True for a piece this style itself draws (not only accepts).</summary>
        public bool Draws(int pid) { return drawn.Contains(pid); }

        /// <summary>Every wall and door prototype by its art file name.</summary>
        public static Dictionary<string, ProtoInfo> IndexArt(ProtoDatabase db, GameArt art)
        {
            var result = new Dictionary<string, ProtoInfo>();
            foreach (ProtoInfo p in db.Catalog)
            {
                int type = PidUtil.TypeOf(p.Pid);
                if (type != (int)ObjectType.Wall && !BuildingTemplate.IsDoor(db, p.Pid) && !BuildingTemplate.IsWindowDecor(db, p.Pid) && !BuildingGlass.IsPane(db, p.Pid)) continue;
                string file = art.ResolveObjectArt(p.Fid);
                if (string.IsNullOrEmpty(file)) continue;
                string name = Path.GetFileNameWithoutExtension(file).ToLowerInvariant();
                if (!result.ContainsKey(name)) result[name] = p;
            }
            return result;
        }

        /// <summary>Reads a list like "va1000 nec070-073": a range counts up the last digits.</summary>
        public static string[] Names(string text)
        {
            var result = new List<string>();
            foreach (string word in text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int dash = word.IndexOf('-');
                if (dash < 0) { result.Add(word); continue; }
                string first = word.Substring(0, dash), last = word.Substring(dash + 1), stem = first.Substring(0, first.Length - last.Length);
                for (int n = int.Parse(first.Substring(stem.Length)); n <= int.Parse(last); n++) result.Add(stem + n.ToString().PadLeft(last.Length, '0'));
            }
            return result.ToArray();
        }
    }
}
