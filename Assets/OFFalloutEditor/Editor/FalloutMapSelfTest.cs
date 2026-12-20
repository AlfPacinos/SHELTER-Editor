using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Batch-mode checks. Run with -executeMethod OFFalloutEditor.FalloutMapSelfTest.Run.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static readonly List<string> Lines = new List<string>();
        private static int failures;

        public static void Run()
        {
            Lines.Clear();
            failures = 0;
            sourceSame = sourceDifferent = 0;
            string reportPath = Path.Combine(Path.GetTempPath(), "official_fallout_selftest.txt");
            try
            {
                TestNewMaps();
                TestObjectsScriptsAndInventory();
                TestInventorySorter();
                TestEdges();
                TestValidation();
                TestModLoadOrder();
                TestDialogueFormat();
                TestGameRunnerConfig();
                TestPlayModeEditor();
                TestUserManual();
                TestCanvasControls();
                TestFixes();
                TestGameData(Environment.GetEnvironmentVariable("OF_FALLOUT_GAME") ?? "D:/Games/Fallout 2");
                TestFallout1Data(Environment.GetEnvironmentVariable("OF_FALLOUT1_GAME") ?? "C:/Program Files (x86)/Steam/steamapps/common/Fallout");
            }
            catch (Exception ex)
            {
                failures++;
                Lines.Add("FATAL: " + ex);
            }
            if (sourceSame + sourceDifferent > 0)
                Check(true, "Rewritten real maps keep all data of the original files (" + (sourceSame + sourceDifferent) + " maps, " + sourceSame + " also byte-identical)");
            Lines.Add("SELF TEST RESULT: " + (failures == 0 ? "ALL PASSED" : failures + " FAILURE(S)"));
            File.WriteAllText(reportPath, string.Join("\n", Lines.ToArray()));
            UnityEngine.Debug.Log("Old Fallout Map Editor self test:\n" + string.Join("\n", Lines.ToArray()));
            if (failures > 0) throw new Exception("Old Fallout Map Editor self test failed: " + failures + " failure(s). See " + reportPath);
        }

        private static void Check(bool condition, string name)
        {
            if (condition) Lines.Add("PASS " + name);
            else { failures++; Lines.Add("FAIL " + name); }
        }

        private static void TestNewMaps()
        {
            foreach (var game in new[] { FalloutGame.Fallout1, FalloutGame.Fallout2 })
            {
                var map = FalloutMap.CreateNew("TESTMAP.MAP", game);
                map.EnteringTile = 20123;
                map.EnteringElevation = 0;
                map.EnteringRotation = 3;
                map.MapIndex = 7;
                map.ScriptIndex = 4;
                map.Darkness = 1;
                map.GlobalVars.AddRange(new[] { 1, -2, 300 });
                map.LocalVars.AddRange(new[] { 0, 0, 0, 0 });
                map.Reserved[5] = 123456;
                map.SetTileArtId(0, 0, false, 17, 0, false);
                map.SetTileArtId(0, 0, true, 2048, 0xF, false);
                map.SetTileArtId(0, 9999, false, 12, 3, false);
                map.EnsureElevation(1);
                map.SetTileArtId(1, 5050, false, 999, 5, true);
                map.EnsureElevation(1);
                map.Objects[1].Add(new MapObject { Id = 5, Pid = 0x02000063, Tile = 20100, Elevation = 1, Data = new int[1] });

                Func<int, int?> genericScene = pid => PidUtil.TypeOf(pid) == (int)ObjectType.Scenery ? 5 : (int?)null;
                byte[] data = FalloutMapIO.WriteBytes(map, genericScene);
                Check(data.Length == 0xEC + 4 * 7 + 2 * 40000 + 20 + 16 + 88, "New map v" + map.Version + " has the expected byte size");
                var back = FalloutMapIO.ReadBytes(data, genericScene);
                Check(back.Version == map.Version, "v" + map.Version + " version round-trips");
                Check(back.Name == "TESTMAP.MAP", "v" + map.Version + " name round-trips");
                Check(back.EnteringTile == 20123 && back.EnteringElevation == 0 && back.EnteringRotation == 3, "v" + map.Version + " entering point round-trips");
                Check(back.MapIndex == 7 && back.ScriptIndex == 4 && back.Darkness == 1, "v" + map.Version + " header indexes round-trip");
                Check(back.GlobalVars.SequenceEqual(map.GlobalVars), "v" + map.Version + " global vars round-trip");
                Check(back.LocalVars.SequenceEqual(map.LocalVars), "v" + map.Version + " local vars round-trip");
                Check(back.Reserved[5] == 123456, "v" + map.Version + " reserved header words round-trip");
                Check(back.HasElevation(0) && back.HasElevation(1) && !back.HasElevation(2), "v" + map.Version + " elevation presence round-trips");
                Check(back.Tiles[0][0] == ((0xFu << 28) | (2048u << 16) | 17u), "v" + map.Version + " packed floor/roof halfword with flags round-trips");
                Check(back.Tiles[0][9999] == ((3u << 12) | 12u | 0x00010000u), "v" + map.Version + " last square round-trips");
                Check(back.Tiles[1][5050] == (999u | 0x00010000u), "v" + map.Version + " second elevation round-trips");
                Check(back.Objects[1].Count == 1 && back.Objects[1][0].Pid == 0x02000063, "v" + map.Version + " objects round-trip");
                byte[] data2 = FalloutMapIO.WriteBytes(back, genericScene);
                Check(data.SequenceEqual(data2), "v" + map.Version + " is byte-stable after read and write");
            }
            var absent = FalloutMapIO.ReadBytes(FalloutMapIO.WriteBytes(FalloutMap.CreateNew("EMPTY.MAP", FalloutGame.Fallout2), null), null);
            Check(!absent.HasElevation(1) && !absent.HasElevation(2) && (absent.Flags & MapConstants.ElevationAbsentMask) == 12, "Absent elevation flags are written and read correctly");
        }

        private static void TestObjectsScriptsAndInventory()
        {
            var protos = new Dictionary<int, ProtoInfo>
            {
                { 0x01000002, new ProtoInfo { Pid = 0x01000002, Fid = 0x01000000, Subtype = null, Flags = 0x00001800, LightDistance = 3, LightIntensity = 0x10000, MaxHp = 42, MaxAp = 9, AiPacket = 3, Team = 1, Sid = 0x04000007 } },
                { 0x00000008, new ProtoInfo { Pid = 0x00000008, Fid = 0x00000000, Subtype = 3, Flags = 0x00001000, AmmoCapacity = 12, AmmoTypePid = 0x0000000A, Sid = -1 } },
                { 0x0000000A, new ProtoInfo { Pid = 0x0000000A, Fid = 0x00000000, Subtype = 4, Flags = 0x00001000, Quantity = 24, Sid = -1 } },
                { 0x02000009, new ProtoInfo { Pid = 0x02000009, Fid = 0x02000000, Subtype = 5, Flags = 0x00001800, Sid = -1 } }
            };
            Func<int, int?> resolver = pid => protos.TryGetValue(pid, out ProtoInfo p) ? p.Subtype : null;
            var map = FalloutMap.CreateNew("OBJTEST.MAP", FalloutGame.Fallout2);
            var critter = MapObjectFactory.CreateFromProto(map, protos[0x01000002], 20305, 0, 2, true);
            map.Objects[0].Add(critter);
            Check(critter.Sid == 0x04000000 && critter.ScriptIndex == 7, "Prototype script is attached with a new critter script record");
            Check(critter.Data.Length == 11 && critter.Data[8] == 42 && critter.Data[3] == 9 && critter.Data[7] == -1, "Critter defaults use max HP/AP and who_hit_me -1");
            Check((critter.Flags & 0x800) != 0 && (critter.Flags & 0x20) != 0, "Critter flags copy multihex and lighting bits from PRO");
            MapObjectFactory.AddInventoryItem(map, critter, protos[0x00000008], 1, 2);
            MapObjectFactory.AddInventoryItem(map, critter, protos[0x0000000A], 1, 0);
            var scenery = MapObjectFactory.CreateFromProto(map, protos[0x02000009], 20100, 0, 0, true);
            map.Objects[0].Add(scenery);
            Check(scenery.Data.Length == 1 && scenery.Sid == -1 && scenery.ScriptIndex == -1, "Generic scenery has one data word and no script");
            map.Scripts[(int)ScriptType.Spatial].Add(new MapScriptRecord { Sid = 0x01000000, BuiltTile = PidUtil.PackBuiltTile(20101, 0, 2), Radius = 3, Index = 12, Field4 = -1, ActionBeingUsed = -1, OwnerId = 77 });
            map.Scripts[(int)ScriptType.Timed].Add(new MapScriptRecord { Sid = 0x02000000, Time = 1000, Index = 13, Field4 = -1, ActionBeingUsed = -1, OwnerId = 78 });

            byte[] data = FalloutMapIO.WriteBytes(map, resolver);
            var back = FalloutMapIO.ReadBytes(data, resolver);
            Check(back.Scripts[(int)ScriptType.Critter].Count == 1 && back.Scripts[(int)ScriptType.Item].Count == 0, "Critter and item script lists round-trip");
            Check(back.Scripts[(int)ScriptType.Spatial].Count == 1 && back.Scripts[(int)ScriptType.Spatial][0].BuiltTile == PidUtil.PackBuiltTile(20101, 0, 2), "Spatial script built tile and radius round-trip");
            Check(back.Scripts[(int)ScriptType.Timed].Count == 1 && back.Scripts[(int)ScriptType.Timed][0].Time == 1000, "Timed script time round-trips");
            var bc = back.Objects[0].First(o => o.Pid == 0x01000002);
            Check(bc.Inventory.Count == 2 && bc.Inventory[0].Item.Pid == 0x00000008 && bc.Inventory[0].Item.Data[1] == 12 && bc.Inventory[0].Item.Data[2] == 0x0000000A, "Weapon inventory payload round-trips");
            Check((bc.Inventory[0].Item.Flags & 0x02000000) != 0 && bc.Inventory[1].Item.Data[1] == 24, "Equipped flag and ammo quantity round-trip");
            Check(bc.Sid == critter.Sid && bc.ScriptIndex == 7 && bc.Rotation == 2, "Object script link and rotation round-trip");
            Check(back.Objects[0].First(o => o.Pid == 0x02000009).Data.Length == 1, "Scenery payload round-trips");
            byte[] data2 = FalloutMapIO.WriteBytes(back, resolver);
            Check(data.SequenceEqual(data2), "Map with objects, scripts and inventory is byte-stable");

            // A second item type uses its own payload layout.
            var container = new ProtoInfo { Pid = 0x0000000C, Fid = 0, Subtype = 1, Flags = 0x1000, Sid = -1 };
            var itemMap = FalloutMap.CreateNew("ITEMTEST.MAP", FalloutGame.Fallout2);
            var inv = MapObjectFactory.CreateInventoryItem(itemMap, protos[0x0000000A], 0, 0);
            var holder = MapObjectFactory.CreateFromProto(itemMap, container, 20100, 0, 0, false);
            itemMap.Objects[0].Add(holder);
            holder.Inventory.Add(new InventoryEntry { Quantity = 3, Item = inv });
            var customResolver = new Func<int, int?>(pid => pid == 0x0000000C ? 1 : resolver(pid));
            var itemBack = FalloutMapIO.ReadBytes(FalloutMapIO.WriteBytes(itemMap, customResolver), customResolver);
            Check(itemBack.Objects[0][0].Inventory.Count == 1 && itemBack.Objects[0][0].Inventory[0].Quantity == 3, "Container inventory round-trips");
        }

        private static ProtoDatabase MakeSorterProtos()
        {
            var db = new ProtoDatabase();
            Action<ProtoInfo> add = p => { db.ByPid[p.Pid] = p; db.Catalog.Add(p); };
            add(new ProtoInfo { Pid = 0x0000000A, Fid = 0, Subtype = 4, Name = "10mm JHP", Sid = -1 });
            add(new ProtoInfo { Pid = 0x0000000B, Fid = 0, Subtype = 5, Name = "Stimpak", Sid = -1 });
            add(new ProtoInfo { Pid = 0x00000008, Fid = 0, Subtype = 3, Name = "10mm Pistol", Sid = -1 });
            add(new ProtoInfo { Pid = 0x0000000C, Fid = 0, Subtype = 1, Name = "Old Locker", Sid = -1 });
            add(new ProtoInfo { Pid = 0x0000000D, Fid = 0, Subtype = 1, Name = "Footlocker", Sid = -1 });
            add(new ProtoInfo { Pid = 0x0000000E, Fid = 0, Subtype = 0, Name = "Leather Armor", Sid = -1 });
            add(new ProtoInfo { Pid = 0x01000002, Fid = 0x01000000, Subtype = null, Name = "Test Critter", MaxHp = 20, MaxAp = 8, Sid = -1 });
            return db;
        }

        private static void TestInventorySorter()
        {
            ProtoDatabase db = MakeSorterProtos();
            ProtoInfo locker = db.ByPid[0x0000000C], footlocker = db.ByPid[0x0000000D];
            ProtoInfo ammo = db.ByPid[0x0000000A], stim = db.ByPid[0x0000000B], pistol = db.ByPid[0x00000008], armor = db.ByPid[0x0000000E], critterProto = db.ByPid[0x01000002];
            var map = FalloutMap.CreateNew("STORTEST.MAP", FalloutGame.Fallout2);
            var storage = MapObjectFactory.CreateFromProto(map, locker, 20100, 0, 0, false);
            map.Objects[0].Add(storage);
            var second = MapObjectFactory.CreateFromProto(map, footlocker, 20102, 0, 0, false);
            map.Objects[0].Add(second);
            var loose = MapObjectFactory.CreateFromProto(map, armor, 20110, 0, 0, false);
            map.Objects[0].Add(loose);
            Check(InventorySorter.IsStorage(storage, db) && !InventorySorter.IsStorage(loose, db) && !InventorySorter.IsStorage(null, db), "Storage check accepts container items only");
            Check(InventorySorter.ContainerProtos(db).Count == 2 && InventorySorter.PickDefaultContainer(db).Subtype == 1, "Container prototypes are listed and a default is chosen");
            MapObjectFactory.AddInventoryItem(map, storage, stim, 1);
            MapObjectFactory.AddInventoryItem(map, storage, ammo, 12);
            MapObjectFactory.AddInventoryItem(map, storage, pistol, 1);
            MapObjectFactory.AddInventoryItem(map, storage, armor, 1);
            MapObjectFactory.AddInventoryItem(map, storage, stim, 3);
            int merged = InventorySorter.Sort(storage, db);
            Check(merged == 1 && storage.Inventory.Count == 4 && storage.Inventory[0].Item.Pid == 0x00000008 && storage.Inventory[1].Item.Pid == 0x0000000A && storage.Inventory[2].Item.Pid == 0x0000000E && storage.Inventory[3].Item.Pid == 0x0000000B && storage.Inventory[3].Quantity == 4, "Inventory sort orders by item kind and merges equal ammo/misc stacks");
            bool split = InventorySorter.MoveItem(map, db, storage, second, 1, 5);
            Check(split && second.Inventory.Count == 1 && second.Inventory[0].Quantity == 5 && storage.Inventory[1].Quantity == 7 && second.Inventory[0].Item.Id != storage.Inventory[1].Item.Id, "Partial stack move splits with a new unique object id");
            int moved = InventorySorter.MoveAll(map, db, storage, second);
            Check(moved == 4 && storage.Inventory.Count == 0 && second.Inventory.Count == 5, "Move all moves every stack to storage");
            var critter = MapObjectFactory.CreateFromProto(map, critterProto, 20104, 0, 0, false);
            map.Objects[0].Add(critter);
            MapObjectFactory.AddInventoryItem(map, critter, pistol, 1, 2);
            bool movedEquipped = InventorySorter.MoveItem(map, db, critter, storage, critter.Inventory.Count - 1, 1);
            Check(movedEquipped && critter.Inventory.Count == 0 && storage.Inventory.Count == 1 && (storage.Inventory[0].Item.Flags & 0x02000000) == 0, "Moving an equipped item into storage clears the equip flag");

            var map2 = FalloutMap.CreateNew("STORTEST.MAP", FalloutGame.Fallout2);
            var store2 = MapObjectFactory.CreateFromProto(map2, locker, 20100, 0, 0, false);
            map2.Objects[0].Add(store2);
            var loosePistol = MapObjectFactory.CreateFromProto(map2, pistol, 20101, 0, 0, false);
            map2.Objects[0].Add(loosePistol);
            var looseAmmo = MapObjectFactory.CreateFromProto(map2, ammo, 20102, 0, 0, false);
            map2.Objects[0].Add(looseAmmo);
            var looseStorage = MapObjectFactory.CreateFromProto(map2, footlocker, 20103, 0, 0, false);
            map2.Objects[0].Add(looseStorage);
            int collected = InventorySorter.CollectLooseItems(map2, db, store2);
            Check(collected == 2 && store2.Inventory.Count == 2 && map2.Objects[0].Count == 2 && loosePistol.Tile == -1 && looseAmmo.Tile == -1 && map2.Objects[0].Contains(looseStorage), "Collect loose items moves ground items into storage and skips other containers");
            Check(store2.Inventory[0].Item.Pid == 0x00000008 && store2.Inventory[1].Item.Pid == 0x0000000A, "Collected storage inventory is sorted");

            Func<int, int?> resolver = pid => db.SubtypeOf(pid);
            var checkMap = FalloutMap.CreateNew("STORTEST.MAP", FalloutGame.Fallout2);
            var checkStorage = MapObjectFactory.CreateFromProto(checkMap, locker, 20100, 0, 0, false);
            checkMap.Objects[0].Add(checkStorage);
            MapObjectFactory.AddInventoryItem(checkMap, checkStorage, ammo, 12);
            MapObjectFactory.AddInventoryItem(checkMap, checkStorage, stim, 2);
            var issues = MapValidator.Validate(checkMap, CompatibilityOptions.None, db, null);
            ValidationIssue firstError = issues.FirstOrDefault(i => i.Severity == IssueSeverity.Error);
            Check(firstError == null, "Map with a storage container and items has no validation errors" + (firstError == null ? "" : ": " + firstError.Message));
            var back = FalloutMapIO.ReadBytes(FalloutMapIO.WriteBytes(checkMap, resolver), resolver);
            Check(back.Objects[0].Count == 1 && InventorySorter.IsStorage(back.Objects[0][0], db) && back.Objects[0][0].Inventory.Count == 2, "Storage container and inventory round-trip through the map writer");
            Check(FalloutMapIO.WriteBytes(back, resolver).SequenceEqual(FalloutMapIO.WriteBytes(checkMap, resolver)), "Storage map is byte-stable after read and write");
        }

        private static void TestEdges()
        {
            var map = FalloutMap.CreateNew("EDGETEST.MAP", FalloutGame.Fallout2);
            map.EnsureElevation(2);
            var edges = MapEdgeFile.CreateDefault(map);
            Check(edges.Count == 2 && edges[0].Left == 199 && edges[0].Top == 0 && edges[0].Right == 39800 && edges[0].Bottom == 39999, "Default HRP edges match mapper defaults");
            byte[] data = MapEdgeFile.Write(edges, map);
            Check(data.Length == 8 + 2 * 20 && Encoding.ASCII.GetString(data, 0, 4) == "EDGE" && data[7] == 1, "EDG file uses EDGE header, version 1 and 5 ints per block");
            var back = MapEdgeFile.Read(data);
            Check(back.Count == 2 && back[1].Elevation == 2 && back[1].Right == 39800, "EDG file round-trips");
            edges[0].Left = 4000;
            var edited = MapEdgeFile.Read(MapEdgeFile.Write(edges, map));
            Check(edited[0].Left == 4000, "Edited HRP edge value is saved and read");
        }

        private static void TestValidation()
        {
            var map = FalloutMap.CreateNew("VALID.MAP", FalloutGame.Fallout2);
            var issues = MapValidator.Validate(map, CompatibilityOptions.Sfall | CompatibilityOptions.HiResPatch, null, MapEdgeFile.CreateDefault(map));
            Check(!issues.Any(i => i.Severity == IssueSeverity.Error), "A new map with HRP/Sfall profile has no validation errors");
            Check(issues.Any(i => i.Category == "Sfall") && issues.Any(i => i.Category == "Hi-Res Patch"), "Sfall and Hi-Res checks are reported");
            map.Name = "TOO_LONG_NAME.MAP";
            issues = MapValidator.Validate(map, CompatibilityOptions.None, null, null);
            Check(issues.Any(i => i.Severity == IssueSeverity.Error && i.Category == "Header"), "Invalid 8.3 map names are rejected");
            map.Name = "VALID.MAP";
            map.Objects[0].Add(new MapObject { Id = 1, Pid = 0x02000063, Tile = 20100, Elevation = 0 });
            issues = MapValidator.Validate(map, CompatibilityOptions.HiResPatch, null, null);
            Check(issues.Any(i => i.Severity == IssueSeverity.Warning && i.Category == "Hi-Res Patch"), "Missing HRP edge data is reported");
            map.Objects[0].Add(new MapObject { Id = 1, Pid = 0x02000063, Tile = 20100, Elevation = 0 });
            issues = MapValidator.Validate(map, CompatibilityOptions.None, null, null);
            Check(issues.Any(i => i.Severity == IssueSeverity.Warning && i.Message.Contains("duplicate id")), "Duplicate object ids are reported");
        }

        private static void WriteTestDat(string path, params string[] namesAndText)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (var ms = new MemoryStream())
            {
                using (var w = new BinaryWriter(ms, Encoding.ASCII, true))
                {
                    int count = namesAndText.Length / 2;
                    var offsets = new int[count];
                    var sizes = new int[count];
                    for (int i = 0; i < count; i++)
                    {
                        byte[] data = Encoding.ASCII.GetBytes(namesAndText[i * 2 + 1]);
                        offsets[i] = (int)ms.Position;
                        sizes[i] = data.Length;
                        w.Write(data);
                    }
                    int treeStart = (int)ms.Position;
                    w.Write(count);
                    for (int i = 0; i < count; i++)
                    {
                        byte[] name = Encoding.ASCII.GetBytes(namesAndText[i * 2].ToLowerInvariant());
                        w.Write(name.Length);
                        w.Write(name);
                        w.Write((byte)0);
                        w.Write(sizes[i]);
                        w.Write(sizes[i]);
                        w.Write(offsets[i]);
                    }
                    int treeSize = (int)ms.Position - treeStart;
                    int archiveSize = (int)ms.Position + 8; // archive size includes the 8-byte footer
                    w.Write(treeSize);
                    w.Write(archiveSize);
                }
                File.WriteAllBytes(path, ms.ToArray());
            }
        }

        private static void WriteTestText(string path, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, text, Encoding.ASCII);
        }

        private static void TestModLoadOrder()
        {
            string temp = Path.Combine(Path.GetTempPath(), "of_modorder_" + Guid.NewGuid().ToString("N"));
            try
            {
                WriteTestDat(Path.Combine(temp, "master.dat"), "maps/tf2r.map", "MASTER", "maps/tdatawin.map", "MASTER");
                WriteTestDat(Path.Combine(temp, "critter.dat"), "maps/tcrit.map", "CRITTER", "maps/tsfall.map", "CRITTER");
                WriteTestDat(Path.Combine(temp, "sfall.dat"), "maps/tsfall.map", "SFALL");
                WriteTestText(Path.Combine(temp, "data", "maps", "tdatawin.map"), "DATA");
                WriteTestText(Path.Combine(temp, "mods", "folderA", "maps", "tmod.map"), "FOLDERA");
                WriteTestDat(Path.Combine(temp, "mods", "z.dat"), "maps/tmod.map", "ZDAT");
                WriteTestText(Path.Combine(temp, "mods", "mods_order.txt"), "folderA\nz.dat\n");
                WriteTestText(Path.Combine(temp, "extra3", "maps", "textra.map"), "EXTRA3");
                WriteTestText(Path.Combine(temp, "extra10", "maps", "textra.map"), "EXTRA10");
                WriteTestDat(Path.Combine(temp, "patch005.dat"), "maps/tpatch.map", "PATCH005");
                WriteTestDat(Path.Combine(temp, "patch010.dat"), "maps/tpatch.map", "PATCH010");
                WriteTestText(Path.Combine(temp, "mods", "f2respatches", "maps", "tf2p.map"), "F2PATCH");
                WriteTestDat(Path.Combine(temp, "mods", "f2res.dat"), "maps/tf2p.map", "F2DAT", "maps/tf2r.map", "F2DAT", "maps/tcrit.map", "F2DAT");
                WriteTestText(Path.Combine(temp, "ddraw.ini"), "[ExtraPatches]\r\nPatchFile3=extra3\r\nPatchFile10=extra10\r\n");
                WriteTestText(Path.Combine(temp, "fallout2.cfg"), "[system]\r\nmaster_patches=data\r\ncritter_patches=data\r\nf2_res_dat=mods\\f2res.dat\r\n");
                WriteTestText(Path.Combine(temp, "f2_res.ini"), "[MAIN]\r\nf2_res_patches=mods\\f2respatches\r\n");
                using (var vfs = GameFileSystem.Open(temp))
                {
                    Func<string, string> read = name =>
                    {
                        byte[] data = vfs.ReadMapForEdit(name);
                        return data == null ? "(missing)" : Encoding.ASCII.GetString(data);
                    };
                    Check(read("TDATAWIN.MAP") == "DATA", "master_patches loose files beat mods (got " + read("TDATAWIN.MAP") + ")");
                    Check(read("TMOD.MAP") == "ZDAT", "A later DAT mod in mods_order.txt beats an earlier folder mod (got " + read("TMOD.MAP") + ")");
                    Check(read("TEXTRA.MAP") == "EXTRA10", "ExtraPatches PatchFile10 beats PatchFile3 (got " + read("TEXTRA.MAP") + ")");
                    Check(read("TPATCH.MAP") == "PATCH010", "patch010.dat beats patch005.dat (got " + read("TPATCH.MAP") + ")");
                    Check(read("TSFALL.MAP") == "SFALL", "sfall.dat beats critter.dat (got " + read("TSFALL.MAP") + ")");
                    Check(read("TCRIT.MAP") == "CRITTER", "critter.dat beats f2_res_dat and master.dat (got " + read("TCRIT.MAP") + ")");
                    Check(read("TF2P.MAP") == "F2PATCH", "f2_res_patches beats f2_res_dat (got " + read("TF2P.MAP") + ")");
                    Check(read("TF2R.MAP") == "F2DAT", "f2_res_dat beats master.dat (got " + read("TF2R.MAP") + ")");
                }
            }
            finally
            {
                if (Directory.Exists(temp)) Directory.Delete(temp, true);
            }
        }

        private static void TestUserManual()
        {
            string root = Path.GetDirectoryName(UnityEngine.Application.dataPath);
            string path = Path.Combine(root ?? "", "USER_MANUAL.md");
            if (!File.Exists(path))
            {
                Lines.Add("SKIP user manual check: file not found: " + path);
                return;
            }
            string text = File.ReadAllText(path);
            string[] required =
            {
                "Open the editor", "Load the game folder", "Mods and load order", "Editor choices", "Map tab", "Build tab", "Objects tab",
                "Storage containers", "Inventory sorter", "Variables tab", "Check tab", "Dialogue tab", "Generate map tab",
                "Test in Game", "Play mode editor", "User manual update rule", "Undo", "Redo", "Unsaved changes", "Restore game files"
            };
            string[] missing = required.Where(r => text.IndexOf(r, StringComparison.OrdinalIgnoreCase) < 0).ToArray();
            Check(missing.Length == 0, "User manual documents every current editor feature" + (missing.Length == 0 ? "" : " (missing: " + string.Join(", ", missing) + ")"));
        }

        private static void TestPlayModeEditor()
        {
            Type t = typeof(FalloutMapPlayEditor);
            Check(typeof(MonoBehaviour).IsAssignableFrom(t), "Play mode editor is a MonoBehaviour");
            var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
            var bootstrap = t.GetMethod("Bootstrap", flags);
            bool hasAutoStart = bootstrap != null && bootstrap.GetCustomAttributes(typeof(RuntimeInitializeOnLoadMethodAttribute), false).Length > 0;
            Check(hasAutoStart, "Play mode editor starts by itself when Play is pressed");
            string[] editorUsers = RuntimeFilesUsingUnityEditor();
            Check(editorUsers.Length == 0, "The runtime sources do not use UnityEditor APIs and run in Play mode" + (editorUsers.Length == 0 ? "" : " (found in: " + string.Join(", ", editorUsers) + ")"));
            var instanceFlags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            Check(t.GetMethod("OnGUI", instanceFlags) != null && t.GetMethod("DrawToolbar", instanceFlags) != null && t.GetMethod("DrawCanvasArea", instanceFlags) != null && t.GetMethod("DrawSideTabs", instanceFlags) != null, "Play mode editor has the toolbar, side tabs and map canvas UI");
        }

        private static void TestCanvasControls()
        {
            var canvas = new MapCanvasView();
            var map = FalloutMap.CreateNew("CANVASTEST.MAP", FalloutGame.Fallout2);
            map.EnteringTile = 20100; // hex (100, 100)
            map.EnteringElevation = 0;
            map.Objects[0].Add(new MapObject { Id = 1, Pid = 0x02000063, Tile = 20099, Elevation = 0, Data = new int[1] }); // hex (110, 90)
            var rect = new Rect(100f, 50f, 800f, 600f);
            canvas.RequestFit();
            canvas.Redraw(rect, map, 0, -1, null, true);
            Check(canvas.Texture != null && canvas.Texture.width == 800 && canvas.Texture.height == 600, "Canvas makes a texture that matches the canvas rect");
            Check(canvas.Zoom >= 2.99f && Mathf.Abs(canvas.Pan.x) < 0.001f && Mathf.Abs(canvas.Pan.y) < 0.001f, "Fit shows the whole map centered (" + (canvas.Zoom * 100f).ToString("0") + "%)");
            int fitTile; int fitHx, fitHy;
            canvas.ScreenToHex(rect, new Vector2(rect.x + 400f, rect.y + 300f), out fitTile, out fitHx, out fitHy);
            Check(fitTile == 19498, "The map center at fit is hex (100, 100)");

            canvas.Zoom = 1f;
            canvas.Pan = Vector2.zero;
            canvas.ShowHex = false;
            canvas.ShowGrid = false;
            canvas.Redraw(rect, map, 0, -1, null, true);
            Color32 scenery = new Color32(78, 190, 245, 255);
            Color32 entrance = new Color32(60, 230, 120, 255);
            Color32[] px = canvas.Texture.GetPixels32();
            Func<int, int, Color32> at = (sx, sy) => px[(canvas.Texture.height - 1 - sy) * canvas.Texture.width + sx];
            Check(at(416, 333).Equals(scenery), "An object marker is drawn at its tile position in the GUI texture orientation");
            Check(at(400, 345).Equals(entrance), "The entrance marker is drawn at the entering tile");
            int clickTile; int clickHx, clickHy;
            bool hitObj = canvas.ScreenToHex(rect, new Vector2(rect.x + 416f, rect.y + 333f), out clickTile, out clickHx, out clickHy);
            Check(hitObj && clickTile == 20099, "Clicking a drawn object marker selects its tile");
            int sqX, sqY;
            bool hitSq = canvas.ScreenToSquare(rect, new Vector2(rect.x + 392f, rect.y + 355f), out sqX, out sqY);
            Check(hitSq && sqX == 50 && sqY == 50, "Clicking the center of a square hits square (50, 50)");
            canvas.Pan = new Vector2(50000f, 0f);
            int outTile, outHx, outHy;
            bool hitOutside = canvas.ScreenToHex(rect, new Vector2(rect.x + 10f, rect.y + 10f), out outTile, out outHx, out outHy);
            Check(!hitOutside, "A click outside the map area is rejected");
            canvas.Pan = Vector2.zero;

            map.EnsureElevation(1);
            canvas.Redraw(rect, map, 1, -1, null, true);
            px = canvas.Texture.GetPixels32();
            bool markerOnOtherElevation = false;
            for (int dy = -8; dy <= 8 && !markerOnOtherElevation; dy++)
                for (int dx = -8; dx <= 8; dx++)
                {
                    int sx = 416 + dx, sy = 333 + dy;
                    if (sx < 0 || sy < 0 || sx >= 800 || sy >= 600) continue;
                    if (at(sx, sy).Equals(scenery) || at(sx, sy).Equals(entrance)) { markerOnOtherElevation = true; break; }
                }
            Check(!markerOnOtherElevation, "Entrance and object markers are drawn only on their own elevation");

            canvas.Zoom = 1f;
            canvas.Pan = Vector2.zero;
            Vector2 anchor = new Vector2(rect.x + 416f, rect.y + 333f);
            int before; int bx, by;
            canvas.ScreenToHex(rect, anchor, out before, out bx, out by);
            canvas.ZoomAt(rect, anchor, 2f);
            int after; int ax, ay;
            canvas.ScreenToHex(rect, anchor, out after, out ax, out ay);
            Check(before == 20099 && after == before && ax == bx && ay == by, "Zoom keeps the hex under the mouse pointer fixed");
            Vector2 delta = new Vector2(40f, -25f);
            canvas.PanByGui(rect, delta);
            int panned; int phx, phy;
            canvas.ScreenToHex(rect, anchor + delta, out panned, out phx, out phy);
            Check(panned == before, "Pan moves the map with the mouse drag delta");
            canvas.Redraw(rect, map, 0, -1, null, true);
            px = canvas.Texture.GetPixels32();
            Check(at(456, 308).Equals(scenery), "Canvas drawing follows zoom and pan");
            canvas.Dispose();
        }

        private static void TestFallout1Data(string gameFolder)
        {
            if (string.IsNullOrEmpty(gameFolder) || !Directory.Exists(gameFolder))
            {
                Lines.Add("SKIP Fallout 1 tests: folder not found: " + gameFolder);
                return;
            }
            using (var vfs = GameFileSystem.Open(gameFolder))
            {
                Lines.Add("INFO Fallout 1 folder: " + vfs.GameRoot + "; archives: " + vfs.ArchiveSummary + "; Fallout 1: " + vfs.IsFallout1);
                Check(vfs.IsFallout1 && vfs.HasArchives, "Fallout 1 DAT1 archives open (master.dat and critter.dat)");
                string engine = GameTestRunner.FindEngine(vfs.GameRoot);
                Lines.Add("INFO Fallout 1 engine: " + (engine ?? "(none)"));
                Check(engine != null && !GameTestRunner.IsFallout2Engine(engine), "Fallout 1 engine is found and is not selected for Test in Game (" + engine + ")");
                var db = ProtoDatabase.Load(vfs);
                Lines.Add("INFO FO1 prototypes loaded: " + db.LoadedFileCount + ", missing: " + db.MissingFileCount + ", scripts: " + db.ScriptNames.Length + ", tiles: " + db.TileNames.Length);
                foreach (ObjectType t in new[] { ObjectType.Item, ObjectType.Critter, ObjectType.Scenery, ObjectType.Wall, ObjectType.Misc })
                {
                    var sample = db.Catalog.FirstOrDefault(p => PidUtil.TypeOf(p.Pid) == (int)t);
                    Lines.Add("INFO FO1 proto " + t + ": " + (sample == null ? "(none)" : sample.DisplayLabel + ", fid=0x" + ((uint)sample.Fid).ToString("X8") + ", subtype=" + sample.Subtype));
                }
                Check(db.LoadedFileCount > 200, "Fallout 1 prototype database loads from DAT1 archives");
                CheckMiscProtosHaveNoScript(db, "FO1 ");
                Check(db.MissingFileCount == 0, "All Fallout 1 prototype files listed in the prototype lists are found (missing: " + db.MissingFileCount + ")");
                Check(db.ScriptNames.Length > 100, "Fallout 1 scripts.lst loads from the DAT1 archives");
                Check(db.TileNames.Length > 100, "Fallout 1 tiles.lst loads from the DAT1 archives");
                List<string> dialogNames = vfs.ListDialogueNames();
                Lines.Add("INFO FO1 dialogue files: " + dialogNames.Count);
                Check(dialogNames.Count > 50, "Fallout 1 dialogue .MSG names are listed from the DAT1 archives");
                DialogueDocument dlg = null;
                foreach (string dn in dialogNames)
                {
                    byte[] dlgRaw = vfs.ReadFile(DialogueDocument.Folder + "/" + dn.ToLowerInvariant());
                    var parsed = DialogueDocument.Read(dn, dlgRaw);
                    if (parsed.Entries.Count > 0) { dlg = parsed; break; }
                }
                Check(dlg != null && dlg.Entries.Count > 0, "A real Fallout 1 dialogue file is read (" + (dlg == null ? 0 : dlg.Entries.Count) + " lines in " + (dlg == null ? "none" : dlg.Name) + ")");
                List<string> names = vfs.ListMapNames();
                Lines.Add("INFO FO1 map names found: " + names.Count + " (" + string.Join(", ", names.Take(20).ToArray()) + (names.Count > 20 ? ", ..." : "") + ")");
                Check(names.Count >= 20, "Fallout 1 map names are listed from the DAT1 archives");
                int tested = 0, failed = 0;
                foreach (string name in names)
                {
                    byte[] source = vfs.ReadMapForEdit(name);
                    if (source == null) { failed++; Lines.Add("FAIL FO1 map " + name + ": not readable"); continue; }
                    try
                    {
                        var m = FalloutMapIO.ReadBytes(source, db.SubtypeOf);
                        if (m.Version != 19) { failed++; Lines.Add("FAIL FO1 map " + name + ": version " + m.Version); continue; }
                        int objCount = m.AllTopLevelObjects().Count();
                        byte[] written = FalloutMapIO.WriteBytes(m, db.SubtypeOf);
                        var again = FalloutMapIO.ReadBytes(written, db.SubtypeOf);
                        ReportSourceMatch("FO1 " + name, source, written, db);
                        if (again.Version != 19 || again.Name != m.Name || again.EnteringTile != m.EnteringTile || again.AllTopLevelObjects().Count() != objCount)
                        { failed++; Lines.Add("FAIL FO1 map " + name + ": changed after read and write"); continue; }
                        if (!written.SequenceEqual(FalloutMapIO.WriteBytes(again, db.SubtypeOf)))
                        { failed++; Lines.Add("FAIL FO1 map " + name + ": not byte-stable"); continue; }
                        var issues = MapValidator.Validate(m, CompatibilityOptions.Sfall | CompatibilityOptions.HiResPatch, db, MapEdgeFile.CreateDefault(m));
                        var errs = issues.Where(i => i.Severity == IssueSeverity.Error).ToList();
                        if (errs.Count > 0)
                        {
                            failed++;
                            Lines.Add("FAIL FO1 map " + name + ": " + errs.Count + " validation error(s): " + string.Join(" | ", errs.Take(3).Select(i => i.Message).ToArray()));
                            continue;
                        }
                        if (tested < 8) Lines.Add("INFO FO1 map " + name + ": v" + m.Version + ", " + objCount + " objects, " + m.PresentElevations().Length + " elevation(s), " + issues.Count(i => i.Severity == IssueSeverity.Warning) + " warning(s)");
                        tested++;
                    }
                    catch (Exception ex)
                    {
                        failed++;
                        Lines.Add("FAIL FO1 map " + name + ": " + ex.Message);
                    }
                }
                Lines.Add("INFO FO1 maps rewritten and validated: " + tested + ", failed: " + failed);
                Check(failed == 0 && tested == names.Count && tested > 0, "All Fallout 1 maps parse, rewrite byte-stable and validate with no errors (" + tested + " maps)");
                List<ProtoInfo> containers = InventorySorter.ContainerProtos(db);
                Lines.Add("INFO FO1 storage container prototypes found: " + containers.Count + (containers.Count > 0 ? " (default: " + InventorySorter.PickDefaultContainer(db).DisplayLabel + ")" : ""));
                Check(containers.Count > 0 && InventorySorter.PickDefaultContainer(db) != null, "Storage container prototypes are found in the Fallout 1 game data");
                TestGeneratedMaps(db, FalloutGame.Fallout1, "FO1");
            }
        }

        private static void TestGameData(string gameFolder)
        {
            if (string.IsNullOrEmpty(gameFolder) || !Directory.Exists(gameFolder))
            {
                Lines.Add("SKIP game data tests: folder not found: " + gameFolder);
                return;
            }
            using (var vfs = GameFileSystem.Open(gameFolder))
            {
                Lines.Add("INFO Game folder: " + vfs.GameRoot + "; archives: " + vfs.ArchiveSummary + "; Fallout 1: " + vfs.IsFallout1);
                Check(vfs.HasArchives, "Game folder archives open");
                bool hasModsOrder = File.Exists(Path.Combine(vfs.GameRoot, "mods", "mods_order.txt"));
                Lines.Add("INFO mods loaded: " + vfs.ModNames.Count + (vfs.ModNames.Count > 0 ? " (" + vfs.ModSummary + ")" : ""));
                if (hasModsOrder) Check(vfs.ModNames.Count > 0, "Mods from mods/mods_order.txt are loaded (" + vfs.ModNames.Count + ")");
                string engine = GameTestRunner.FindEngine(vfs.GameRoot);
                if (engine != null && GameTestRunner.IsFallout2Engine(engine)) Check(true, "Fallout 2 engine is found for Test in Game (" + engine + ")");
                else Lines.Add("SKIP no Fallout 2 engine in " + vfs.GameRoot + " (found: " + (engine ?? "none") + "); Test in Game is not available there");
                var db = ProtoDatabase.Load(vfs);
                Lines.Add("INFO prototypes loaded: " + db.LoadedFileCount + ", missing: " + db.MissingFileCount + ", scripts: " + db.ScriptNames.Length + ", tiles: " + db.TileNames.Length + ", archives: " + vfs.ArchiveSummary);
                Check(db.LoadedFileCount > 500, "Prototype database loads from the game archives");
                CheckMiscProtosHaveNoScript(db, "");
                Check(db.MissingFileCount == 0, "All prototype files listed in the loaded prototype lists are found");
                Check(db.ScriptNames.Length > 500, "scripts.lst loads from the game archives");
                Check(db.TileNames.Length > 100, "tiles.lst loads from the game archives");
                TestDialogueFiles(vfs);
                if (vfs.ModNames.Any(n => n.Equals("rpu.dat", StringComparison.OrdinalIgnoreCase)))
                {
                    Check(vfs.ListDialogueNames().Count > 802, "Dialogue files from mods are listed (rpu.dat)");
                    if (vfs.ModNames.Any(n => n.Equals("rpu_y_ecco.dat", StringComparison.OrdinalIgnoreCase)))
                    {
                        string[] itemList = ProtoDatabase.SplitLines(vfs.ReadFile("proto/items/items.lst"));
                        int itemLines = itemList.Count(l => l.Trim().Length > 0);
                        Check(itemLines > 596, "Later mods override earlier mods (rpu_y_ecco.dat items.lst has " + itemLines + " entries)");
                    }
                    byte[] modMap = vfs.ReadMapForEdit("ABBASEM.MAP");
                    Check(modMap != null, "A map from the RPU mod archive opens (ABBASEM.MAP)");
                    if (modMap != null) TestRealMap("ABBASEM.MAP", modMap, db);
                }
                TestGeneratedMaps(db, FalloutGame.Fallout2, "");
                List<ProtoInfo> containers = InventorySorter.ContainerProtos(db);
                Lines.Add("INFO storage container prototypes found: " + containers.Count + (containers.Count > 0 ? " (default: " + InventorySorter.PickDefaultContainer(db).DisplayLabel + ")" : ""));
                Check(containers.Count > 0 && InventorySorter.PickDefaultContainer(db) != null, "Storage container prototypes are found in the Fallout 2 game data");
                var names = vfs.ListMapNames();
                Lines.Add("INFO map names found: " + names.Count + " (" + string.Join(", ", names.Take(12).ToArray()) + (names.Count > 12 ? ", ..." : "") + ")");
                Check(names.Count >= 5, "Map names are listed from archives and loose files");

                var wanted = new[] { "ARROYO.MAP", "DENBUS1.MAP", "KLAMATH.MAP", "NCR1.MAP", "VAULT13.MAP", "MODMAIN.MAP", "ARVILLAG.MAP", "KLATOXCV.MAP" };
                foreach (string name in wanted)
                {
                    byte[] source = vfs.ReadMapForEdit(name);
                    if (source == null) { Lines.Add("SKIP map not found: " + name); continue; }
                    TestRealMap(name, source, db);
                }
                int tested = 0, failed = 0, skipped = 0;
                foreach (string name in names)
                {
                    if (tested >= 12) break;
                    if (wanted.Contains(name)) continue;
                    byte[] source = vfs.ReadMapForEdit(name);
                    if (source == null) continue;
                    try
                    {
                        var m = FalloutMapIO.ReadBytes(source, db.SubtypeOf);
                        byte[] written = FalloutMapIO.WriteBytes(m, db.SubtypeOf);
                        ReportSourceMatch(name, source, written, db);
                        var again = FalloutMapIO.ReadBytes(written, db.SubtypeOf);
                        if (m.AllTopLevelObjects().Count() != again.AllTopLevelObjects().Count()) { failed++; Lines.Add("FAIL extra map " + name + ": object count changed"); }
                        else tested++;
                    }
                    catch (Exception ex)
                    {
                        // Loose save maps may use prototypes from mods that are not installed.
                        if (ex.Message.Contains("was not found in the game data")) { skipped++; continue; }
                        failed++;
                        Lines.Add("FAIL extra map " + name + ": " + ex.Message);
                    }
                }
                Lines.Add("INFO extra maps: " + tested + " rewritten, " + skipped + " skipped for missing prototypes");
                Check(failed == 0 && tested >= 12, "Extra sample maps parse and rewrite (" + tested + " tested)");
            }
        }

        private static void TestDialogueFormat()
        {
            var doc = DialogueDocument.CreateNew("testdial");
            doc.Entries.Add(new DialogueEntry { Id = 100, Text = "Hello there." });
            doc.Entries.Add(new DialogueEntry { Id = 200, Sound = "TEST", Text = "Line with, comma and 'quote'." });
            byte[] bytes = doc.WriteBytes();
            string text = Encoding.ASCII.GetString(bytes);
            Check(doc.Name == "TESTDIAL.MSG" && text.Contains("{100}{}{Hello there.}\r\n") && text.Contains("{200}{TEST}{Line with, comma and 'quote'.}\r\n"), "Dialogue file writes the {id}{sound}{text} format");
            var back = DialogueDocument.Read("TESTDIAL.MSG", bytes);
            Check(back.Entries.Count == 2 && back.Entries[0].Id == 100 && back.Entries[0].Text == "Hello there." && back.Entries[1].Sound == "TEST" && back.Entries[1].Text == "Line with, comma and 'quote'.", "Dialogue file parse round-trips ids, sound and text");
            Check(back.WriteBytes().SequenceEqual(bytes), "Dialogue file is byte-stable after read and write");
            var multi = DialogueDocument.Read("WRAP.MSG", Encoding.ASCII.GetBytes("{300}{}{First part\r\nsecond part}\r\n"));
            Check(multi.Entries.Count == 1 && multi.Entries[0].Text == "First part second part", "Dialogue continuation lines join into one message");
            var dup = DialogueDocument.CreateNew("DUP.MSG");
            dup.Entries.Add(new DialogueEntry { Id = 1, Text = "a" });
            dup.Entries.Add(new DialogueEntry { Id = 1, Text = "b" });
            Check(dup.Validate().Any(p => p.Contains("more than once")), "Duplicate dialogue ids are reported");
            string err;
            Check(!DialogueDocument.IsValidName("TOO_LONG_NAME.MSG", out err) && DialogueDocument.IsValidName("DENBUS1.MSG", out err), "Dialogue 8.3 file names are checked");
        }

        private static void TestGameRunnerConfig()
        {
            string temp = Path.Combine(Path.GetTempPath(), "of_runner_test_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            try
            {
                string original = "[Graphics]\r\nMode=0\r\n[Misc]\r\nWorldMapSlots=21\r\n;StartingMap=\r\nVersionString=TEST\r\n[Debugging]\r\nDebugMode=0\r\n";
                File.WriteAllText(GameTestRunner.ConfigPath(temp), original);
                string error;
                Check(GameTestRunner.ApplyStartingMap(temp, "TESTMAP.MAP", out error), "Starting map is written to ddraw.ini");
                string changed = File.ReadAllText(GameTestRunner.ConfigPath(temp));
                Check(changed == "[Graphics]\r\nMode=0\r\n[Misc]\r\nWorldMapSlots=21\r\nStartingMap=TESTMAP.MAP\r\nVersionString=TEST\r\n[Debugging]\r\nDebugMode=0\r\n", "StartingMap replaces the old [Misc] line and keeps other keys");
                Check(GameTestRunner.HasSavedConfig(temp) && File.ReadAllText(GameTestRunner.BackupPath(temp)) == original, "First StartingMap change keeps the original ddraw.ini as a backup");
                GameTestRunner.ApplyStartingMap(temp, "OTHER.MAP", out error);
                Check(File.ReadAllText(GameTestRunner.ConfigPath(temp)).Contains("StartingMap=OTHER.MAP") && File.ReadAllText(GameTestRunner.BackupPath(temp)) == original, "Second StartingMap change keeps the first backup");
                string message;
                Check(GameTestRunner.RestoreConfig(temp, out message) && File.ReadAllText(GameTestRunner.ConfigPath(temp)) == original && !GameTestRunner.HasSavedConfig(temp), "Restore Game Config puts the original ddraw.ini back");
            }
            finally
            {
                if (Directory.Exists(temp)) Directory.Delete(temp, true);
            }
        }

        private static void TestDialogueFiles(GameFileSystem vfs)
        {
            List<string> names = vfs.ListDialogueNames();
            Lines.Add("INFO dialogue files found: " + names.Count);
            Check(names.Count > 100, "Dialogue .MSG names are listed from the game data");
            byte[] raw = names.Count > 0 ? vfs.ReadFile(DialogueDocument.Folder + "/" + names[0].ToLowerInvariant()) : null;
            DialogueDocument doc = DialogueDocument.Read(names.Count > 0 ? names[0] : "NONE.MSG", raw);
            Check(doc.Entries.Count > 0, "A real Fallout 2 dialogue file is read (" + names.Count + " files listed, " + doc.Entries.Count + " lines in " + doc.Name + ")");
            DialogueDocument again = DialogueDocument.Read(doc.Name, doc.WriteBytes());
            bool same = again.Entries.Count == doc.Entries.Count && !doc.Entries.Any(e => e.Text.Contains("#"));
            for (int i = 0; same && i < doc.Entries.Count; i++)
                same = again.Entries[i].Id == doc.Entries[i].Id && again.Entries[i].Sound == doc.Entries[i].Sound && again.Entries[i].Text == doc.Entries[i].Text;
            Check(same, "A real Fallout 2 dialogue file keeps all entries after read and write");
        }

        private static void TestGeneratedMaps(ProtoDatabase db, FalloutGame game, string label)
        {
            foreach (GeneratedMapStyle style in new[] { GeneratedMapStyle.Town, GeneratedMapStyle.Wasteland, GeneratedMapStyle.Cave })
            {
                var p = new MapGeneratorParameters
                {
                    Game = game,
                    Name = "GENTEST.MAP",
                    Seed = 11,
                    Style = style,
                    AreaPercent = 70,
                    ElevationCount = 1,
                    Buildings = 5,
                    SceneryCount = 12,
                    CritterCount = 5,
                    ItemCount = 5
                };
                var map = FalloutMap.CreateNew(p.Name, p.Game);
                string summary = MapGenerator.Generate(map, p, db);
                var issues = MapValidator.Validate(map, CompatibilityOptions.Sfall | CompatibilityOptions.HiResPatch, db, MapEdgeFile.CreateDefault(map));
                ValidationIssue firstError = issues.FirstOrDefault(i => i.Severity == IssueSeverity.Error);
                Check(firstError == null, label + "Generated " + style + " map has no validation errors" + (firstError == null ? "" : ": " + firstError.Message));
                var back = FalloutMapIO.ReadBytes(FalloutMapIO.WriteBytes(map, db.SubtypeOf), db.SubtypeOf);
                bool same = back.AllTopLevelObjects().Count() == map.AllTopLevelObjects().Count() && back.EnteringTile == map.EnteringTile && back.EnteringElevation == 0;
                Check(same, label + "Generated " + style + " map writes and reads back");
                Check(FalloutMapIO.WriteBytes(back, db.SubtypeOf).SequenceEqual(FalloutMapIO.WriteBytes(map, db.SubtypeOf)), label + "Generated " + style + " map is byte-stable after read and write");
                var map2 = FalloutMap.CreateNew(p.Name, p.Game);
                MapGenerator.Generate(map2, p, db);
                Check(FalloutMapIO.WriteBytes(map2, db.SubtypeOf).SequenceEqual(FalloutMapIO.WriteBytes(map, db.SubtypeOf)), label + "Generated " + style + " map is the same for the same seed");
                Lines.Add("INFO " + label + " " + summary);
            }
        }

        private static void TestRealMap(string name, byte[] source, ProtoDatabase db)
        {
            try
            {
                var map = FalloutMapIO.ReadBytes(source, db.SubtypeOf);
                int objCount = map.AllTopLevelObjects().Count();
                byte[] written = FalloutMapIO.WriteBytes(map, db.SubtypeOf);
                var again = FalloutMapIO.ReadBytes(written, db.SubtypeOf);
                bool same = again.Version == map.Version && again.Name == map.Name && again.EnteringTile == map.EnteringTile &&
                            again.EnteringElevation == map.EnteringElevation && again.ScriptIndex == map.ScriptIndex &&
                            again.AllTopLevelObjects().Count() == objCount && again.Tiles[0] != null == (map.Tiles[0] != null);
                for (int i = 0; i < 5; i++) same &= again.Scripts[i].Count == map.Scripts[i].Count;
                bool stable = written.SequenceEqual(FalloutMapIO.WriteBytes(again, db.SubtypeOf));
                ReportSourceMatch(name, source, written, db);
                var issues = MapValidator.Validate(map, CompatibilityOptions.Sfall | CompatibilityOptions.HiResPatch, db, MapEdgeFile.CreateDefault(map));
                int errors = issues.Count(i => i.Severity == IssueSeverity.Error);
                int warnings = issues.Count(i => i.Severity == IssueSeverity.Warning);
                Lines.Add("INFO map " + name + ": v" + map.Version + ", " + objCount + " objects, " + map.PresentElevations().Length + " elevation(s), " + map.ScriptIndex + " map-script, " + errors + " validation error(s), " + warnings + " warning(s)");
                foreach (var issue in issues.Where(i => i.Severity == IssueSeverity.Error).Take(6)) Lines.Add("   ERROR: " + issue.Message);
                Check(same, "Real map " + name + " parses and rewrites");
                Check(stable, "Real map " + name + " is byte-stable after one rewrite");
                Check(errors == 0, "Real map " + name + " validates with no errors");
            }
            catch (Exception ex)
            {
                failures++;
                Lines.Add("FAIL real map " + name + ": " + ex.Message);
            }
        }
    }
}
