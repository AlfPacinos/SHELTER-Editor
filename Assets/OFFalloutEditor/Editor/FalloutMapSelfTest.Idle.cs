using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Critters that play their standing animation on the map.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static string IdleShotDir { get { return Path.Combine(Path.GetTempPath(), "of_idle"); } }

        private static void TestIdle(string root)
        {
            TestIdleRules();
            if (!Directory.Exists(root)) { Lines.Add("SKIP Idle animation with game data: no game folder at " + root); return; }
            using (var vfs = GameFileSystem.Open(root))
            {
                var db = ProtoDatabase.Load(vfs);
                var art = new GameArt(vfs);
                FalloutMap map = FalloutMapIO.ReadBytes(vfs.ReadMapForEdit("DENBUS1.MAP"), db.SubtypeOf);
                art.Preload(map);
                byte[] before = FalloutMapIO.WriteBytes(map, db.SubtypeOf);
                TestIdlePictures(map, art);
                TestIdlePace(map, art);
                Check(before.SequenceEqual(FalloutMapIO.WriteBytes(map, db.SubtypeOf)), "Idle: the map file is the same after critters moved");
                TestIdlePlacing(db, art);
                TestIdleInEditor(vfs, db, art);
                TestIdleSpeed(map, art);
            }
        }

        private static void TestIdleRules()
        {
            MapObject Critter(int fid = 0x01000005, int flags = 0, int results = 0, int hp = 30)
            {
                return new MapObject { Pid = 0x01000001, Fid = fid, Flags = flags, Data = new[] { 0, 0, 0, 0, results, 0, 0, 0, hp, 0, 0 } };
            }
            bool stands = IdleCritters.Stands(Critter()) && IdleCritters.Stands(Critter(0x01004005));
            bool others = IdleCritters.Stands(Critter(0x01300005)) || IdleCritters.Stands(Critter(flags: 1)) || IdleCritters.Stands(Critter(results: 0x80)) || IdleCritters.Stands(Critter(hp: 0))
                || IdleCritters.Stands(new MapObject { Pid = 0x03000001, Fid = 0x03000001, Data = new int[0] });
            Check(stands && !others, "Idle: standing critters play, with a weapon too; lying, hidden and dead ones and walls do not");
            Check(new[] { "Show:Idle", "Show idle animation" }.All(k => UiTips.Text.ContainsKey(k)), "Idle: both switches have a tooltip");
        }

        private static MapCanvasView IdleCanvas(GameArt art, float zoom, Vector2 pan, int seed)
        {
            var canvas = new MapCanvasView { Art = art, Zoom = zoom, Pan = pan };
            typeof(MapCanvasView).GetField("fitPending", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(canvas, false);
            typeof(IdleCritters).GetField("random", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(canvas.Idle, new System.Random(seed));
            return canvas;
        }

        private static Vector2 IdlePan(int tile, float zoom)
        {
            MapScenePainter.HexCenter(tile, out float x, out float y);
            return new Vector2(-(x - MapScenePainter.WorldCenterX) * zoom, -(y - 40f - MapScenePainter.WorldCenterY) * zoom);
        }

        /// <summary>What the user sees: the map texture with the pictures of the moving critters over it.</summary>
        private static Color32[] IdleScreen(MapCanvasView canvas)
        {
            Color32[] px = canvas.Texture.GetPixels32();
            int w = canvas.Texture.width, h = canvas.Texture.height;
            foreach (IdleCritters.Actor a in canvas.Idle.Actors.Where(a => a.Playing && a.Patch != null))
            {
                Color32[] patch = a.Patch.GetPixels32();
                for (int y = 0; y < a.Box.height; y++)
                    for (int x = 0; x < a.Box.width; x++)
                        if (patch[y * a.Box.width + x].a != 0) px[(h - a.Box.yMax + y) * w + a.Box.x + x] = patch[y * a.Box.width + x];
            }
            return px;
        }

        /// <summary>The same moment drawn the slow way: a copy of the map with the frame and the summed moves in its objects.</summary>
        private static Color32[] IdleTruth(FalloutMap map, GameArt art, MapCanvasView canvas, Rect rect, MapObject selected)
        {
            FalloutMap copy = map.Clone();
            foreach (IdleCritters.Actor a in canvas.Idle.Actors.Where(a => a.Playing))
            {
                MapObject o = copy.Objects[0][map.Objects[0].IndexOf(a.Object)];
                FrmFrame[] frames = art.GetObjectAnimation(o.Fid).Dirs[o.Rotation];
                o.Frame = a.Frame;
                o.X += frames.Take(a.Frame).Sum(f => f.OffsetX);
                o.Y += frames.Take(a.Frame).Sum(f => f.OffsetY);
            }
            var still = IdleCanvas(art, canvas.Zoom, canvas.Pan, 1);
            still.ShowRoofs = canvas.ShowRoofs; still.ShowGrid = canvas.ShowGrid; still.ShowHexGrid = canvas.ShowHexGrid; still.ShowHex = canvas.ShowHex; still.GridOpacity = canvas.GridOpacity; still.HexGridOpacity = canvas.HexGridOpacity;
            still.Redraw(rect, copy, 0, -1, selected == null ? null : copy.Objects[0][map.Objects[0].IndexOf(selected)], true);
            Color32[] px = still.Texture.GetPixels32();
            still.Dispose();
            return px;
        }

        private static int IdleWrong(Color32[] a, Color32[] b, int allowed)
        {
            int wrong = 0;
            for (int i = 0; i < a.Length; i++)
                if (Math.Abs(a[i].r - b[i].r) > allowed || Math.Abs(a[i].g - b[i].g) > allowed || Math.Abs(a[i].b - b[i].b) > allowed) wrong++;
            return wrong;
        }

        private static void TestIdlePictures(FalloutMap map, GameArt art)
        {
            var rect = new Rect(0f, 0f, 1100f, 800f);
            // The critter with the most others round it, so that some of them overlap.
            var critters = map.Objects[0].Where(IdleCritters.Stands).ToList();
            MapObject middle = critters.OrderByDescending(c => critters.Count(o => Near(c.Tile, o.Tile, 8))).First();
            foreach (var view in new[] { (zoom: 1f, roofs: false, marks: false), (zoom: 1f, roofs: true, marks: true), (zoom: 0.64f, roofs: false, marks: true), (zoom: 2.2f, roofs: false, marks: false) })
            {
                MapCanvasView canvas = IdleCanvas(art, view.zoom, IdlePan(middle.Tile, view.zoom) + new Vector2(0.37f, 0.61f), 5);
                canvas.ShowRoofs = view.roofs;
                canvas.ShowGrid = canvas.ShowHex = canvas.ShowHexGrid = view.marks;
                if (view.marks) { canvas.GridOpacity = 0.4f; canvas.HexGridOpacity = 0.4f; }
                MapObject selected = view.marks ? middle : null;
                canvas.Redraw(rect, map, 0, -1, selected, true);
                Color32[] rest = IdleScreen(canvas);
                canvas.StepIdle(0, false);
                int wrong = 0, moments = 0, most = 0, moving = 0, overlaps = 0;
                for (double now = 0.35; now < 9.0; now += 0.05)
                {
                    if (moments == 0 && now < 0.5) canvas.Idle.PlayNow(middle);
                    canvas.StepIdle(now, false);
                    int playing = canvas.Idle.Actors.Count(a => a.Playing);
                    most = Math.Max(most, playing);
                    if (playing < 1 || (int)(now * 20) % 13 != 0) continue;
                    moments++;
                    var boxes = canvas.Idle.Actors.Where(a => a.Playing).Select(a => a.Box).ToList();
                    overlaps += boxes.Count(b => boxes.Any(o => !o.Equals(b) && o.Overlaps(b)));
                    Color32[] seen = IdleScreen(canvas);
                    moving += IdleWrong(seen, rest, 0) > 0 ? 1 : 0;
                    wrong += IdleWrong(seen, IdleTruth(map, art, canvas, rect, selected), view.marks ? 2 : 0);
                }
                canvas.StepIdle(9.0, true);
                bool back = IdleWrong(IdleScreen(canvas), rest, 0) == 0 && canvas.Idle.Poses.Count == 0;
                Check(wrong == 0 && moments >= 8 && moving >= moments - 1 && back, "Idle: DENBUS1 at " + Mathf.RoundToInt(view.zoom * 100f) + "%" + (view.roofs ? " with roofs" : "") + (view.marks ? " with grids and a selected critter" : "")
                    + ": moving critters look as if the whole map was drawn again (" + wrong + " wrong pixels in " + moments + " moments, up to " + most + " at once, " + overlaps + " overlaps), and dragging puts them at rest");
                canvas.Dispose();
            }
        }

        private static bool Near(int a, int b, int hexes) { return Math.Abs(a % 200 - b % 200) <= hexes && Math.Abs(a / 200 - b / 200) <= hexes; }

        private static void TestIdlePace(FalloutMap map, GameArt art)
        {
            MapCanvasView canvas = IdleCanvas(art, 0.5f, IdlePan(map.EnteringTile, 0.5f), 9);
            canvas.Redraw(new Rect(0f, 0f, 1920f, 1080f), map, 0, -1, null, true);
            canvas.StepIdle(0, false);
            var starts = new Dictionary<IdleCritters.Actor, List<double>>();
            var was = new HashSet<IdleCritters.Actor>();
            for (double now = 0.35; now < 30.0; now += 0.02)
            {
                canvas.StepIdle(now, false);
                foreach (IdleCritters.Actor a in canvas.Idle.Actors)
                {
                    if (!a.Playing) { was.Remove(a); continue; }
                    if (!was.Add(a)) continue;
                    if (!starts.TryGetValue(a, out List<double> list)) starts[a] = list = new List<double>();
                    list.Add(now);
                }
            }
            var gaps = starts.Values.SelectMany(l => l.Zip(l.Skip(1), (a, b) => b - a)).ToList();
            float longest = canvas.Idle.Actors.Select(a => art.GetObjectAnimation(a.Object.Fid)).Where(a => a != null).Max(a => a.Count * (1000 / a.Fps) / 1000f);
            Check(starts.Count > 10 && starts.Values.All(l => l.Count >= 4) && gaps.Min() >= IdleCritters.MinGap - 0.03 && gaps.Max() <= Math.Max(IdleCritters.MaxGap, longest + IdleCritters.MinRest) + 0.1,
                "Idle: " + starts.Count + " of " + canvas.Idle.Actors.Count + " critters in view play (the others are covered or have one frame), each again after " + gaps.Min().ToString("0.0") + " to " + gaps.Max().ToString("0.0") + " seconds");

            canvas.ShowRoofs = false;
            canvas.Redraw(new Rect(0f, 0f, 1920f, 1080f), map, 0, -1, null, true);
            var open = new HashSet<IdleCritters.Actor>();
            for (double now = 30.0; now < 36.5; now += 0.05) { canvas.StepIdle(now, false); open.UnionWith(canvas.Idle.Actors.Where(a => a.Playing)); }
            int able = canvas.Idle.Actors.Count(a => art.GetObjectAnimation(a.Object.Fid).Count > 1);
            Check(open.Count > starts.Count && open.Count >= able * 9 / 10, "Idle: critters under a roof wait until roofs are hidden (" + starts.Count + " play, then " + open.Count + " of " + able + ")");

            canvas.ZoomAt(new Rect(0f, 0f, 1920f, 1080f), new Vector2(960f, 540f), 0.6f);
            canvas.Redraw(new Rect(0f, 0f, 1920f, 1080f), map, 0, -1, null, true);
            canvas.StepIdle(37.0, false);
            int held = canvas.Idle.Poses.Count;
            canvas.ShowIdle = false;
            for (double now = 37.1; now < 47.0; now += 0.1) { canvas.StepIdle(now, false); held += canvas.Idle.Poses.Count; }
            canvas.ShowIdle = true;
            canvas.Zoom = 0.29f;
            canvas.Redraw(new Rect(0f, 0f, 1920f, 1080f), map, 0, -1, null, true);
            for (double now = 47.1; now < 57.0; now += 0.1) { canvas.StepIdle(now, false); held += canvas.Idle.Poses.Count; }
            Check(held == 0, "Idle: nothing moves right after a zoom, with the switch off, or under 30%");
            canvas.Dispose();
        }

        /// <summary>Behind a wall, beside it and in the open: placed critters play at once, and return to the frame of the map file.</summary>
        private static void TestIdlePlacing(ProtoDatabase db, GameArt art)
        {
            var map = FalloutMap.CreateNew("IDLE.MAP", FalloutGame.Fallout2);
            for (int i = 0; i < MapConstants.SquareCount; i++) map.SetTileArtId(0, i, false, 200, 0, false);
            map.EnteringElevation = 1;
            ProtoInfo wall = db.Catalog.First(p => PidUtil.TypeOf(p.Pid) == (int)ObjectType.Wall && (MapObjectFactory.CreateFromProto(map, p, 1, 0, 0, true).Flags & 0x08) == 0 && art.GetObjectFrame(p.Fid, 0, 0) is FrmFrame f && f.Width > 40 && f.Height > 80 && f.Height < 120 && f.Pixels.Count(b => b != 0) > f.Width * f.Height / 2);
            // The critter that sways the most, so that a mistake in the moves shows.
            ProtoInfo proto = db.Catalog.Where(p => PidUtil.TypeOf(p.Pid) == (int)ObjectType.Critter && (p.Fid >> 16 & 0xFF) == 0).OrderByDescending(p => IdleSway(art, p.Fid)).First();
            const int tile = 100 * 200 + 100;
            map.Objects[0].Add(MapObjectFactory.CreateFromProto(map, wall, tile + 401, 0, 0, true));
            var critters = new[] { tile, tile + 396, tile - 13 }.Select(t => MapObjectFactory.CreateFromProto(map, proto, t, 0, 2, true)).ToList();
            critters[2].Frame = 3;
            MapCanvasView canvas = IdleCanvas(art, 1.5f, IdlePan(tile - 6, 1.5f), 3);
            var rect = new Rect(0f, 0f, 700f, 330f);
            canvas.Redraw(rect, map, 0, -1, null, true);
            canvas.StepIdle(0, false);
            canvas.StepIdle(0.4, false);
            int late = 0;
            double now = 0.4;
            Color32[] rest = null;
            var sheet = new List<Color32[]>();
            foreach (MapObject c in critters)
            {
                map.Objects[0].Add(c);
                canvas.Idle.PlayNow(c);
                canvas.Redraw(rect, map, 0, -1, c, true);
                rest = canvas.Texture.GetPixels32();
                canvas.StepIdle(now += 0.01, false);
                if (!canvas.Idle.Actors.Any(a => a.Object == c && a.Playing && a.Frame == 1)) late++;
            }
            sheet.Add(rest);
            int ms = 1000 / art.GetObjectAnimation(proto.Fid).Fps, count = art.GetObjectAnimation(proto.Fid).Count, wrong = 0, outline = 0;
            double begin = now;
            for (int i = 1; i <= count; i++)
            {
                canvas.StepIdle(now = begin + (i - 0.5) * ms / 1000.0, false);
                Color32[] seen = IdleScreen(canvas);
                if (i < count) sheet.Add(seen);
                wrong += IdleWrong(seen, IdleTruth(map, art, canvas, rect, critters[2]), 2);
                for (int p = 0; p < seen.Length; p++) if (Yellow(rest[p]) && !Yellow(seen[p])) outline++;
            }
            Check(late == 0, "Idle: a critter plays at once when it is placed (" + late + " late)");
            Check(rest.Any(Yellow) && outline == 0 && wrong == 0, "Idle: a critter behind a wall, one beside it and one in the open are right in all " + count + " frames, and the yellow outline stays on top (" + wrong + " wrong pixels, " + outline + " outline pixels lost)");
            canvas.StepIdle(begin + (count + 0.2) * ms / 1000.0, false);
            Check(canvas.Idle.Poses.Count == 0 && IdleWrong(IdleScreen(canvas), rest, 0) == 0 && critters[2].Frame == 3, "Idle: after the last frame each critter shows the frame of the map file again");
            // The wall must hide a part of the first critter and not all of it, or this test shows nothing.
            canvas.ShowWalls = false;
            canvas.Redraw(rect, map, 0, -1, critters[2], true);
            IdleCritters.Actor first = canvas.Idle.Actors.First(a => a.Object == critters[0]);
            var noWall = canvas.Texture.GetPixels32();
            int hidden = Enumerable.Range(0, rest.Length).Count(p => first.Box.Contains(new Vector2Int(p % 700, 329 - p / 700)) && IdleWrong(new[] { noWall[p] }, new[] { rest[p] }, 0) > 0);
            Check(hidden > 300 && hidden < first.Box.width * first.Box.height, "Idle: the wall of this test stands in front of the first critter (" + hidden + " pixels)");
            canvas.Dispose();
            SaveIdleSheet(sheet, (int)rect.width, (int)rect.height);
        }

        private static bool Yellow(Color32 c) { return c.r == 255 && c.g == 235 && c.b == 120; }

        private static int IdleSway(GameArt art, int fid)
        {
            FrmAnimation a = art.GetObjectAnimation(fid);
            if (a == null || a.Count < 8 || a.Count > 14) return -1;
            int x = 0, most = 0;
            foreach (FrmFrame f in a.Dirs[2].Skip(1)) { x += f.OffsetX; most = Math.Max(most, Math.Abs(x)); }
            return most;
        }

        private static void SaveIdleSheet(List<Color32[]> pictures, int w, int h)
        {
            Directory.CreateDirectory(IdleShotDir);
            const int columns = 2;
            pictures = pictures.Where((p, i) => i % 2 == 0).Take(6).ToList();
            int rows = (pictures.Count + columns - 1) / columns;
            var tex = new Texture2D(w * columns, h * rows, TextureFormat.RGBA32, false);
            for (int i = 0; i < pictures.Count; i++) tex.SetPixels32(i % columns * w, (rows - 1 - i / columns) * h, w, h, pictures[i]);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(IdleShotDir, "sheet.png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        private static void TestIdleSpeed(FalloutMap map, GameArt art)
        {
            var rect = new Rect(0f, 0f, 1920f, 1080f);
            MapCanvasView canvas = IdleCanvas(art, 1f, IdlePan(map.Objects[0].First(IdleCritters.Stands).Tile, 1f), 4);
            canvas.Redraw(rect, map, 0, -1, null, true);
            var clock = Stopwatch.StartNew();
            for (int i = 0; i < 5; i++) canvas.Redraw(rect, map, 0, -1, null, true);
            double redraw = clock.Elapsed.TotalMilliseconds / 5;
            canvas.StepIdle(0, false);
            for (double now = 0.35; now < 6.0; now += 0.05) canvas.StepIdle(now, false);
            int steps = canvas.IdleSteps, refreshes = 0;
            double worst = 0;
            clock.Restart();
            for (double now = 6.0; now < 16.0; now += 1.0 / 60) { double t = clock.Elapsed.TotalMilliseconds; canvas.StepIdle(now, false); worst = Math.Max(worst, clock.Elapsed.TotalMilliseconds - t); refreshes++; }
            double total = clock.Elapsed.TotalMilliseconds, step = total / Math.Max(1, canvas.IdleSteps - steps);
            Check(canvas.IdleSteps > steps && step < redraw / 10, "Idle: at 1920 x 1080 a full redraw of DENBUS1 takes " + redraw.ToString("0.0") + " ms and one step of a critter " + step.ToString("0.00") + " ms ("
                + canvas.Idle.Actors.Count + " critters in view, " + (canvas.IdleSteps - steps) / 10 + " steps a second, " + (total / refreshes).ToString("0.00") + " ms per screen refresh, " + worst.ToString("0.0") + " at worst)");
            canvas.Dispose();
        }
    }
}
