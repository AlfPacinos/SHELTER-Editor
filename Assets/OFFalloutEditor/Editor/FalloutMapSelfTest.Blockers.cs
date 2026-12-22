using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Self tests for the blockers of wide scenery and containers: the shapes, and what the original maps say about them.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestBlockers(string root)
        {
            TestBlockerGuess();
            if (!File.Exists(Path.Combine(root, "master.dat"))) { Lines.Add("SKIP blockers of scenery: no game folder at " + root); return; }
            using (var vfs = BlockerLearn.OpenOriginal(root))
            {
                var db = ProtoDatabase.Load(vfs);
                var art = new GameArt(vfs);
                List<FalloutMap> maps = BlockerLearn.ReadMaps(vfs, db);
                TestBlockerTable(maps, db, art);
                TestBlockerFill(maps, db, art);
                TestBlockerEditing(db, art);
                TestBlockerMouse(db, art);
                TestWallGaps(db, art);
                TestWallGapCare(db, art);
                TestBlockerRules(db, art);
                TestBlockerHelpers(vfs, db, art);
            }
            TestBlockersFallout1(Environment.GetEnvironmentVariable("OF_FALLOUT1_GAME") ?? "C:/Program Files (x86)/Steam/steamapps/common/Fallout");
        }

        /// <summary>A picture whose bottom edge at x is at the given row; everything above it is solid.</summary>
        private static FrmFrame Slab(int width, int height, Func<int, int> bottom)
        {
            var f = new FrmFrame { Width = width, Height = height, Pixels = new byte[width * height] };
            for (int x = 0; x < width; x++) for (int y = 0; y <= Math.Min(height - 1, bottom(x)); y++) f.Pixels[y * width + x] = 5;
            return f;
        }

        private static void TestBlockerGuess()
        {
            var random = new System.Random(3);
            int wrong = 0;
            for (int i = 0; i < 300; i++)
            {
                int tile = random.Next(MapConstants.HexCount);
                MapScenePainter.HexCenter(tile, out float cx, out float cy);
                for (int k = 0; k < 20; k++)
                {
                    int x = random.Next(-9, 10), y = random.Next(-9, 10);
                    if (((x + y) & 1) != 0) continue;
                    int step = HexLattice.Step(tile, new Vector2Int(x * 16, y * 12)), near = HexMath.WorldToHex(cx + x * 16, cy + y * 12, out float d);
                    if (step != (near >= 0 && d < 1f ? near : -1)) wrong++;
                }
            }
            Check(wrong == 0, "Hex steps far from a hex land on the hex drawn there (" + wrong + " wrong)");
            List<Vector2Int> wide = SolidShapes.Guess(Slab(130, 60, x => 59 - Math.Abs(x - 65) * 3 / 8));
            List<Vector2Int> tree = SolidShapes.Guess(Slab(120, 100, x => Math.Abs(x - 60) < 5 ? 99 : 50));
            Check(wide.Count >= 3 && wide.Count <= 14 && wide.Any(o => HexLattice.Offsets.Take(6).Contains(o)) && tree.Count == 0,
                "Blockers judged from the picture: " + wide.Count + " joined ones for a wide thing, none under the crown of a tree (" + tree.Count + ")");
            Check(SolidShapes.StaysOpen(false, "Archway") && SolidShapes.StaysOpen(false, "Forcefield") && !SolidShapes.StaysOpen(false, "Water Tank") && !SolidShapes.StaysOpen(false, "Table"), "Things to walk under and force fields get no guessed blockers");
        }

        private static void TestBlockerTable(List<FalloutMap> maps, ProtoDatabase db, GameArt art)
        {
            BlockerLearn all = new BlockerLearn(), half = new BlockerLearn(), other = new BlockerLearn();
            for (int i = 0; i < maps.Count; i++) { all.Add(maps[i], db, art); (i % 2 == 0 ? half : other).Add(maps[i], db, art); }
            string now = string.Join("|", all.Shapes().OrderBy(s => s.Key, StringComparer.Ordinal).Select(s => SolidShapes.Format(s.Key, s.Value)));
            string shipped = string.Join("|", SolidShapes.Learned.OrderBy(s => s.Key, StringComparer.Ordinal).Select(s => SolidShapes.Format(s.Key, s.Value.Offsets)));
            Check(maps.Count >= 150 && now == shipped && all.OpenNames().SequenceEqual(SolidShapes.OpenNames.OrderBy(n => n, StringComparer.Ordinal)), "The shipped blocker shapes are what the " + maps.Count + " original maps say (" + SolidShapes.Learned.Count + " pictures, " + SolidShapes.Learned.Count(s => s.Value.Offsets.Count > 0) + " with blockers)");
            Dictionary<string, List<Vector2Int>> shapes = half.Shapes();
            BlockerLearn.Result table = BlockerLearn.Score(other, s => shapes.TryGetValue(s.Key, out List<Vector2Int> x) ? x : null), whole = BlockerLearn.Score(other, half.AsEditor());
            Check(table.Precision >= 0.70 && table.Recall >= 0.85 && whole.Precision >= 0.65 && whole.Recall >= 0.80, "Blocker shapes learned from half of the maps fit the other half: table " + table + "; with the rest judged from the picture " + whole);
            bool Has(string art1, params (int x, int y)[] offs) { return SolidShapes.Learned.TryGetValue(art1, out SolidShapes.Shape s) && offs.All(o => s.Offsets.Contains(new Vector2Int(o.x, o.y))) && (offs.Length > 0 || s.Offsets.Count == 0); }
            Check(Has("ltable1", (-32, 0), (16, -12), (-48, 12), (48, -12)) && Has("tree7") && Has("tree9") && Has("strlit2") && Has("+bokcas5", (0, 0)) && Has("+safe"), "Tables and bookcases have their blockers; trees, street lights and wall safes have none");
        }

        /// <summary>Of the places people must get to, the pairs that could reach each other before and cannot now. Counted by walking, not with the guard's own code.</summary>
        private static int CutPairs(FalloutMap before, FalloutMap after, int e, ProtoDatabase db)
        {
            var was = new BlockerGround(before, e, db);
            HashSet<int> now = new BlockerGround(after, e, db).Blocked;
            var left = new HashSet<int>(was.Targets.Concat(was.Containers));
            int cut = 0;
            while (left.Count > 0)
            {
                int first = left.First();
                left.Remove(first);
                int from = was.Blocked.Contains(first) ? HexLattice.Ring1(first).Where(h => !was.Blocked.Contains(h)).DefaultIfEmpty(-1).First() : first;
                if (from < 0) continue;
                HashSet<int> area = CaveCheck.Walk(from, was.Blocked);
                List<int> group = left.Where(t => area.Contains(t) || HexLattice.Ring1(t).Any(area.Contains)).ToList();
                group.Add(first);
                left.ExceptWith(group);
                // The best place to start from now: the one that still reaches the most.
                int best = 0;
                var tried = new HashSet<int>();
                foreach (int start in group.SelectMany(t => HexLattice.Ring1(t).Append(t)).Where(h => area.Contains(h) && !now.Contains(h)))
                {
                    if (tried.Contains(start)) continue;
                    HashSet<int> walk = CaveCheck.Walk(start, now);
                    tried.UnionWith(walk);
                    best = Math.Max(best, group.Count(t => walk.Contains(t) || HexLattice.Ring1(t).Any(walk.Contains)));
                }
                cut += group.Count - best;
            }
            return cut;
        }

        private static void TestBlockerFill(List<FalloutMap> maps, ProtoDatabase db, GameArt art)
        {
            string[] tight = { "MODINN.MAP", "VCTYVLT.MAP", "NEWRGO.MAP", "KLAMALL.MAP", "GECKPWPL.MAP", "DENRES1.MAP", "NEWR3.MAP" };
            int levels = 0, added = 0, open = 0, cut = 0, cutWithoutGuard = 0, again = 0, changed = 0, bad = 0;
            foreach (FalloutMap map in maps.Where((m, i) => tight.Contains(m.Name) || i % 12 == 0))
                foreach (int e in map.PresentElevations())
                {
                    levels++;
                    int count = map.Objects[e].Count;
                    FalloutMap with = map.Clone(), without = map.Clone();
                    SceneryFill fill = SceneryFill.Plan(with, e, db, art);
                    int put = fill.Apply(with, db);
                    added += put; open += fill.LeftOpen.Count;
                    SceneryFill.Plan(without, e, db, art, false).Apply(without, db);
                    cut += CutPairs(map, with, e, db);
                    cutWithoutGuard += CutPairs(map, without, e, db);
                    again += SceneryFill.Plan(with, e, db, art).Count;
                    if (map.Objects[e].Count != count || with.Objects[e].Count != count + put) changed++;
                    if (with.Objects[e].GroupBy(o => o.Id).Any(g => g.Count() > 1 && map.Objects[e].Count(o => o.Id == g.Key) != g.Count())) bad++;
                }
            Check(cut == 0 && added > 500 && again == 0 && changed == 0 && bad == 0, "Block all scenery cuts nothing off on " + levels + " original levels: " + added + " blockers, " + open + " objects left open, " + cut + " places lost; a second run adds " + again);
            Check(cutWithoutGuard > 0, "Without its guard it would cut off " + cutWithoutGuard + " places, so the check can fail");
        }

        private static void TestBlockersFallout1(string root)
        {
            if (!File.Exists(Path.Combine(root, "master.dat"))) { Lines.Add("SKIP blockers in Fallout 1: no game folder at " + root); return; }
            using (var vfs = GameFileSystem.Open(root))
            {
                var db = ProtoDatabase.Load(vfs);
                ProtoInfo see = SceneryBlockers.SeeThroughProto(db);
                var known = new[] { 0x02000043, 0x02000080, 0x02000158 }.Where(p => BuildingTemplate.IsBlocker(db, p)).Select(p => p.ToString("X8") + " " + db.ByPid[p].Name + " " + db.ByPid[p].Flags.ToString("X8"));
                Check(see != null && see.Name.ToLowerInvariant().Contains("block") && WallBlockers.FindBlockerProto(db) == see, "Fallout 1 has one blocker for scenery and walls (" + (see == null ? "none" : see.Name) + "; known: " + string.Join(", ", known) + ")");
            }
        }
    }
}
