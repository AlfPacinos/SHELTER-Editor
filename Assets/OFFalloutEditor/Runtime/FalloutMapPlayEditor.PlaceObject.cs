using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private void AddStorageContainer(ProtoInfo proto)
        {
            if (map == null || proto == null) return;
            if (!map.HasElevation(activeElevation))
            {
                map.EnsureElevation(activeElevation);
                MapEdgeFile.EnsureBlocks(edges, map);
            }
            int tile = FindFreeTileNearEntrance();
            try
            {
                MapObject obj = MapObjectFactory.CreateFromProto(map, proto, tile, activeElevation, 0, true);
                obj.InventoryCapacity = Math.Max(obj.InventoryCapacity, 10);
                map.Objects[activeElevation].Add(obj);
                int blockers = AddBlockersFor(obj);
                selectedObject = obj;
                scriptIndexInput = obj.ScriptIndex.ToString();
                tool = ToolMode.Select;
                MarkDirtyAs("Place object");
                statusMessage = "Added storage container " + ObjectName(obj) + " (id " + obj.Id + ") at hex " + tile + ", elevation " + activeElevation + ". Select it on the map to add items." + AddedBlockers(blockers);
            }
            catch (Exception ex)
            {
                ShowMessage("Could not add storage container", ex.Message);
            }
        }

        private int FindFreeTileNearEntrance()
        {
            int hx = map.EnteringTile % MapConstants.HexWidth;
            int hy = map.EnteringTile / MapConstants.HexWidth;
            // Not right beside the start: its blockers would crowd the player.
            for (int radius = 3; radius <= 12; radius++)
            {
                for (int dy = -radius; dy <= radius; dy++)
                {
                    for (int dx = -radius; dx <= radius; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != radius) continue;
                        int x = hx + dx, y = hy + dy;
                        if (x < 0 || x >= MapConstants.HexWidth || y < 0 || y >= MapConstants.HexHeight) continue;
                        int tile = y * MapConstants.HexWidth + x;
                        if (map.FindObjectByTile(activeElevation, tile) == null) return tile;
                    }
                }
            }
            return map.EnteringTile;
        }

        /// <summary>A door needs a hex people can walk on: the blocker that walls put there goes.</summary>
        private int ClearDoorway(int tile)
        {
            ProtoInfo blocker = WallBlockers.FindBlockerProto(protos);
            if (blocker == null) return 0;
            List<MapObject> gone = map.Objects[activeElevation].Where(o => o.Tile == tile && o.Pid == blocker.Pid).ToList();
            foreach (MapObject b in gone) map.RemoveObject(b);
            return gone.Count;
        }

        /// <summary>True when a real object stands on this hex; blockers alone do not count.</summary>
        private bool Occupied(int elevation, int tile)
        {
            return map.Objects[elevation].Any(o => o.Tile == tile && !BuildingTemplate.IsBlocker(protos, o.Pid));
        }

        private int FindFreeTileNear(int start, int elevation = -1)
        {
            if (elevation < 0) elevation = activeElevation;
            if (start < 0 || start >= MapConstants.HexCount) start = map.EnteringTile;
            if (!Occupied(elevation, start)) return start;
            int sx = start % MapConstants.HexWidth, sy = start / MapConstants.HexWidth;
            for (int r = 1; r <= 8; r++)
            {
                for (int dy = -r; dy <= r; dy++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r) continue;
                        int x = sx + dx, y = sy + dy;
                        if (x < 0 || x >= MapConstants.HexWidth || y < 0 || y >= MapConstants.HexHeight) continue;
                        int t = y * MapConstants.HexWidth + x;
                        if (!Occupied(elevation, t)) return t;
                    }
                }
            }
            return start;
        }

        private void DuplicateSelectedObject()
        {
            if (map == null) return;
            var source = selectedObjects.Count > 0 ? selectedObjects.ToList() : (selectedObject != null ? new List<MapObject> { selectedObject } : null);
            if (source == null || source.Count == 0) return;
            // Blockers come with the objects they belong to, and are copied only when nothing else is selected.
            if (source.Any(o => !BuildingTemplate.IsBlocker(protos, o.Pid))) source.RemoveAll(o => BuildingTemplate.IsBlocker(protos, o.Pid));
            StartMapStep();
            int blockers = 0;
            var made = new List<MapObject>();
            foreach (MapObject o in source)
            {
                if (!map.HasElevation(o.Elevation)) map.EnsureElevation(o.Elevation);
                MapObject c = map.DuplicateObject(o); // The copy and what it carries get script records of their own.
                c.Elevation = o.Elevation;
                c.Tile = FindFreeTileNear(o.Tile, o.Elevation);
                map.Objects[c.Elevation].Add(c);
                made.Add(c);
                blockers += AddBlockersFor(c);
            }
            selectedObjects.Clear();
            selectedObjects.AddRange(made);
            selectedObject = made.Count > 0 ? made[made.Count - 1] : null;
            if (selectedObject != null) scriptIndexInput = selectedObject.ScriptIndex.ToString();
            MarkDirtyAs("Place object");
            statusMessage = "Duplicated " + made.Count + " object(s)." + AddedBlockers(blockers);
            canvasDirty = true;
        }

        private void PlaceObjectAt(int tile)
        {
            if (selectedProto == null)
            {
                tool = ToolMode.Select;
                statusMessage = "Pick an object in the Objects tab first.";
                pendingTab = SideTab.Objects;
                hasPendingTab = true;
                return;
            }
            if (!map.HasElevation(activeElevation))
            {
                map.EnsureElevation(activeElevation);
                MapEdgeFile.EnsureBlocks(edges, map);
            }
            try
            {
                MapObject obj = MapObjectFactory.CreateFromProto(map, selectedProto, tile, activeElevation, placeRotation, true);
                int cleared = BuildingTemplate.IsDoor(protos, obj.Pid) ? ClearDoorway(tile) : 0;
                map.Objects[activeElevation].Add(obj);
                int blockers = AddBlockersFor(obj);
                selectedObject = obj;
                scriptIndexInput = obj.ScriptIndex.ToString();
                MarkDirtyAs("Place object");
                RememberUsed(PaletteKind.Object, selectedProto.Pid);
                canvas.Idle.PlayNow(obj);
                statusMessage = "Placed " + ObjectName(obj) + " (id " + obj.Id + ") at hex " + tile + ", elevation " + activeElevation + ", rotation " + placeRotation + "."
                    + AddedBlockers(blockers) + (cleared > 0 ? " Took away the blocker that closed the doorway." : "");
            }
            catch (Exception ex)
            {
                ShowMessage("Could not place object", ex.Message);
            }
        }
    }
}
