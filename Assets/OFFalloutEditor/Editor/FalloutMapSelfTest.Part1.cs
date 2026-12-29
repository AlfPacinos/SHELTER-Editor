using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace OFFalloutEditor
{
    public static partial class FalloutMapSelfTest
    {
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
                TestFoldPersistence();
                TestUserManual();
                TestExtras();
                TestCanvasControls();
                TestPerformanceCaches();
                TestFixes();
                TestMapFixBatch();
                TestSpritesAndWalls();
                TestIdle(Environment.GetEnvironmentVariable("OF_FALLOUT_GAME") ?? "D:/Games/Fallout 2");
                TestGameRootOfMap();
                TestRoadBrush(Environment.GetEnvironmentVariable("OF_FALLOUT_GAME") ?? "D:/Games/Fallout 2");
                TestHelpAndTips();
                TestShapes(Environment.GetEnvironmentVariable("OF_FALLOUT_GAME") ?? "D:/Games/Fallout 2");
                TestDialogueDesigner(Environment.GetEnvironmentVariable("OF_FALLOUT_GAME") ?? "D:/Games/Fallout 2");
                TestDialogueExtras(Environment.GetEnvironmentVariable("OF_FALLOUT_GAME") ?? "D:/Games/Fallout 2");
                TestDialogueScript();
                TestDialogueTerms();
                TestFollower(Environment.GetEnvironmentVariable("OF_FALLOUT_GAME") ?? "D:/Games/Fallout 2");
                TestUses(Environment.GetEnvironmentVariable("OF_FALLOUT_GAME") ?? "D:/Games/Fallout 2");
                TestEncounterPlanner(Environment.GetEnvironmentVariable("OF_FALLOUT_GAME") ?? "D:/Games/Fallout 2");
                TestTestStart();
                TestTutorial(Environment.GetEnvironmentVariable("OF_FALLOUT_GAME") ?? "D:/Games/Fallout 2");
                TestUnpackedGame(Environment.GetEnvironmentVariable("OF_FALLOUT_GAME") ?? "D:/Games/Fallout 2");
                TestShop();
                TestContentsAndTabs(Environment.GetEnvironmentVariable("OF_FALLOUT_GAME") ?? "D:/Games/Fallout 2");
                TestDay();
                TestProjectImport();
                TestStoryScreen();
                TestPerks();
                TestPracticeModels();
                TestContinue(Environment.GetEnvironmentVariable("OF_FALLOUT_GAME") ?? "D:/Games/Fallout 2");
                TestProjects(Environment.GetEnvironmentVariable("OF_FALLOUT_GAME") ?? "D:/Games/Fallout 2");
                TestEncounters(Environment.GetEnvironmentVariable("OF_FALLOUT_GAME") ?? "D:/Games/Fallout 2");
                TestModCheck(Environment.GetEnvironmentVariable("OF_FALLOUT_GAME") ?? "D:/Games/Fallout 2");
                TestGameDialogues(Environment.GetEnvironmentVariable("OF_FALLOUT_GAME") ?? "D:/Games/Fallout 2");
                TestPatch(Environment.GetEnvironmentVariable("OF_FALLOUT_GAME") ?? "D:/Games/Fallout 2");
                TestBuildings(Environment.GetEnvironmentVariable("OF_FALLOUT_GAME") ?? "D:/Games/Fallout 2");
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
            UnityEngine.Debug.Log("S.H.E.L.T.E.R. self test:\n" + string.Join("\n", Lines.ToArray()));
            if (failures > 0) throw new Exception("S.H.E.L.T.E.R. self test failed: " + failures + " failure(s). See " + reportPath);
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
            Check(issues.Any(i => i.Severity == IssueSeverity.Info && i.Message.Contains("duplicate id")), "Duplicate object ids are reported");
        }
    }
}
