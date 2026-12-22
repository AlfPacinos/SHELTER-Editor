using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>
    /// The hexes a piece of wide scenery or a container needs blocked. The engine blocks one hex for each scenery object
    /// and none for an item, so the original maps lay invisible blockers under everything else that looks solid.
    /// The shapes of the game's own art come from those maps (SolidShapes.Table); other art is judged by its picture.
    /// </summary>
    public static partial class SolidShapes
    {
        public sealed class Shape
        {
            /// <summary>Screen offsets from the object's hex, for HexLattice.Step. A container can have its own hex (0, 0).</summary>
            public readonly List<Vector2Int> Offsets;
            /// <summary>True when the original maps gave the answer, false when it is judged from the picture.</summary>
            public readonly bool Learned;
            public Shape(IEnumerable<Vector2Int> offsets, bool learned) { Offsets = offsets.ToList(); Learned = learned; }
        }

        public static readonly Shape Nothing = new Shape(new Vector2Int[0], true);
        /// <summary>Scenery narrower than this covers no other hex.</summary>
        public const int MinWidth = 44;
        /// <summary>Hidden, flat (rugs, blood) or walk-through objects are not solid.</summary>
        private const int NotSolidFlags = 0x01 | 0x08 | WallBlockers.NoBlockFlag;

        // The guess of a picture lives as long as the picture stays loaded.
        private static readonly ConditionalWeakTable<FrmFrame, Shape> guesses = new ConditionalWeakTable<FrmFrame, Shape>();
        private static Dictionary<string, Shape> learned;
        private static HashSet<string> openNames;

        public static bool IsContainer(ProtoDatabase db, int pid)
        {
            return PidUtil.TypeOf(pid) == (int)ObjectType.Item && db.TryGet(pid, out ProtoInfo p) && p.Subtype == 1;
        }

        /// <summary>True for wide solid scenery and for containers. Doors, stairs, ladders, rugs and blockers are not.</summary>
        public static bool Candidate(ProtoDatabase db, MapObject o, FrmFrame frame)
        {
            if (db == null || o == null || (o.Flags & NotSolidFlags) != 0 || !db.TryGet(o.Pid, out ProtoInfo p)) return false;
            if (o.ObjectType == ObjectType.Item) return p.Subtype == 1;
            return o.ObjectType == ObjectType.Scenery && p.Subtype == 5 && frame != null && frame.Width >= MinWidth && !BuildingTemplate.IsBlocker(db, o.Pid);
        }

        public static Shape For(ProtoDatabase db, GameArt art, MapObject o)
        {
            FrmFrame frame = art == null || o == null ? null : art.GetObjectFrame(o.Fid, o.Rotation, 0);
            if (!Candidate(db, o, frame)) return Nothing;
            bool container = o.ObjectType == ObjectType.Item;
            // The maps only show direction 0; a turned picture can cover other hexes.
            if (frame != null && frame.Direction == 0 && Learned.TryGetValue(Key(container, frame.Path), out Shape known)) return known;
            db.TryGet(o.Pid, out ProtoInfo proto);
            if (StaysOpen(container, proto.Name)) return Nothing;
            if (frame == null) return new Shape(new[] { Vector2Int.zero }, false);
            return guesses.GetValue(frame, f => new Shape(GuessFor(f, container), false));
        }

        // Things to walk through or under, thin things, and force fields, which a script can switch off.
        private static readonly string[] OpenWords = { "door", "arch", "entrance", "gate", "pipe", "pole", "sign", "light", "lamp", "banner", "ramp", "bridge", "stair", "beam", "support", "field", "window", "picture", "water" };
        private static readonly string[] SolidWords = { "tank", "pump", "heater", "fountain", "cooler" };

        /// <summary>True when only the name can say that a thing needs no blockers. Used for art the maps say nothing about.</summary>
        public static bool StaysOpen(bool container, string name)
        {
            return OpenNames.Contains(Key(container, name)) || (!container && NamedOpen(name));
        }

        public static bool NamedOpen(string name)
        {
            string n = (name ?? "").ToLowerInvariant();
            return OpenWords.Any(n.Contains) && !SolidWords.Any(n.Contains);
        }

        private static IEnumerable<Vector2Int> GuessFor(FrmFrame frame, bool container)
        {
            var hexes = frame.Width >= MinWidth ? Guess(frame) : new List<Vector2Int>();
            return container ? hexes.Prepend(Vector2Int.zero) : hexes;
        }

        /// <summary>Items and scenery have art folders of their own, so a container's name gets a mark in front.</summary>
        public static string Key(bool container, string pathOrName)
        {
            string name = (pathOrName ?? "").ToLowerInvariant();
            name = name.Substring(name.LastIndexOf('/') + 1);
            if (name.EndsWith(".frm")) name = name.Substring(0, name.Length - 4);
            return container ? "+" + name : name;
        }

        public static Dictionary<string, Shape> Learned { get { return learned ?? (learned = Parse(Table)); } }
        /// <summary>Names of things the game often places and leaves open, for art that is not in the table: trees, lamps, poles.</summary>
        public static HashSet<string> OpenNames { get { return openNames ?? (openNames = new HashSet<string>(OpenNameList.Split('|'))); } }

        /// <summary>"name x,y x,y|name|...": offsets in steps of 16 across and 12 down. A name alone needs no blockers.</summary>
        public static Dictionary<string, Shape> Parse(string text)
        {
            var shapes = new Dictionary<string, Shape>();
            foreach (string entry in text.Split('|'))
            {
                string[] parts = entry.Split(' ');
                if (parts[0].Length == 0) continue;
                shapes[parts[0]] = new Shape(parts.Skip(1).Select(p => p.Split(',')).Select(p => new Vector2Int(int.Parse(p[0]) * 16, int.Parse(p[1]) * 12)), true);
            }
            return shapes;
        }

        public static string Format(string name, IEnumerable<Vector2Int> offsets)
        {
            return string.Join(" ", new[] { name }.Concat(offsets.OrderBy(o => o.y).ThenBy(o => o.x).Select(o => o.x / 16 + "," + o.y / 12)));
        }
    }
}
