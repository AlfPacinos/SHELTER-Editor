using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Building tilesets: from a style of the game to a file, and from a file to a style the building tools draw with.</summary>
    public sealed partial class Tileset
    {
        /// <summary>The house a roof is laid out on starts here; walls stand on odd hexes.</summary>
        private const int HouseAt = 91;
        /// <summary>Squares of the roof block in one direction, eaves included.</summary>
        public static int RoofCells(int hexes) { return (hexes + 2 * BuildingTemplate.RoofMargin - 1) / 2; }
        private static int RoofHex(int cell) { return 1 - BuildingTemplate.RoofMargin + 2 * cell; }

        public static Tileset FromStyle(BuildingTemplate style, ArtNames names, string name)
        {
            BuildingKit k = style.Kit;
            var t = new Tileset
            {
                Kind = TilesetKind.Building, Name = name, Corners = k.Corners.ToArray(), FrontFirst = k.FrontFirst ?? "", LeftStart = k.LeftStart, RightStart = k.RightStart, Stepped = k.Adobe,
                Back = k.Walls[0].ToArray(), Front = k.Walls[1].ToArray(), Left = k.Walls[2].ToArray(), Right = k.Walls[3].ToArray(), HouseW = style.W, HouseH = style.H,
                Extra = k.Extra.Where(k.Protos.ContainsKey).ToArray(),
            };
            for (int i = 0; i < 4; i++) t.Floor.Names[i] = names.OfTile((int)(style.Floor[i] & 0x0FFF));
            t.Roof = new TileGrid(RoofCells(style.W), RoofCells(style.H));
            for (int y = 0; y < t.Roof.H; y++)
                for (int x = 0; x < t.Roof.W; x++)
                    if (style.Roof.TryGetValue(BuildingGeometry.SquareOf(style.X0 + RoofHex(x), style.Y0 + RoofHex(y)), out uint tile)) t.Roof.Set(x, y, names.OfTile((int)(tile & 0x0FFF)));
            foreach (WallOpening o in style.Doors.Concat(style.Windows))
            {
                var copy = new TilesetOpening { Side = o.Side, Length = o.Length, Parity = o.Parity, Door = o.IsDoor, Ends = o.Ends.Select(e => End(names, e.Item1) + " " + End(names, e.Item2)).ToArray() };
                foreach (var cell in o.Cells.OrderBy(c => c.Key.Item1).ThenBy(c => c.Key.Item2))
                    foreach (TemplatePiece p in cell.Value)
                        copy.Pieces.Add(new TilesetPiece { Along = cell.Key.Item1, Away = cell.Key.Item2, Art = BuildingTemplate.IsHiddenWall(p.Pid) ? "" : names.OfPid(p.Pid), Rotation = p.Rotation, Flags = p.Flags, Door = p.IsDoor });
                t.Openings.Add(copy);
            }
            return t;
        }

        private static string End(ArtNames names, int pid) { string n = pid == 0 ? "" : names.OfPid(pid); return n.Length > 0 ? n : "-"; }
        private static int EndPid(ArtNames names, string name) { return names.Building.TryGetValue(name, out ProtoInfo p) ? p.Pid : 0; }

        /// <summary>A roof block for a house of this size, all of one tile.</summary>
        public void ResetRoof(string tile)
        {
            Roof = new TileGrid(RoofCells(HouseW), RoofCells(HouseH));
            for (int y = 2; y < Roof.H - 2; y++) for (int x = 2; x < Roof.W - 2; x++) Roof.Set(x, y, tile);
        }

        /// <summary>The style to draw with. Null when something is missing; "problems" says what.</summary>
        public BuildingTemplate ToStyle(ArtNames names, List<string> problems)
        {
            string[][] walls = { Back, Front, Left, Right };
            for (int side = 0; side < 4; side++)
            {
                string label = new[] { "back", "front", "left", "right" }[side];
                if (walls[side].Length == 0 || walls[side].Any(n => n.Length == 0)) problems.Add("The " + label + " wall has an empty slot.");
                else if (side < BuildingKit.Left && walls[side].Length % 2 != 0) problems.Add("The " + label + " wall needs its sprites in pairs: a wide one, then a narrow one.");
            }
            if (Corners.Any(c => c.Length == 0)) problems.Add("Each of the 4 corners needs a sprite.");
            string[] used = walls.SelectMany(w => w).Concat(Corners).Concat(new[] { FrontFirst }).Concat(Openings.SelectMany(o => o.Pieces).Select(p => p.Art)).Where(n => n.Length > 0).Distinct().ToArray();
            Missing(used.Where(n => !names.Building.ContainsKey(n)), "wall, door or window sprites", problems);
            Missing(Floor.Names.Concat(Roof.Names).Where(n => n.Length > 0 && !names.Tiles.ContainsKey(n)), "tiles", problems);
            foreach (TilesetOpening o in Openings)
                if (o.Door && !o.Pieces.Any(p => p.Door && p.Art.Length > 0)) { problems.Add("A door has no door sprite in it."); break; }
            if (problems.Count > 0) return null;

            var kit = new BuildingKit { Key = "own:" + Name, Label = Name, Corners = Corners.ToArray(), FrontFirst = FrontFirst.Length > 0 ? FrontFirst : null, LeftStart = LeftStart, RightStart = RightStart, Adobe = Stepped, Extra = Extra.ToArray() };
            for (int side = 0; side < 4; side++) kit.Walls[side] = walls[side].ToArray();
            // Plain wall sprites used in a door stay plain; the rest of its sprites are frame, door or window.
            var plain = new HashSet<string>(walls.SelectMany(w => w).Concat(Corners).Concat(Extra).Concat(new[] { FrontFirst }));
            var special = Openings.SelectMany(o => o.Pieces.Select(p => (p.Art, o.Door, p.Door))).Where(p => p.Art.Length > 0 && !plain.Contains(p.Art)).ToList();
            bool IsWall(string n) { return names.Building.TryGetValue(n, out ProtoInfo p) && PidUtil.TypeOf(p.Pid) == (int)ObjectType.Wall; }
            kit.Openings = special.Where(p => IsWall(p.Art)).Select(p => p.Art).Distinct().ToArray();
            kit.Doors = special.Where(p => !IsWall(p.Art)).Select(p => p.Art).Distinct().ToArray();
            kit.WindowArt = new HashSet<string>(special.Where(p => !p.Item2).Select(p => p.Art).Except(special.Where(p => p.Item2).Select(p => p.Art)));
            if (!kit.Resolve(names.Building)) { problems.Add("A sprite is missing in this game."); return null; }

            var style = new BuildingTemplate { Kit = kit, Family = kit.Key, Label = "* " + Name, X0 = HouseAt, Y0 = HouseAt, W = HouseW, H = HouseH };
            for (int i = 0; i < 4; i++) style.Floor[i] = (uint)names.Tile(Floor.Names[i % Floor.Names.Length]);
            for (int y = 0; y < Roof.H; y++)
                for (int x = 0; x < Roof.W; x++)
                {
                    int tile = names.Tile(Roof.At(x, y));
                    if (tile > MapConstants.NoTile) style.Roof[BuildingGeometry.SquareOf(HouseAt + RoofHex(x), HouseAt + RoofHex(y))] = (uint)tile;
                }
            foreach (TilesetOpening o in Openings)
            {
                var w = new WallOpening { Side = o.Side, Length = o.Length, IsDoor = o.Door, Count = 1, Source = "your tileset", Parity = o.Side < BuildingKit.Left ? Math.Max(0, o.Parity) : o.Parity };
                foreach (string[] e in o.Ends.Select(e => e.Split(' ')).Where(e => e.Length == 2)) w.Ends.Add((EndPid(names, e[0]), EndPid(names, e[1])));
                if (w.Ends.Count == 0) w.Ends.Add((0, 0));
                for (int k = 0; k < o.Length; k++) w.Cells[(k, 0)] = new List<TemplatePiece>();
                foreach (TilesetPiece p in o.Pieces)
                {
                    if (!w.Cells.TryGetValue((p.Along, p.Away), out List<TemplatePiece> cell)) w.Cells[(p.Along, p.Away)] = cell = new List<TemplatePiece>();
                    cell.Add(p.Art.Length == 0 ? new TemplatePiece { Pid = BuildingTemplate.HiddenWallPid, Flags = p.Flags == TemplatePiece.ProtoFlags ? BuildingTemplate.HiddenWallFlags : p.Flags }
                        : new TemplatePiece { Pid = names.Building[p.Art].Pid, Rotation = p.Rotation, Flags = p.Flags, IsDoor = p.Door });
                }
                // A hex nothing stands on would be a hole in the wall.
                for (int k = 0; k < o.Length; k++)
                    if (Enumerable.Range(-1, 3).All(d => !w.Cells.TryGetValue((k, d), out List<TemplatePiece> c) || c.Count == 0)) w.Cells[(k, 0)].Add(new TemplatePiece { Pid = BuildingTemplate.HiddenWallPid, Flags = BuildingTemplate.HiddenWallFlags });
                (o.Door ? style.Doors : style.Windows).Add(w);
            }
            return style;
        }

        private static void Missing(IEnumerable<string> names, string what, List<string> problems)
        {
            List<string> list = names.Distinct().ToList();
            if (list.Count > 0) problems.Add("This game does not have these " + what + ": " + string.Join(", ", list.Take(8)) + (list.Count > 8 ? " and " + (list.Count - 8) + " more" : "") + ".");
        }
    }
}
