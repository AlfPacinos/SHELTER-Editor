using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self test for the road brush and Draw street: no broken curb, wrong corner or missing edge, whatever is drawn.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static int Sq(int x, int y) { return y * 100 + x; }

        /// <summary>A map of desert sand that lies as the game lays it.</summary>
        private static FalloutMap SandMap(TileBlend blend)
        {
            var map = FalloutMap.CreateNew("SAND.MAP", FalloutGame.Fallout2);
            for (int s = 0; s < 10000; s++) map.SetTileArtId(0, s, false, blend.Sand.TileAt(s, (0, 0)), 0, true);
            return map;
        }

        private static void TestRoads(GameFileSystem vfs, ProtoDatabase db, GameArt art, TileBlend blend)
        {
            TestRoadTable(vfs, db, blend);
            TestStreets(db, art, blend);
            TestStreetsOnGameMaps(vfs, db, art, blend);
            TestRoadStrokes(art, blend);
            TestRoadsInEditor(db, art, blend);
            TestRoadsFallout1(Environment.GetEnvironmentVariable("OF_FALLOUT1_GAME") ?? "C:/Program Files (x86)/Steam/steamapps/common/Fallout");
        }

        private static void TestRoadsFallout1(string root)
        {
            if (!Directory.Exists(root)) return;
            using (GameFileSystem vfs = GameFileSystem.Open(root))
            {
                ProtoDatabase db = ProtoDatabase.Load(vfs);
                TileBlend blend = TileBlend.Learn(vfs, db);
                List<string> kinds = blend.Streets.Kinds();
                int broken = kinds.Count == 0 ? -1 : 0;
                for (int seed = 0; seed < 24 && kinds.Count > 0; seed++)
                {
                    broken += Crossing(blend, kinds[seed % kinds.Count], seed, out FalloutMap map);
                    if (seed < 1) SaveBuildingShot(map, new GameArt(vfs), "street_fallout1", 100, 100, 0.55f, false);
                }
                Check(kinds.Count == 6 && blend.BrushKinds().Count == 3 && broken == 0, "Roads: with the tiles of Fallout 1 there are " + kinds.Count + " streets and the brush paints " + string.Join(", ", blend.BrushKinds()) + " (" + broken + " broken corners)");
            }
        }

        /// <summary>The corners of the tiles, held against every map of the game.</summary>
        private static void TestRoadTable(GameFileSystem vfs, ProtoDatabase db, TileBlend blend)
        {
            int corners = 0, broken = 0, beside = 0, besideRight = 0;
            foreach (string name in vfs.ListMapNames())
            {
                FalloutMap map;
                try { map = FalloutMapIO.ReadBytes(vfs.ReadMapForEdit(name), db.SubtypeOf); } catch (Exception) { continue; }
                foreach (uint[] tiles in map.PresentElevations().Select(e => map.Tiles[e]))
                {
                    broken += blend.Roads.BrokenCorners(tiles).Count;
                    for (int s = 101; s < 9999; s++)
                    {
                        string c = blend.Roads.CornersOf(FloorAt(tiles, s));
                        if (c == null || RoadTiles.AllGround(c)) continue;
                        corners++;
                        if (c.Count(k => k == 'R') != 3 || !c.Contains('K')) continue;
                        string next = blend.Roads.CornersOf(FloorAt(tiles, s + (c.IndexOf('K') % 2 == 0 ? -1 : 1)));
                        if (next == null) continue;
                        beside++;
                        if (blend.Roads.BesideCorner(c, next.Contains('C')) == FloorAt(tiles, s)) besideRight++;
                    }
                }
            }
            Check(corners > 40000 && broken < corners * 0.12, "Roads: in the game's maps the tiles agree about their corners as the table says, but for " + broken + " of " + corners);
            Check(beside > 400 && besideRight > beside * 0.98, "Roads: the tile beside a round corner is the game's in " + besideRight + " of " + beside + " places");
            Check(blend.BrushKinds().Count == 4 && blend.Streets.Kinds().Count == 6, "Roads: the brush paints " + string.Join(", ", blend.BrushKinds()) + "; streets: " + string.Join("; ", blend.Streets.Kinds()));
            // A game folder without the tiles a mod added has all of it too.
            var plain = new TileBlend(db.TileNames.Select(n => (n ?? "").ToLowerInvariant().Replace(".frm", "").EndsWith("b") && (n.StartsWith("curb", StringComparison.OrdinalIgnoreCase) || n.StartsWith("road", StringComparison.OrdinalIgnoreCase)) ? "" : n).ToArray());
            foreach (int s in Enumerable.Range(0, 10000)) plainTiles[s] = (uint)blend.Sand.TileAt(s, (0, 0));
            for (int i = 0; i < 9; i++) plain.Add(plainTiles);
            int bad = 0;
            for (int seed = 0; seed < 20; seed++) bad += Crossing(plain, plain.Streets.Kinds()[seed % 6], seed, out _);
            Check(plain.Streets.Kinds().Count == 6 && bad == 0, "Roads: without the extra tiles of a mod the streets have no broken corner either (" + bad + ")");
        }

        private static readonly uint[] plainTiles = new uint[10000];

        private static int Crossing(TileBlend blend, string kind, int seed, out FalloutMap map)
        {
            var random = new Random(seed);
            map = SandMap(blend);
            blend.Streets.Draw(map, 0, kind, Sq(30, 50), Sq(70, 50), random);
            blend.Streets.Draw(map, 0, kind, Sq(50, 32), Sq(50, 68), random);
            return blend.Roads.BrokenCorners(map.Tiles[0]).Count;
        }

        private static void TestStreets(ProtoDatabase db, GameArt art, TileBlend blend)
        {
            int drawn = 0, broken = 0, lines = 0, wrongLines = 0, noKerb = 0;
            List<string> kinds = blend.Streets.Kinds();
            var lineTiles = new HashSet<int>(blend.Roads.Lines.SelectMany(l => l));
            void Look(FalloutMap map)
            {
                drawn++;
                uint[] t = map.Tiles[0];
                broken += blend.Roads.BrokenCorners(t).Count;
                for (int s = 101; s < 9899; s++)
                {
                    string c = blend.Roads.CornersOf(FloorAt(t, s));
                    if (c == null || s % 100 == 0 || s % 100 == 99) continue;
                    // Road never touches a whole sidewalk tile, and never ends on plain sand.
                    if (c == "RRRR") foreach (int n in new[] { s - 1, s + 1, s - 100, s + 100 }) { string d = blend.Roads.CornersOf(FloorAt(t, n)); if (d == "CCCC" || d == "SSSS") noKerb++; }
                    if (!lineTiles.Contains(FloorAt(t, s))) continue;
                    lines++;
                    int step = blend.Roads.Lines[0].Contains(FloorAt(t, s)) ? 100 : 1;
                    bool Curb(int way) { return Enumerable.Range(1, 4).Any(k => { string d = blend.Roads.CornersOf(FloorAt(t, s + way * step * k)); return d != null && d.Contains('K'); }); }
                    if (!Curb(1) || !Curb(-1)) wrongLines++;
                }
            }
            for (int k = 0; k < kinds.Count; k++)
                for (int seed = 0; seed < 6; seed++)
                {
                    foreach (int length in new[] { 0, 1, 3, 9, 60 })
                        foreach (bool along in new[] { true, false })
                        {
                            FalloutMap one = SandMap(blend);
                            blend.Streets.Draw(one, 0, kinds[k], Sq(20, 20), along ? Sq(20 + length, 20) : Sq(20, 20 + length), new Random(seed));
                            Look(one);
                        }
                    Crossing(blend, kinds[k], seed, out FalloutMap cross);
                    Look(cross);
                    // Two bends, a street that ends on another, one out of the middle, and one over the edge of the map.
                    var random = new Random(seed);
                    FalloutMap town = SandMap(blend);
                    string other = kinds[(k + seed) % kinds.Count];
                    blend.Streets.Draw(town, 0, kinds[k], Sq(25, 30), Sq(70, 30), random);
                    blend.Streets.Draw(town, 0, kinds[k], Sq(70, 30), Sq(70, 65), random);
                    blend.Streets.Draw(town, 0, kinds[k], Sq(25, 65), Sq(70, 65), random);
                    blend.Streets.Draw(town, 0, other, Sq(45, 30), Sq(45, 65), random);
                    blend.Streets.Draw(town, 0, other, Sq(45, 48), Sq(57, 48), random);
                    blend.Streets.Draw(town, 0, other, Sq(80, 98), Sq(99, 98), random);
                    Look(town);
                    if (seed == 0) SaveBuildingShot(town, art, "street_town_" + k, 100, 96, 0.4f, false);
                }
            Check(broken == 0 && noKerb == 0, "Streets: " + drawn + " drawings (straight, crossings, bends, joined, over the edge) have " + broken + " broken corners and " + noKerb + " places with no curb or edge");
            Check(lines > 500 && wrongLines <= lines / 1000, "Streets: the yellow line runs only where a curb is on both sides (" + lines + " tiles, " + wrongLines + " wrong)");

            // The check itself must see a fault: one curb the wrong way round, and a road that is cut off.
            Crossing(blend, kinds[0], 1, out FalloutMap bad);
            int curb = Enumerable.Range(0, 10000).First(s => blend.Roads.CornersOf(FloorAt(bad.Tiles[0], s)) == "CKCK");
            bad.SetTileArtId(0, curb, false, blend.Roads.Usual("KCKC"), 0, true);
            int turned = blend.Roads.BrokenCorners(bad.Tiles[0]).Count;
            for (int y = 40; y < 60; y++) bad.SetTileArtId(0, Sq(60, y), false, blend.Sand.TileAt(Sq(60, y), (0, 0)), 0, true);
            Check(turned >= 2 && blend.Roads.BrokenCorners(bad.Tiles[0]).Count > turned + 8, "Streets: a curb the wrong way round and a road cut off by sand are found as faults");
        }

        /// <summary>New streets on towns of the game: nothing beside them changes, and the map gets no new fault.</summary>
        private static void TestStreetsOnGameMaps(GameFileSystem vfs, ProtoDatabase db, GameArt art, TileBlend blend)
        {
            int before = 0, after = 0, far = 0, streets = 0;
            var floors = new List<string>();
            foreach (string name in new[] { "NEWR1.MAP", "DENBUS1.MAP", "KLADWTWN.MAP", "SFCHINA.MAP", "NCR1.MAP", "MODMAIN.MAP" })
            {
                byte[] data = vfs.ReadMapForEdit(name);
                if (data == null) continue;
                FalloutMap original = FalloutMapIO.ReadBytes(data, db.SubtypeOf);
                foreach (string kind in blend.Streets.Kinds())
                    foreach ((int from, int to) in new[] { (Sq(30, 50), Sq(75, 50)), (Sq(52, 25), Sq(52, 80)), (Sq(35, 62), Sq(60, 62)) })
                    {
                        FalloutMap map = original.Clone();
                        blend.Streets.Draw(map, 0, kind, from, to, new Random(streets++));
                        var near = new HashSet<int>(blend.Streets.Squares(kind, from, to));
                        far += Enumerable.Range(0, 10000).Count(s => map.Tiles[0][s] != original.Tiles[0][s] && !near.Any(n => Math.Abs(n % 100 - s % 100) <= 8 && Math.Abs(n / 100 - s / 100) <= 8));
                        before += blend.Roads.BrokenCorners(original.Tiles[0]).Count;
                        after += blend.Roads.BrokenCorners(map.Tiles[0]).Count;
                        if (kind == blend.Streets.Kinds()[0] && from == Sq(30, 50)) { SaveBuildingShot(map, art, "street_on_" + Path.GetFileNameWithoutExtension(name), 100, 100, 0.5f, false); }
                    }
            }
            Check(streets >= 90 && after <= before && far == 0, "Streets: " + streets + " streets drawn on towns of the game leave no more broken corners than there were (" + before + " to " + after + ") and change nothing far from them (" + far + ")");
        }

        private static void TestRoadStrokes(GameArt art, TileBlend blend)
        {
            int broken = 0, strokes = 0;
            for (int seed = 0; seed < 24; seed++)
            {
                var random = new Random(seed);
                FalloutMap map = SandMap(blend);
                List<string> kinds = blend.BrushKinds();
                for (int i = 0; i < 8; i++)
                {
                    // A stroke that wanders, as with the mouse: each step paints and blends by itself.
                    string kind = i < 5 ? kinds[seed % 4] : kinds[random.Next(kinds.Count)];
                    int x = random.Next(20, 80), y = random.Next(20, 80), size = random.Next(0, 3), dx = random.Next(-1, 2), dy = random.Next(-1, 2);
                    for (int step = 0; step < 18; step++)
                    {
                        blend.Paint(map, 0, Enumerable.Range(0, (2 * size + 1) * (2 * size + 1)).Select(q => (x: x - size + q % (2 * size + 1), y: y - size + q / (2 * size + 1))).Where(q => q.x >= 0 && q.y >= 0 && q.x < 100 && q.y < 100).Select(q => Sq(q.x, q.y)), kind, random);
                        if (random.Next(5) == 0) { dx = random.Next(-1, 2); dy = random.Next(-1, 2); }
                        x = Math.Max(0, Math.Min(99, x + dx)); y = Math.Max(0, Math.Min(99, y + dy));
                        strokes++;
                    }
                }
                broken += blend.Roads.BrokenCorners(map.Tiles[0]).Count;
                if (seed < 4) SaveBuildingShot(map, art, "road_strokes_" + seed, 100, 100, 0.45f, false);
            }
            Check(broken == 0, "Road brush: " + strokes + " wandering strokes of all kinds, over each other too, leave " + broken + " broken corners");
            FalloutMap erased = SandMap(blend);
            blend.Streets.Draw(erased, 0, blend.Streets.Kinds()[0], Sq(40, 50), Sq(60, 50), new Random(1));
            blend.Paint(erased, 0, Enumerable.Range(0, 900).Select(i => Sq(35 + i % 30, 35 + i / 30)), "Rough ground", new Random(1));
            Check(Enumerable.Range(0, 10000).All(s => { string c = blend.Roads.CornersOf(FloorAt(erased.Tiles[0], s)); return c != null && RoadTiles.AllGround(c); }), "Road brush: rough ground over a street takes it away, curbs and edges too");
        }

        private static void TestRoadsInEditor(ProtoDatabase db, GameArt art, TileBlend blend)
        {
            FalloutMap map = SandMap(blend);
            using (var hand = new EditorHand(map, db, art))
            {
                hand.Set("tileBlend", blend);
                uint[] start = (uint[])hand.Map.Tiles[0].Clone();
                var history = hand.Get<MapHistory>("history");
                int steps = history.UndoCount;
                hand.Call("StartMapStep");
                hand.Call("DrawStreet", Sq(35, 50), Sq(60, 50));
                hand.Call("CommitPendingEdit");
                bool drawn = !hand.Map.Tiles[0].SequenceEqual(start), one = history.UndoCount == steps + 1;
                string said = hand.Status;
                hand.Undo();
                Check(drawn && one && hand.Map.Tiles[0].SequenceEqual(start), "A street is one Undo step: " + said);
            }
        }
    }
}
