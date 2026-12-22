using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Self tests for furniture that keeps its blockers when walls, caves or its own settings change around it.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestBlockersKeep(ProtoDatabase db, GameArt art, List<BuildingTemplate> styles)
        {
            ProtoInfo table = ByArt(db, art, "ltable1"), locker = ByArt(db, art, "bokcas5");
            BuildingTemplate brick = styles.First(s => s.Family == "brick");
            FalloutMap Fresh() { var m = FalloutMap.CreateNew("KEEP.MAP", FalloutGame.Fallout2); m.EnteringTile = BuildingGeometry.Tile(30, 30); return m; }

            FalloutMap map = Fresh();
            using (var hand = new EditorHand(map, db, art))
            {
                brick.Stamp(map, 0, db, 81, 81, 111, 107);
                HashSet<int> walls = BlockerHexes(map, db);
                hand.Place(table, BuildingGeometry.Tile(97, 97));
                List<int> own = BlockerHexes(map, db).Except(walls).ToList();
                int x = BuildingGeometry.Hx(own[0]), y = BuildingGeometry.Hy(own[0]);
                Check(own.Count > 1 && BuildingMerge.Find(map, 0, db, styles, brick, x, 89, x + 8, 103) == null, "A room drawn across a table inside a house stays a room of its own");
                BuildingMerge m = BuildingMerge.Find(map, 0, db, styles, brick, x, y, 127, 125);
                if (m != null) m.Draw();
                Check(m != null && own.All(BlockerHexes(map, db).Contains) && !map.Objects[0].Any(o => o.ObjectType == ObjectType.Wall && own.Contains(o.Tile)), "Merging buildings puts no wall through a table and leaves its blockers");
            }

            map = Fresh();
            using (var hand = new EditorHand(map, db, art))
            {
                hand.Place(table, BuildingGeometry.Tile(97, 97));
                HashSet<int> own = BlockerHexes(map, db);
                int[] c = { BuildingGeometry.Tile(81, 81), BuildingGeometry.Tile(111, 81), BuildingGeometry.Tile(111, 107), BuildingGeometry.Tile(81, 107) };
                string said = "";
                for (int i = 0; i < 4; i++) said = BuildingTemplates.DrawWall(map, 0, db, brick, c[i], c[(i + 1) % 4]).Message;
                Check(said.Contains("close a building") && own.IsSubsetOf(BlockerHexes(map, db)), "Walls that close around a table leave its blockers (" + said + ")");
            }

            map = Fresh();
            using (var hand = new EditorHand(map, db, art))
            {
                MapObject t = hand.Place(table, BuildingGeometry.Tile(97, 97));
                int count = BlockerHexes(map, db).Count, side = BlockerHexes(map, db).First(h => h != t.Tile);
                Check(hand.Call("ObjectAt", side) == t, "A click on the side of a wide table finds the table, not its blocker");
                // 0x10: the object does not block.
                hand.Set("tileTextKind", 1);
                hand.Type(t, "0x" + ((uint)(t.Flags | 0x10)).ToString("X8"));
                bool open = BlockerHexes(map, db).Count == 0;
                hand.Undo();
                Check(count > 1 && open && BlockerHexes(hand.Map, db).Count == count, "An object that is set to block nothing loses its blockers, and one Undo brings them back");

                // A typed hex and the click that ends it are two steps.
                t = hand.Map.Objects[0].First(o => o.Pid == table.Pid);
                hand.Set("selectedObject", t); hand.Set("tileText", BuildingGeometry.Tile(105, 105).ToString()); hand.Set("tileTextFor", t);
                hand.Call("CommitTileText");
                hand.Set("selectedProto", table); hand.Call("PlaceObjectAt", BuildingGeometry.Tile(61, 61));
                hand.Undo();
                List<MapObject> left = hand.Map.Objects[0].Where(o => o.Pid == table.Pid).ToList();
                Check(left.Count == 1 && left[0].Tile == BuildingGeometry.Tile(105, 105), "Undo after a typed hex and a placed object takes back only the placed one");
            }

            map = Fresh();
            using (var hand = new EditorHand(map, db, art))
            {
                hand.Place(locker, BuildingGeometry.Tile(97, 97));
                string before = Picture(map);
                List<MapObject> staying = SceneryBlockers.Staying(map, 0, db, art);
                foreach (MapObject o in map.Objects[0].Where(o => CaveBrush.Removable(db, o)).ToList()) map.RemoveObject(o);
                int gone = BlockerHexes(map, db).Count;
                SceneryBlockers.BlockAgain(map, staying, db, art);
                Check(staying.Count == 1 && gone == 0 && Picture(map) == before, "A container that stays when a cave is made gets its blockers back");
            }
        }

        /// <summary>Reading the game folder again after new files keeps unsaved world map and quest edits; another folder drops them all.</summary>
        private static void TestReloadKeepsEdits(ProtoDatabase db, GameFileSystem game, string root)
        {
            string saved = PlayerPrefs.GetString("OFFalloutEditor.Play.GameFolder", "");
            try
            {
                using (var hand = new EditorHand(FalloutMap.CreateNew("RELOAD.MAP", FalloutGame.Fallout2), db, new GameArt(game)))
                {
                    var book = new QuestBook();
                    hand.Set("gameFolder", root); hand.Set("worldDirty", true); hand.Set("questsDirty", true); hand.Set("questBook", book);
                    hand.Get<List<string>>("addedGlobals").Add("GVAR_X");
                    hand.Call("ReloadGameFolder");
                    bool kept = hand.Get<bool>("worldDirty") && hand.Get<bool>("questsDirty") && hand.Get<QuestBook>("questBook") == book && hand.Get<List<string>>("addedGlobals").Count == 1;
                    hand.Call("TryLoadGameFolder", root, false);
                    Check(kept && !hand.Get<bool>("worldDirty") && !hand.Get<bool>("questsDirty") && hand.Get<QuestBook>("questBook") == null && hand.Get<List<string>>("addedGlobals").Count == 0, "Adding a character keeps unsaved world map and quest edits; loading a folder starts clean");
                    hand.Get<GameFileSystem>("gameFs")?.Dispose();
                }
            }
            finally { PlayerPrefs.SetString("OFFalloutEditor.Play.GameFolder", saved); }
        }

        /// <summary>The same character in two games, and a game folder that was copied.</summary>
        private static void TestCharacterPlaces(CharacterProject c, SpriteSheet cutter, string root)
        {
            string twin = root + "_b", other = root + "_c";
            try
            {
                foreach (string to in new[] { twin, other })
                {
                    DeleteGameFolder(to);
                    foreach (string f in Directory.GetFiles(root, "*", SearchOption.AllDirectories)) { string t = to + f.Substring(root.Length); Directory.CreateDirectory(Path.GetDirectoryName(t)); File.Copy(f, t); }
                }
                // The third game never had it.
                File.WriteAllText(Path.Combine(other, "data", "art", "critters", "critters.lst"), "hmjmps,0,1\r\n");
                File.WriteAllText(Path.Combine(other, "data", "proto", "critters", "critters.lst"), "00000001.pro\r\n00000001.pro\r\n00000001.pro\r\n00000001.pro\r\n");
                int pid = c.Pid;
                using (GameFileSystem a = GameFileSystem.Open(root), b = GameFileSystem.Open(twin), d = GameFileSystem.Open(other))
                {
                    bool copied = CharacterImport.Find(b, c) == CharacterImport.Standing.Here, fresh = CharacterImport.Find(d, c) == CharacterImport.Standing.New;
                    CharacterImport.Write(d, ProtoDatabase.Load(d), c, SetOf(c, cutter));
                    bool moved = c.Pid != pid && CharacterImport.Find(d, c) == CharacterImport.Standing.Here && CharacterImport.Find(a, c) == CharacterImport.Standing.Here;
                    CharacterProject back = CharacterProject.FromState(c.State(), c);
                    CharacterImport.Write(a, ProtoDatabase.Load(a), back, SetOf(back, cutter));
                    Check(copied && fresh && moved && back.Pid == pid && back.Places().Count == 2, "A character can be in two games and be updated in both; a copied game folder is recognised");
                }
            }
            finally { DeleteGameFolder(twin); DeleteGameFolder(other); }
        }
    }
}
