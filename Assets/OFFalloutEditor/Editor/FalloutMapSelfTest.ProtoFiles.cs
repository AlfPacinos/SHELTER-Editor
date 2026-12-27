using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace OFFalloutEditor
{
    /// <summary>Self tests for saving and copying prototypes, in a small game folder whose original files come from a mod folder.</summary>
    public static partial class FalloutMapSelfTest
    {
        private const string ProtoItems = "proto/items/items.lst", ProtoTexts = "text/english/game/pro_item.msg";

        private static void TestProtoFiles(GameFileSystem vfs, GameArt art)
        {
            string root = Path.Combine(Path.GetTempPath(), "of_miniprotos");
            DeleteGameFolder(root);
            void Copy(string file, byte[] data = null)
            {
                string to = Path.Combine(root, "mods", "base", file.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(to));
                if ((data ?? (data = vfs.ReadFile(file))) != null) File.WriteAllBytes(to, data);
            }
            Directory.CreateDirectory(Path.Combine(root, "data"));
            Directory.CreateDirectory(Path.Combine(root, "mods"));
            File.WriteAllText(Path.Combine(root, "mods", "mods_order.txt"), "base\r\n");
            foreach (string f in new[] { "color.pal", ProtoTexts, "text/english/game/pro_scen.msg", "text/english/game/proto.msg", "text/english/game/perk.msg", "text/english/game/stat.msg", "scripts/scripts.lst", "proto/scenery/scenery.lst",
                "art/items/items.lst", "art/inven/inven.lst", "art/scenery/scenery.lst", "art/critters/critters.lst", "art/tiles/tiles.lst", "art/walls/walls.lst", "art/misc/misc.lst" }) Copy(f);
            // Twelve items; the last line has no line end, line 11 uses the file of line 8, and line 12 borrows the texts of line 1.
            string[] lines = ProtoDatabase.SplitLines(vfs.ReadFile(ProtoItems)).Take(12).Select(l => l.Trim().Split(' ')[0]).ToArray();
            foreach (string l in lines) Copy("proto/items/" + l);
            byte[] borrowed = vfs.ReadFile("proto/items/" + lines[11]);
            FrmPicture.Be(borrowed, 4, 100, 4);
            Copy("proto/items/" + lines[11], borrowed);
            lines[10] = lines[7];
            Copy(ProtoItems, System.Text.Encoding.ASCII.GetBytes(string.Join("\r\n", lines)));
            foreach (int line in new[] { 1, 344 })
            {
                string thing = ProtoDatabase.SplitLines(vfs.ReadFile("proto/scenery/scenery.lst"))[line - 1].Trim().Split(' ')[0];
                Copy("proto/scenery/" + thing);
                Copy(art.ResolveObjectArt(ProtoRecord.Read(2, vfs.ReadFile("proto/scenery/" + thing), false).Word(8)));
            }
            Copy("art/scenery/" + art.ListOf(2)[TestSceneryArt]);
            Copy("data/party.txt", System.Text.Encoding.ASCII.GetBytes("[Party Member 0]\r\nparty_member_pid=5\r\n"));
            foreach (int fid in lines.SelectMany(l => { ProtoRecord r = ProtoRecord.Read(0, vfs.ReadFile("proto/items/" + l), false); return new[] { r.Word(8),
                r.Word(0x34) }; }).Where(f => f != -1).Distinct()) Copy(art.ResolveObjectArt(fid));
            try
            {
                using (GameFileSystem game = GameFileSystem.Open(root))
                {
                    var own = new GameArt(game);
                    TestProtoSave(game, own);
                    TestProtoCopies(game, own);
                    TestProtoRefusals(game, own);
                    TestSceneryCopy(game, own);
                    TestProtoScreen(game, own);
                }
            }
            finally { DeleteGameFolder(root); }
        }

        private static ProtoInfo ProtoOf(GameFileSystem game, int pid, out ProtoDatabase db) { db = ProtoDatabase.Load(game); return db.TryGet(pid,
            out ProtoInfo p) ? p : null; }

        private static void TestProtoSave(GameFileSystem game, GameArt art)
        {
            ProtoInfo gun = ProtoOf(game, 8, out ProtoDatabase db);
            ProtoRecord saved = ProtoWriter.Load(game, gun), now = saved.Clone();
            Check(ProtoWriter.Files(game, db, gun, now, saved).Count == 0 && ProtoWriter.SameFile(db, gun).Single().Pid == 11 && ProtoCheck.Notes(db,
                gun, now, saved, false).Any(n => n.Contains("no. 11")), "Editing a prototype: the other number with the same file is named");
            now.Set("Damage, most", 40);
            now.Set("Two hands", 1);
            byte[] texts = game.ReadFile(ProtoTexts), list = game.ReadFile(ProtoItems);
            List<string> files = ProtoWriter.Save(game, db, art, gun, now, saved);
            byte[] raw = game.ReadFile(ProtoWriter.FileOf(gun));
            int changed = Enumerable.Range(0, raw.Length).Count(i => raw[i] != saved.Raw[i]);
            string path = GameList.PathOf(game, ProtoWriter.FileOf(gun));
            Check(files.Count == 1 && changed == 2 && game.ReadFile(ProtoTexts).SequenceEqual(texts) && game.ReadFile(ProtoItems).SequenceEqual(list),
                "Editing a prototype changes only its own bytes, and no other file (" + changed + " bytes)");
            Check((File.GetAttributes(path) & FileAttributes.ReadOnly) != 0 && ProtoWriter.Original(game, gun).Same(saved), "A saved item is read-only, or the game deletes it, and its original can still be read");

            // Its name is its own: it changes in place, and every other text stays.
            ProtoRecord second = now.Clone();
            second.Name = "Test pistol";
            second.Description = "A longer text.";
            ProtoWriter.Save(game, db, art, gun, second, now);
            ProtoInfo again = ProtoOf(game, 8, out db);
            Dictionary<int, string> before = MsgFile.Read(texts), after = MsgFile.Read(game.ReadFile(ProtoTexts));
            Check(again.Name == "Test pistol" && again.MessageId == gun.MessageId && after.Count == before.Count && after.Count(t => before[t.Key] != t.Value) == 2, "A new name and description change two texts, and no other");

            // Line 12 borrows the texts of line 1: a new name must not rename line 1.
            ProtoInfo borrower = ProtoOf(game, 12, out db);
            db.TryGet(1, out ProtoInfo lender);
            string old = lender.Name;
            ProtoRecord b = ProtoWriter.Load(game, borrower), c = b.Clone();
            c.Name = "Split";
            ProtoWriter.Save(game, db, art, borrower, c, b);
            borrower = ProtoOf(game, 12, out db);
            db.TryGet(1, out lender);
            Check(lender.Name == old && borrower.Name == "Split" && borrower.MessageId == 1200 && borrower.Description == b.Description,
                "A new name splits a shared name, and the other keeps its own (" + lender.Name + ", " + borrower.Name + ")");

            // Its original pointed at the texts of line 1. Those have a new name by now, which must stay.
            ProtoRecord first = ProtoWriter.Load(game, lender), renamed = first.Clone();
            renamed.Name = "Lender";
            ProtoWriter.Save(game, db, art, lender, renamed, first);
            borrower = ProtoOf(game, 12, out db);
            ProtoRecord original = ProtoWriter.Original(game, borrower);
            ProtoWriter.Save(game, db, art, borrower, original.Clone(), ProtoWriter.Load(game, borrower));
            borrower = ProtoOf(game, 12, out db);
            db.TryGet(1, out lender);
            Check(lender.Name == "Lender" && borrower.Name == original.Name && borrower.Name == old, "Restore the original does not rename another item (" + lender.Name + ", " + borrower.Name + ")");
        }

        private static void TestProtoCopies(GameFileSystem game, GameArt art)
        {
            ProtoInfo gun = ProtoOf(game, 8, out ProtoDatabase db);
            ProtoRecord saved = ProtoWriter.Load(game, gun), copy = saved.Clone();
            copy.Name = "Copy one";
            copy.Description = "The first copy.";
            string list = System.Text.Encoding.ASCII.GetString(game.ReadFile(ProtoItems));
            int pid = ProtoWriter.Duplicate(game, db, art, gun, copy, saved);
            ProtoInfo made = ProtoOf(game, pid, out db);
            byte[] raw = game.ReadFile(ProtoWriter.FileOf(made));
            string now = System.Text.Encoding.ASCII.GetString(game.ReadFile(ProtoItems));
            Check(pid == 13 && made != null && made.Name == "Copy one" && made.Description == "The first copy." && made.MessageId == 1300 && ProtoField.Read(raw, 0,
                4) == 13 && raw.Skip(8).SequenceEqual(saved.Raw.Skip(8)), "Duplicate: a new number with the same values, a name and a description");
            Check(now == list + "\r\n" + made.FileName + "\r\n" && ProtoWriter.Load(game, db.Catalog.First(p => p.Pid == 8)).Same(saved), "Duplicate: the list only grows at its end, and the old one stays as it is");

            // Something else already uses the text numbers the next copy would get.
            ProtoInfo taker = db.Catalog.First(p => p.Pid == 3);
            byte[] t = game.ReadFile(ProtoWriter.FileOf(taker));
            FrmPicture.Be(t, 4, 1400, 4);
            GameList.Write(game, ProtoWriter.FileOf(taker), t, true, true);
            GameList.SetTexts(game, ProtoTexts, new Dictionary<int, string> { { 1400, "Taken" }, { 1401, "Taken too" } });
            gun = ProtoOf(game, 8, out db);
            copy.Name = "Copy two";
            int next = ProtoWriter.Duplicate(game, db, art, gun, copy, saved);
            made = ProtoOf(game, next, out db);
            Check(next == 14 && made.Name == "Copy two" && made.MessageId > 1401 && db.Catalog.First(p => p.Pid == 3).Name == "Taken", "Duplicate: texts in use by another one are not written over (" + made.MessageId + ")");

            // On a map, on the ground and carried.
            FalloutMap map = FalloutMap.CreateNew("PROTO.MAP", FalloutGame.Fallout2);
            MapObject ground = MapObjectFactory.CreateFromProto(map, made, 20100, 0);
            MapObject box = MapObjectFactory.CreateFromProto(map, made, 20104, 0);
            MapObjectFactory.AddInventoryItem(map, box, made, 3);
            foreach (MapObject o in new[] { ground, box }.Where(o => !map.Objects[0].Contains(o))) map.Objects[0].Add(o);
            FalloutMap back = FalloutMapIO.ReadBytes(FalloutMapIO.WriteBytes(map, db.SubtypeOf), db.SubtypeOf);
            Check(back.AllObjectsRecursive().Count(o => o.Pid == next) == 3 && back.Objects[0].Count(o => o.Fid == ground.Fid) == 2, "A map with the new item can be saved and read back");
        }

        private const int TestSceneryArt = 20;

        /// <summary>A piece of scenery with another picture, and the note about names the drawing tools look for.</summary>
        private static void TestSceneryCopy(GameFileSystem game, GameArt art)
        {
            ProtoInfo old = ProtoOf(game, 0x02000001, out ProtoDatabase db);
            ProtoRecord saved = ProtoWriter.Load(game, old), copy = saved.Clone();
            int lines = ProtoDatabase.SplitLines(game.ReadFile("proto/scenery/scenery.lst")).Length;
            copy.Name = "Odd thing";
            copy.Set("Picture", 2 << 24 | TestSceneryArt);
            copy.Set("Blocks the way", 0);
            ProtoInfo made = ProtoOf(game, ProtoWriter.Duplicate(game, db, art, old, copy, saved), out db);
            string path = GameList.PathOf(game, ProtoWriter.FileOf(made));
            Check(made.Pid == (2 << 24 | lines + 1) && made.Name == "Odd thing" && made.Description == saved.Description &&
                made.Fid == (2 << 24 | TestSceneryArt) && (made.Flags & 0x10) != 0 && (File.GetAttributes(path) & FileAttributes.ReadOnly) == 0,
                "Duplicate: scenery gets a number, a name and a picture of its own (no. " + PidUtil.Low24(made.Pid) + ")");
            ProtoInfo hex = db.Catalog.First(p => p.Pid == 0x02000158);
            ProtoRecord block = ProtoWriter.Load(game, hex), other = block.Clone();
            other.Name = "Stone";
            Check(ProtoCheck.Notes(db, hex, other, block, false).Any(n => n.Contains("blocking hex")) && !ProtoCheck.Notes(db, hex, block, block,
                false).Any(n => n.Contains("blocking hex")), "A new name for the blocking hex comes with a warning");
            FalloutMap map = FalloutMap.CreateNew("PROTO.MAP", FalloutGame.Fallout2);
            foreach (var at in new[] { (old, 19900), (made, 19906) }) { MapObject o = MapObjectFactory.CreateFromProto(map, at.Item1, at.Item2,
                0); if (!map.Objects[0].Contains(o)) map.Objects[0].Add(o); }
            SaveBuildingShot(map, art, "protos_scenery", 103, 99, 2f, false);
        }

        private static void TestProtoRefusals(GameFileSystem game, GameArt art)
        {
            byte[] list = game.ReadFile(ProtoItems), texts = game.ReadFile(ProtoTexts);
            ProtoInfo gun = ProtoOf(game, 8, out ProtoDatabase db);
            ProtoRecord saved = ProtoWriter.Load(game, gun);
            string Bad(ProtoInfo p, Action<ProtoRecord> change)
            {
                ProtoRecord was = ProtoWriter.Load(game, p), r = was.Clone();
                change(r);
                try { ProtoWriter.Save(game, db, art, p, r, was); return ""; } catch (InvalidOperationException ex) { return ex.Message; }
            }
            ProtoInfo ammo = db.Catalog.First(p => p.Pid < 13 && p.Subtype == 4 || p.Pid == 8);
            var got = new[]
            {
                Bad(gun, r => r.Set("Damage, least", 99)), Bad(gun, r => r.Set("Picture", 4097)), Bad(gun, r => r.Name = ""), Bad(gun, r => r.Name = new string('a', 61)),
                Bad(gun, r => r.Description = "\u0416"), Bad(gun, r => r.Description = new string('a', 851)), Bad(gun, r => r.Set("Script", 3 << 24 | 9999)),
                    Bad(gun, r => r.Set("Flying shot", 77)),
                Bad(db.Catalog.First(p => p.Pid == 5), r => r.Name = "Trunk"), Bad(gun, r => FrmPicture.Be(r.Raw, 0x20, 2, 4))
            };
            Check(got.All(g => g.Length > 0) && game.ReadFile(ProtoTexts).SequenceEqual(texts) && ProtoWriter.Load(game, gun).Same(saved),
                "Wrong values are refused, and nothing is written (" + string.Join(" | ", got.Select(g => g.Length == 0 ? "NOT REFUSED" : g.Split('\n')[0])) + ")");
            var shells = new ProtoRecord { Type = 0, Subtype = 4, Raw = new byte[81] };
            FrmPicture.Be(shells.Raw, 0x20, 4, 4);
            shells.Name = "Shells";
            ProtoRecord ok = shells.Clone();
            ok.Set("Damage divided by", 1);
            Check(ProtoCheck.Problems(game, db, art, ammo, shells, ok).Any(p => p.Contains("crash")), "Ammo that divides by 0 is refused");

            // The list is open in another program: no half new prototype, and the next try works.
            string path = GameList.PathOf(game, ProtoItems);
            bool stopped = false;
            using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                try { ProtoWriter.Duplicate(game, db, art, gun, saved, saved); } catch (Exception) { stopped = true; }
            bool same = game.ReadFile(ProtoItems).SequenceEqual(list);
            int pid = ProtoWriter.Duplicate(game, db, art, gun, saved, saved);
            Check(stopped && same && pid == ProtoDatabase.SplitLines(list).Length + 1 && ProtoOf(game, pid, out _)?.Name == saved.Name, "A list that cannot be written stays as it was, and the next try works");
        }

        /// <summary>The screen's own actions: undo, save, what stays picked, and the objects on the map.</summary>
        private static void TestProtoScreen(GameFileSystem game, GameArt art)
        {
            const BindingFlags any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            var host = new UnityEngine.GameObject("proto test") { hideFlags = UnityEngine.HideFlags.HideAndDontSave };
            host.SetActive(false);
            try
            {
                FalloutMapPlayEditor ed = host.AddComponent<FalloutMapPlayEditor>();
                object Get(string f) { return typeof(FalloutMapPlayEditor).GetField(f, any).GetValue(ed); }
                void Set(string f, object v) { typeof(FalloutMapPlayEditor).GetField(f, any).SetValue(ed, v); }
                object Call(string m, params object[] a) { return typeof(FalloutMapPlayEditor).GetMethod(m, any).Invoke(ed, a); }
                ProtoRecord Draft() { return (ProtoRecord)Get("protoDraft"); }
                ProtoInfo gun = ProtoOf(game, 8, out ProtoDatabase db);
                FalloutMap map = FalloutMap.CreateNew("PROTO.MAP", FalloutGame.Fallout2);
                MapObject box = MapObjectFactory.CreateFromProto(map, db.Catalog.First(p => p.Pid == 3), 20100, 0),
                    plain = MapObjectFactory.CreateFromProto(map, gun, 20102, 0), custom = MapObjectFactory.CreateFromProto(map, gun, 20104, 0);
                MapObjectFactory.AddInventoryItem(map, box, gun, 2, 1);
                custom.Fid = 5;
                custom.LightDistance = 3;
                custom.LightIntensity = 9;
                map.Objects[0].AddRange(new[] { box, plain, custom }.Where(o => !map.Objects[0].Contains(o)));
                string Data() { return string.Join(";", ((FalloutMap)Get("map")).AllObjectsRecursive().Select(o => string.Join(",",
                    o.Data) + "/" + o.Id + "/" + o.Sid)); }
                Set("map", map); Set("edges", MapEdgeFile.CreateDefault(map)); Set("protos", db); Set("gameFs", game); Set("selectedProto", gun);
                var canvas = Get("canvas");
                canvas.GetType().GetProperty("Art")?.SetValue(canvas, art);
                canvas.GetType().GetField("Art")?.SetValue(canvas, art);
                var history = (MapHistory)Get("history");
                history.Reset(map, (List<EdgeBlock>)Get("edges"));

                Call("OpenProtoEditor", gun, false);
                int price = Draft().Get("Price");
                void Edit(string key, int v) { Draft().Set(key, v); Call("TouchProto"); Call("CommitProtoStep"); }
                Edit("Price", 1);
                Edit("Price", 2);
                Call("UndoProto", false);
                int one = Draft().Get("Price");
                Call("UndoProto", false);
                int none = Draft().Get("Price");
                Call("UndoProto", true);
                Check(one == 1 && none == price && Draft().Get("Price") == 1, "Items and scenery: undo and redo go one change at a time");

                int other = ProtoRecord.Read(0, game.ReadFile("proto/items/" + db.Catalog.First(p => p.Pid == 1).FileName), false).Get("Picture");
                Edit("Picture", other);
                Edit("Shots pass", 1);
                Edit("Light reach", 4);
                Edit("Light strength", 65536);
                string data = Data();
                bool saved = (bool)Call("SaveProto");
                var picked = (ProtoInfo)Get("selectedProto");
                Check(saved && picked != null && picked.Pid == 8 && picked != gun && picked.Fid == other &&
                    !(bool)typeof(FalloutMapPlayEditor).GetProperty("ProtoDirty", any).GetValue(ed), "Items and scenery: after saving, the picked prototype stays picked with its new values");
                int steps = history.UndoCount, worn = map.AllObjectsRecursive().First(o => o.Pid == 8 && o != plain && o != custom).Flags;
                Check((int)Get("protoOnMap") == 3 && (int)Get("protoOutdated") == 3, "Update the objects: three on the map are out of date (" + Get("protoOutdated") + " of " + Get("protoOnMap") + ")");
                SaveBuildingShot(map, art, "protos_before", 103, 103, 2f, false);
                Call("UpdateProtoOnMap");
                SaveBuildingShot(map, art, "protos_after", 103, 103, 2f, false);
                MapObject held = map.AllObjectsRecursive().First(o => o.Pid == 8 && o != plain && o != custom);
                Check(plain.Fid == other && plain.LightDistance == 4 && plain.LightIntensity == 65536 &&
                    (plain.Flags & unchecked((int)0x80000020)) == unchecked((int)0x80000020) && custom.Fid == 5 && custom.LightDistance == 3 &&
                    custom.LightIntensity == 9 && held.Fid == other,
                    "Update the objects: old pictures and light follow the prototype, the ones set by hand stay");
                Check(Data() == data && (held.Flags & 0x0F000000) == (worn & 0x0F000000) && (int)Get("protoOutdated") == 0, "Update the objects: ammo, scripts, numbers and what is worn are never touched");
                Call("UndoEdit", false);
                Check(history.UndoCount == steps && ((FalloutMap)Get("map")).AllObjectsRecursive().Where(o => o.Pid == 8).All(o => o.Fid != other), "Update the objects: one Undo takes it all back");

                Call("ReplaceProtoDraft", Get("protoOriginal"));
                Check(Draft().Same(ProtoWriter.Original(game, gun)) && Draft().Name != "Test pistol", "Items and scenery: Restore the original brings back values and texts (" + Draft().Name + ")");
                Call("StartProtoCopy");
                ((ProtoRecord)Get("protoCopy")).Name = "Screen copy";
                bool copied = (bool)Call("DuplicateProto");
                Check(copied && ((ProtoInfo)Get("protoInfo")).Name == "Screen copy" && ((ProtoInfo)Get("selectedProto")).Pid == 8, "Items and scenery: a copy opens at once");
                Set("dirty", false);
            }
            finally { UnityEngine.Object.DestroyImmediate(host); }
        }
    }
}
