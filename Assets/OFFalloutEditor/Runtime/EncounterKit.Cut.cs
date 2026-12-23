using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    public sealed partial class EncounterKit
    {
        private const int Often = 3, LotGap = 5, PlantGap = 3, WidestLot = 56, EdgeBlock = 3, Leaks = 20000;

        private Backdrop CutBackdrop(string terrain, string name, byte[] bytes, FalloutMap map, Dictionary<(int pid, int tile), int> seen)
        {
            int e = map.EnteringElevation;
            List<MapObject> all = map.Objects[e];
            var back = new Backdrop { Terrain = terrain, Map = name, Bytes = bytes, Level = e, Start = map.EnteringTile };
            uint[] tiles = map.Tiles[e];
            for (int s = 0; s < tiles.Length; s++)
            {
                int tile = GroundFill.Floor(tiles[s]);
                if (IsDark(tile)) back.Dark.Add(s);
                // The desert and the city are laid new; cliffs and shore stay, and so does what joins them.
                else if (IsGround(tile) || AllNew(terrain) || !IsLand(tile)) back.Ground.Add(s);
            }
            back.Sand = GroundLibrary.PlaceOf(Library.Sand, tiles, out _, out _);

            var covers = new List<Rect>();
            foreach (MapObject o in all.Where(o => o.Tile >= 0 && IsCover(NameOf(o))))
            {
                FrmFrame frame = Art.GetObjectFrame(o.Fid, o.Rotation, o.Frame);
                if (frame == null) continue;
                MapScenePainter.FramePlace(o, frame, 0f, 0f, out float left, out float top);
                covers.Add(new Rect(left, top, frame.Width, frame.Height));
            }
            for (int h = 0; h < MapConstants.HexCount; h++)
            {
                if (back.Dark.Contains(HexShift.SquareOf(h))) continue;
                MapScenePainter.HexCenter(h, out float x, out float y);
                if (!covers.Any(r => r.Contains(new Vector2(x, y)))) back.Open.Add(h);
            }
            back.Exits.UnionWith(all.Where(o => o.Tile >= 0 && PidUtil.IsExitGrid(o.Pid)).Select(o => o.Tile));
            KeepReached(back);
            for (int i = 0; i < all.Count; i++)
            {
                MapObject o = all[i];
                if (o.Tile < 0) continue;
                string n = NameOf(o);
                bool frame = IsFrame(o) || IsCover(n);
                bool block = BuildingTemplate.IsBlocker(Db, o.Pid), outside = !back.Open.Contains(o.Tile) && !back.Exits.Contains(o.Tile);
                // Hidden blockers along the border keep the player inside.
                bool edge = block && HexLattice.Disc(o.Tile, EdgeBlock).Any(h => !back.Open.Contains(h) && !back.Exits.Contains(h));
                bool stays = frame || edge || outside && block
                    || !AllNew(terrain) && (IsShore(n) || IsCliff(n) || !IsGrass(n) && !IsTree(n) && (seen[(o.Pid, o.Tile)] >= Often || outside && !IsPlant(n)));
                if (!stays) continue;
                back.Keep.Add(i);
                if (!frame && back.Open.Contains(o.Tile)) back.Solid.Add(o.Tile);
            }
            HashSet<int> room = CaveCheck.Walk(back.Start, CaveCheck.Blocked(map, e, Db));
            back.Room = room.Count;
            if (!back.Open.Contains(back.Start)) return null;
            FindGaps(back, room);
            return back;
        }

        internal static bool AllNew(string terrain) { return terrain == "Desert" || terrain == "City"; }

        private bool IsLand(int tile) { return StartsWith(TileBlend.Family(Db.TileName(tile) ?? ""), "mnt", "cav", "shore", "wat"); }

        /// <summary>A few maps of the game have a hole in their border themselves: then only the open part counts.</summary>
        private void FindGaps(Backdrop back, HashSet<int> room)
        {
            var inside = new HashSet<int>(back.Open.Where(h => back.Ground.Contains(HexShift.SquareOf(h))));
            inside.UnionWith(back.Exits);
            if (room.Count < Leaks) inside.UnionWith(room);
            FalloutMap bare = FalloutMapIO.ReadBytes(back.Bytes, Db.SubtypeOf);
            EncounterBuilder.Strip(bare, back);
            HashSet<int> blocked = CaveCheck.Blocked(bare, back.Level, Db);
            back.Gaps.AddRange(CaveCheck.Walk(back.Start, blocked).Where(h => !inside.Contains(h) && HexLattice.Ring1(h).Any(inside.Contains)));
        }

        /// <summary>Open ground behind the exits, or cut off by the covers, is not a part of the play area.</summary>
        private static void KeepReached(Backdrop back)
        {
            var reached = new HashSet<int> { back.Start };
            var queue = new List<int> { back.Start };
            for (int i = 0; i < queue.Count; i++)
                foreach (int n in HexLattice.Ring1(queue[i]))
                    if (back.Open.Contains(n) && !back.Exits.Contains(n) && reached.Add(n)) queue.Add(n);
            back.Open.IntersectWith(reached);
        }

        private void CutLots(FalloutMap map, Backdrop back)
        {
            int e = back.Level;
            List<MapObject> all = map.Objects[e];
            var left = new List<(MapObject o, int x, int y, bool plant)>();
            for (int i = 0; i < all.Count; i++)
            {
                MapObject o = all[i];
                if (o.Tile < 0 || back.Keep.Contains(i) || !back.Open.Contains(o.Tile) || BuildingTemplate.IsBlocker(Db, o.Pid)) continue;
                string n = NameOf(o);
                if (n.Length == 0 || IsCliff(n) || IsGrass(n) || IsTree(n)) continue;
                left.Add((o, BuildingGeometry.Hx(o.Tile), BuildingGeometry.Hy(o.Tile), IsPlant(n)));
            }
            while (left.Count > 0)
            {
                var group = new List<(MapObject o, int x, int y, bool plant)> { left[0] };
                left.RemoveAt(0);
                for (int i = 0; i < group.Count; i++)
                    for (int k = left.Count - 1; k >= 0; k--)
                    {
                        int gap = group[i].plant || left[k].plant ? PlantGap : LotGap;
                        if (Math.Abs(left[k].x - group[i].x) > gap || Math.Abs(left[k].y - group[i].y) > gap) continue;
                        group.Add(left[k]);
                        left.RemoveAt(k);
                    }
                if (group.Max(g => g.x) - group.Min(g => g.x) > WidestLot || group.Max(g => g.y) - group.Min(g => g.y) > WidestLot) continue;
                CutLot(map, back, group.Select(g => g.o).ToList());
            }
        }

        private void CutLot(FalloutMap map, Backdrop back, List<MapObject> core)
        {
            var squares = new HashSet<int>(core.Select(o => HexShift.SquareOf(o.Tile)));
            // A big group brings the floor inside its walls and the grass between its things.
            if (core.Count >= SmallLot) squares = Filled(squares);
            squares.RemoveWhere(s => back.Dark.Contains(s));
            // A group at the border of the play area would come out cut in half.
            if (squares.SelectMany(BuildingGeometry.HexesOf).Any(h => !back.Open.Contains(h))) return;
            HashSet<MapObject> away = CloseFence(map, back, core, squares);
            MapGroup group = MapGroup.Pick(map, back.Level, squares, Db, Art);
            var stays = new HashSet<MapObject>(back.Keep.Select(i => map.Objects[back.Level][i]));
            group.Objects.RemoveAll(o => stays.Contains(o) || away.Contains(o));
            group.HoldsStart = false;
            GroupLift lift = GroupLift.Take(map, group, GroupOptions.All, Db.TileNames, () => Library.Sand);
            // The new map has its own ground: only floors made by people go along.
            foreach (int s in lift.Floor.Keys.ToList()) if (IsGround((int)lift.Floor[s])) lift.Floor.Remove(s);
            lift.Settle(true);
            GroupClip clip = GroupClip.Of(map, group, lift, "");
            int middle = HexShift.SquareOf(clip.Middle);
            var lot = new Lot { Map = back.Map, Clip = clip, Count = core.Count, Kind = KindOf(core), From = squares };
            lot.Label = lot.Kind + ", " + back.Map;
            lot.Shape = lift.Covers.Select(s => (s % 100 - middle % 100, s / 100 - middle / 100)).ToList();
            foreach (MapObject o in core) lot.Marks.Add((o.Pid, BuildingGeometry.Hx(o.Tile) - core.Min(c => BuildingGeometry.Hx(c.Tile)), BuildingGeometry.Hy(o.Tile) - core.Min(c => BuildingGeometry.Hy(c.Tile))));
            if (lot.Kind == "Walls" || back.Terrain == "City" && core.Any(o => o.ObjectType == ObjectType.Wall)) return;   // Pieces of a cliff that only one map has.
            List<Lot> list = core.Count >= SmallLot ? Lots : Small;
            // The game used some groups on more than one map.
            if (list.Any(l => l.Marks.Count(lot.Marks.Contains) * 10 >= Math.Max(l.Marks.Count, lot.Marks.Count) * 7)) return;
            list.Add(lot);
        }

        /// <summary>The squares with the holes and gaps between them closed, row by row and column by column.</summary>
        private static HashSet<int> Filled(HashSet<int> squares)
        {
            var all = new HashSet<int>(squares);
            foreach (var row in squares.GroupBy(s => s / 100)) for (int x = row.Min(s => s % 100); x <= row.Max(s => s % 100); x++) all.Add(row.Key * 100 + x);
            var both = new HashSet<int>();
            foreach (var column in squares.GroupBy(s => s % 100)) for (int y = column.Min(s => s / 100); y <= column.Max(s => s / 100); y++) both.Add(y * 100 + column.Key);
            all.IntersectWith(both);
            all.UnionWith(squares);
            return all;
        }

        private string KindOf(List<MapObject> core)
        {
            List<string> names = core.Select(NameOf).ToList();
            int Has(params string[] starts) { return names.Count(n => StartsWith(n, starts)); }
            int tents = Has("ybk") / 12, animals = core.Count(o => o.ObjectType == ObjectType.Critter);
            if (tents > 1) return tents + " tents";
            if (tents == 1) return "Tent";
            if (Has("fen") >= 12) return core.Count(o => o.ObjectType == ObjectType.Wall) - Has("fen") >= 12 ? "House with corral" : "Corral";
            if (Has("jbs", "jas", "jcs", "jds", "jdd") + Has("adb") >= 6) return core.Count >= 60 ? "House" : "Shed";
            if (Has("corn", "cab", "maryj") * 2 >= names.Count) return "Garden";
            if (Has("cross", "grave") > 0) return "Graves";
            if (Has("car", "ccart", "shorcar") > 0) return "Wreck";
            if (Has("rock", "drock", "bone") * 2 >= names.Count) return "Rocks and bones";
            if (core.Any(o => o.ObjectType == ObjectType.Wall)) return "Walls";
            return "Junk";
        }

        private void CutWoods(FalloutMap map, Backdrop back)
        {
            var at = new Dictionary<int, List<MapObject>>();
            foreach (MapObject o in map.Objects[back.Level].Where(o => o.Tile >= 0 && back.Open.Contains(o.Tile)))
            {
                string n = NameOf(o);
                if (!IsGrass(n) && !IsTree(n)) continue;
                int block = BuildingGeometry.Hy(o.Tile) / WoodSize * 100 + BuildingGeometry.Hx(o.Tile) / WoodSize;
                if (!at.TryGetValue(block, out List<MapObject> list)) at[block] = list = new List<MapObject>();
                list.Add(o);
            }
            foreach (List<MapObject> list in at.Values)
            {
                if (list.Count(o => IsTree(NameOf(o))) < 12) continue;
                var wood = new Wood();
                foreach (MapObject o in list) wood.Things.Add((o, BuildingGeometry.Hx(o.Tile) % WoodSize, BuildingGeometry.Hy(o.Tile) % WoodSize));
                Woods.Add(wood);
            }
        }

        private void LearnGrass(GameFileSystem fs)
        {
            var wanted = Library.Patches.GroupBy(p => p.Map).ToDictionary(g => g.Key, g => g.ToList());
            foreach (var pair in fs.EveryArchiveMap(wanted.ContainsKey))
            {
                if (!wanted.TryGetValue(pair.name, out List<GroundPatch> patches)) continue;
                FalloutMap map;
                try { map = FalloutMapIO.ReadBytes(pair.data, Db.SubtypeOf); } catch (Exception) { continue; }
                foreach (GroundPatch p in patches.Where(p => !Grass.ContainsKey(p)))
                {
                    if (!map.HasElevation(p.Level)) continue;
                    // The same name can be in more than one archive: take the map that has this patch.
                    if (Enumerable.Range(0, p.Count).Any(i => GroundFill.Floor(map.Tiles[p.Level][(p.FromY + p.Y[i]) * 100 + p.FromX + p.X[i]]) != p.Tiles[i])) continue;
                    var own = new HashSet<int>(Enumerable.Range(0, p.Count).Select(i => (p.FromY + p.Y[i]) * 100 + p.FromX + p.X[i]));
                    Grass[p] = map.Objects[p.Level].Where(o => o.Tile >= 0 && own.Contains(HexShift.SquareOf(o.Tile)) && IsGrass(NameOf(o)))
                        .Select(o => (o, HexShift.SquareOf(o.Tile) % 100 - p.FromX, HexShift.SquareOf(o.Tile) / 100 - p.FromY)).ToList();
                }
            }
        }
    }
}
