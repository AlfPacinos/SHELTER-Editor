using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace OFFalloutEditor
{
    public static partial class FalloutMapGuiTest
    {
        /// <summary>Learns styles, draws a building by drag on a new map, and adds a door.</summary>
        private static void DrawBuildingInPlayMode()
        {
            var play = UnityEngine.Object.FindAnyObjectByType<FalloutMapPlayEditor>();
            if (play == null) return;
            var styles = (System.Collections.Generic.List<BuildingTemplate>)Get(play, "buildingStyles");
            Check(styles != null && styles.Count >= 5, "The Buildings strip finds house styles in the game maps (" + (styles == null ? 0 : styles.Count) + ")");
            if (styles == null || styles.Count == 0) return;
            Call(play, "CreateMap", FalloutGame.Fallout2);
            BuildingTemplate style = styles.FirstOrDefault(s => s.Family == "adobe" && s.Doors.Any(d => d.Side == 1)) ?? styles.FirstOrDefault(s => s.Doors.Any(d => d.Side == 1)) ?? styles[0];
            Call(play, "PickBuildingStyle", style);
            Check(Get(play, "tool").ToString() == "Building", "Picking a style selects the Draw building tool");
            Call(play, "BeginBuildDrag", BuildingGeometry.Tile(90, 92));
            Call(play, "UpdateBuildDrag", BuildingGeometry.Tile(108, 106));
            Call(play, "FinishBuildDrag");
            var map = (FalloutMap)Get(play, "map");
            int walls = map.Objects[0].Count(o => o.ObjectType == ObjectType.Wall);
            int roofs = Enumerable.Range(0, MapConstants.SquareCount).Count(i => ((map.Tiles[0][i] >> 16) & 0xFFF) > 1);
            Check(walls > 20 && roofs > 5, "Dragging draws a closed building with " + walls + " walls and " + roofs + " roof squares: " + Get(play, "statusMessage"));
            ((MapHistory)Get(play, "history")).BreakGroup();
            Call(play, "CommitPendingEdit");
            ((MapHistory)Get(play, "history")).BreakGroup();
            SetEnum(play, "tool", "Door");
            int front = map.Objects[0].Where(o => o.ObjectType == ObjectType.Wall).Max(o => BuildingGeometry.Hy(o.Tile));
            var protos = (ProtoDatabase)Get(play, "protos");
            int doorsBefore = map.Objects[0].Count(o => BuildingTemplate.IsDoor(protos, o.Pid));
            Call(play, "ClickDoorOrWindow", BuildingGeometry.Tile(99, front));
            map = (FalloutMap)Get(play, "map");
            Check(map.Objects[0].Count(o => BuildingTemplate.IsDoor(protos, o.Pid)) > doorsBefore, "Add door puts a door with its frame in the front wall: " + Get(play, "statusMessage"));
            Call(play, "CommitPendingEdit");
            ((MapCanvasView)Get(play, "canvas")).RequestFit();
            Set(play, "canvasDirty", true);
        }

        /// <summary>Picks a wide wall in the sprite strip, rotates, places it and checks the blocking hexes.</summary>
        private static void PlaceWallFromStrip()
        {
            var play = UnityEngine.Object.FindAnyObjectByType<FalloutMapPlayEditor>();
            if (play == null) return;
            var canvas = (MapCanvasView)Get(play, "canvas");
            var map = (FalloutMap)Get(play, "map");
            SetEnum(play, "stripCategory", "Walls");
            Call(play, "RefreshStripList");
            var walls = (System.Collections.Generic.List<ProtoInfo>)Get(play, "stripProtos");
            Check(walls.Count > 0, "The sprite strip lists wall sprites (" + walls.Count + ")");
            int pick = walls.FindIndex(p => { var f = canvas.Art.GetObjectFrame(p.Fid, 0, 0); return f != null && WallBlockers.WantsBlockers(p) && WallBlockers.CoveredHexes(f, 20100).Count >= 2; });
            Check(pick >= 0, "A wide wall sprite is in the strip");
            if (pick < 0) return;
            Call(play, "PickStripEntry", pick);
            ProtoInfo chosen = (ProtoInfo)Get(play, "selectedProto");
            Check(chosen != null && chosen.Pid == walls[pick].Pid && Get(play, "tool").ToString() == "Object", "Clicking a strip sprite picks it for placing (" + walls[pick].Name + ")");
            int rotation = (int)Get(play, "placeRotation");
            Call(play, "RotatePlacement");
            Check((int)Get(play, "placeRotation") == (rotation + 1) % 6, "Rotate turns the object to place");
            Set(play, "placeRotation", 0);
            int tile = Enumerable.Range(0, MapConstants.HexCount).Select(i => (i * 7919) % MapConstants.HexCount)
                .First(t => t % MapConstants.HexWidth > 20 && t % MapConstants.HexWidth < 180 && t / MapConstants.HexWidth > 20 && t / MapConstants.HexWidth < 180
                    && WallBlockers.CoveredHexes(canvas.Art.GetObjectFrame(chosen.Fid, 0, 0), t).All(h => map.FindObjectByTile(0, h) == null));
            int before = map.Objects[0].Count;
            Set(play, "activeElevation", 0);
            Call(play, "PlaceObjectAt", tile);
            var placed = map.Objects[0].Skip(before).ToList();
            int expected = WallBlockers.CoveredHexes(canvas.Art.GetObjectFrame(chosen.Fid, 0, 0), tile).Count;
            Check(placed.Count == expected && placed.Count(o => o.ObjectType == ObjectType.Wall) == 1 && placed.Where(o => o.ObjectType != ObjectType.Wall).All(o => o.ObjectType == ObjectType.Scenery),
                "Placing a wide wall adds its blocking hexes (" + (placed.Count - 1) + " added): " + Get(play, "statusMessage"));
            int door = walls.FindIndex(p => (p.Name ?? "").ToLowerInvariant().Contains("door"));
            if (door >= 0)
            {
                Call(play, "PickStripEntry", door);
                int doorTile = tile + 8 * MapConstants.HexWidth;
                before = map.Objects[0].Count;
                Call(play, "PlaceObjectAt", doorTile);
                Check(map.Objects[0].Count == before + 1, "Placing a doorway adds no blocking hexes, so the way stays open (" + walls[door].Name + ")");
            }
        }
    }
}
