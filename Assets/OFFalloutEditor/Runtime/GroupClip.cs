using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>A copied group. It holds copies of everything, so it can be pasted on another level or in another map.</summary>
    public sealed class GroupClip
    {
        public string From = "";
        public int Version;
        public string GameFolder = "";
        internal GroupLift Pieces;
        internal readonly List<MapObject> Objects = new List<MapObject>();
        internal readonly List<MapScriptRecord> Zones = new List<MapScriptRecord>();
        /// <summary>The script of each copied object and of each item it carries: list and line.</summary>
        private readonly Dictionary<MapObject, (int list, int line)> scripts = new Dictionary<MapObject, (int, int)>();

        public int Count { get { return Objects.Count; } }
        /// <summary>The hex in the middle: it goes under the mouse.</summary>
        public int Middle { get; private set; }

        internal static GroupClip Of(FalloutMap map, MapGroup group, GroupLift lift, string gameFolder)
        {
            var clip = new GroupClip { From = map.Name, Version = map.Version, GameFolder = gameFolder ?? "", Pieces = lift.Copy() };
            clip.Pieces.Under = null;
            clip.Pieces.StartHome = -1;
            clip.Pieces.Pasted = true;
            clip.Pieces.Options.LeaveFloor = false;
            clip.Pieces.By = Vector2Int.zero;
            if (lift.Options.Objects)
            {
                for (int i = 0; i < group.Objects.Count; i++)
                {
                    MapObject copy = group.Objects[i].Clone();
                    copy.Tile = lift.Home[i];
                    foreach (MapObject node in Nodes(copy))
                    {
                        MapScriptRecord record = node.Sid == -1 ? null : map.FindScriptBySid(node.Sid);
                        if (record != null && record.Index >= 0) clip.scripts[node] = (PidUtil.ScriptTypeOfSid(node.Sid), record.Index);
                    }
                    clip.Objects.Add(copy);
                }
                clip.Zones.AddRange(group.Zones.Select(z => z.Clone()));
            }
            else { clip.Pieces.Home = new int[0]; clip.Pieces.ZoneHome = new int[0]; }
            clip.Middle = clip.FindMiddle();
            return clip;
        }

        private int FindMiddle()
        {
            if (Pieces.Covers.Count == 0) return 0;
            List<int> squares = (Pieces.Whole ? Pieces.Covers : Pieces.Covers.Select(HexShift.SquareOf)).ToList();
            int square = (squares.Min(s => s / 100) + squares.Max(s => s / 100)) / 2 * 100 + (squares.Min(s => s % 100) + squares.Max(s => s % 100)) / 2;
            return BuildingGeometry.HexesOf(square)[0];
        }

        private static IEnumerable<MapObject> Nodes(MapObject root)
        {
            yield return root;
            foreach (InventoryEntry entry in root.Inventory)
                if (entry.Item != null) foreach (MapObject node in Nodes(entry.Item)) yield return node;
        }

        /// <summary>Why it cannot be pasted in this map, or null.</summary>
        public string Problem(FalloutMap map, ProtoDatabase db, string gameFolder)
        {
            if (map.Version != Version) return "This copy is from a Fallout " + (Version == 19 ? "1" : "2") + " map. The two games number their objects and tiles in another way, so it cannot go in this map.";
            if (db != null && Objects.SelectMany(Nodes).Any(o => !db.ByPid.ContainsKey(o.Pid))) return "This copy has objects that the open game folder does not have.";
            if (GameFolder != (gameFolder ?? "") && !GameFileSystem.SameFolder(GameFolder, gameFolder)) return "This copy is from " + From + " of another game folder. Its numbers can mean other things here, so it cannot be pasted.";
            int need = Objects.Sum(o => Nodes(o).Count()), room = SceneryFill.FreeIds(map);
            return need > room ? "This copy needs " + need + " objects, but the map has room for only " + room + " more." : null;
        }

        /// <summary>The step that brings the middle of the copy to a hex.</summary>
        public Vector2Int StepTo(int hex)
        {
            if (!Pieces.Whole) return HexShift.Between(Middle, hex);
            int from = HexShift.SquareOf(Middle), to = HexShift.SquareOf(hex);
            return HexShift.OfSquares(from % 100 - to % 100, to / 100 - from / 100);
        }

        /// <summary>Lays a clean copy: new object numbers, scripts of its own, the same inventories and data. It comes back as a group that can be moved on.</summary>
        internal MapGroup Paste(FalloutMap map, int level, Vector2Int by)
        {
            map.EnsureElevation(level);
            var group = new MapGroup { Level = level, Lift = Pieces.Copy() };
            group.Lift.Under = (uint[])map.Tiles[level].Clone();
            var ids = new HashSet<int>();
            var copies = Objects.ToDictionary(o => o, o => o.Clone());
            // Numbers in the old order, carried items last: a blocker is known by the number after that of its object.
            var nodes = Objects.OrderBy(o => o.Id).Select(o => Nodes(o).Zip(Nodes(copies[o]), (a, b) => (a, b)).ToList()).ToList();
            foreach (var list in new[] { nodes.Select(n => n[0]), nodes.SelectMany(n => n.Skip(1)) })
            {
                foreach (var (was, node) in list)
                {
                    node.Id = map.AllocateObjectId(ids);
                    ids.Add(node.Id);
                    node.Elevation = level;
                    node.Sid = node.ScriptIndex = -1;
                    if (node.ObjectType == ObjectType.Critter && node.Data.Length > 7) node.Data[7] = -1; // who hit it last
                    if (scripts.TryGetValue(was, out (int list, int line) script)) map.AttachObjectScript(node, script.line, script.list);
                }
            }
            foreach (MapObject source in Objects) { map.Objects[level].Add(copies[source]); group.Objects.Add(copies[source]); }
            List<MapScriptRecord> all = map.Scripts[(int)ScriptType.Spatial];
            foreach (MapScriptRecord z in Zones)
            {
                MapScriptRecord zone = z.Clone();
                int number = 0;
                while (all.Any(r => PidUtil.Low24(r.Sid) == number)) number++;
                zone.Sid = (int)ScriptType.Spatial << 24 | number;
                zone.LocalVarsOffset = -1;
                all.Add(zone);
                group.Zones.Add(zone);
            }
            group.PutAt(map, by, false);
            return group;
        }
    }
}
