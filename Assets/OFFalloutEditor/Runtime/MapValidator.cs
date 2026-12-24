using System;
using System.Collections.Generic;
using System.Linq;

namespace OFFalloutEditor
{
    public enum IssueSeverity
    {
        Info,
        Warning,
        Error
    }

    public sealed class ValidationIssue
    {
        public IssueSeverity Severity;
        public string Category;
        public string Message;
        /// <summary>The thing it is about, which may lie in an inventory, and the object on the map that shows where.</summary>
        public MapObject Object, Owner;
        /// <summary>All objects on the map it is about, when one message speaks of many.</summary>
        public List<MapObject> Places;
        /// <summary>The hex to show when there is no object; -1 for none.</summary>
        public int Tile = -1, Elevation;
        /// <summary>What many issues of this kind are called together, with {0} for how many. Null: the message stands alone.</summary>
        public string Many;
        public MapFix Fix;
        public MapHelp Help;

        public override string ToString()
        {
            return Severity.ToString().ToUpperInvariant() + " [" + Category + "] " + Message;
        }
    }

    /// <summary>Checks the rules the original engine relies on before a map is allowed to save.</summary>
    public static class MapValidator
    {
        public static List<ValidationIssue> Validate(FalloutMap map, CompatibilityOptions compat, ProtoDatabase protos = null, IList<EdgeBlock> edges = null)
        {
            var issues = new List<ValidationIssue>();
            ValidationIssue add(IssueSeverity sev, string cat, string msg, MapFix fix = MapFix.None)
            {
                issues.Add(new ValidationIssue { Severity = sev, Category = cat, Message = msg, Fix = fix });
                return issues[issues.Count - 1];
            }
            if (map == null)
            {
                add(IssueSeverity.Error, "Map", "No map is loaded.");
                return issues;
            }

            // Free ground is only known with the game folder.
            MapFix start = protos == null ? MapFix.None : MapFix.Start, place = protos == null ? MapFix.None : MapFix.Place;
            if (map.Version != 19 && map.Version != 20) add(IssueSeverity.Error, "Header", "Version must be 19 (Fallout 1) or 20 (Fallout 2).");
            if (!MapNaming.IsValidMapName(map.Name, out string nameError)) add(IssueSeverity.Error, "Header", nameError, MapFix.Name);
            if (map.EnteringTile < 0 || map.EnteringTile >= MapConstants.HexCount) add(IssueSeverity.Error, "Header", "Entering tile must be 0 to 39999.", start);
            if (map.EnteringElevation < 0 || map.EnteringElevation > 2) add(IssueSeverity.Error, "Header", "Entering elevation must be 0, 1 or 2.", start);
            else if (!map.HasElevation(map.EnteringElevation)) add(IssueSeverity.Error, "Header", "Entering elevation " + map.EnteringElevation + " is not present in the map.", start);
            if (map.EnteringRotation < 0 || map.EnteringRotation > 5) add(IssueSeverity.Error, "Header", "Entering rotation must be 0 to 5.", MapFix.StartTurn);
            if (map.ScriptIndex < 0) add(IssueSeverity.Error, "Header", "Map script index cannot be negative. Use 0 for no map script.", MapFix.MapScript);
            if (map.MapIndex < 0) add(IssueSeverity.Warning, "Header", "Map index is negative. The game accepts this, but world map travel needs a valid index in maps.txt.");
            if (map.IsSavedState) add(IssueSeverity.Warning, "Header", "This file has the saved-game flag. Saving writes a clean map and clears that flag.");
            if (map.IgnoredTrailingBytes > 0) add(IssueSeverity.Warning, "Header", "The file has " + map.IgnoredTrailingBytes + " extra bytes after the object section. The editor ignores them and removes them on save.");
            if (map.GlobalVars.Count > 100000 || map.LocalVars.Count > 100000) add(IssueSeverity.Error, "Header", "Variable arrays are unreasonably large.");
            if (map.PresentElevations().Length == 0) add(IssueSeverity.Error, "Header", "A map needs at least one elevation.");

            for (int e = 0; e < MapConstants.ElevationCount; e++)
            {
                if (map.Tiles[e] != null && map.Tiles[e].Length != MapConstants.SquareCount)
                    add(IssueSeverity.Error, "Tiles", "Elevation " + e + " does not have exactly 10000 tile squares.");
                if (map.Tiles[e] == null && map.Objects[e].Any(o => (o.Flags & MapConstants.ObjectNoSave) == 0))
                    add(IssueSeverity.Error, "Objects", "Elevation " + e + " is absent, but it has objects. Enable the elevation or delete/move the objects.", MapFix.Level);
            }

            var ids = new Dictionary<int, MapObject>();
            var topLevel = new HashSet<MapObject>();
            foreach (var list in map.Objects)
            {
                foreach (var obj in list) topLevel.Add(obj);
            }
            int zeroIdCount = 0;
            var scriptSids = new HashSet<int>();
            foreach (var list in map.Scripts)
            {
                foreach (var rec in list) scriptSids.Add(rec.Sid);
            }
            bool haveScriptList = protos != null && protos.ScriptNames.Length > 0;

            MapObject owner = null;
            foreach (var obj in map.AllObjectsRecursive())
            {
                bool nested = !topLevel.Contains(obj);
                if (!nested) owner = obj;
                void On(IssueSeverity sev, string cat, string msg, string many, MapFix fix = MapFix.None)
                {
                    issues.Add(new ValidationIssue { Severity = sev, Category = cat, Message = msg, Many = many, Fix = fix, Object = obj, Owner = owner });
                }
                bool noSave = (obj.Flags & MapConstants.ObjectNoSave) != 0;
                string who = "Object " + obj.Id + " (PID 0x" + ((uint)obj.Pid).ToString("X8") + ")";
                if (obj.Id < 0 || obj.Id >= MapConstants.PlayerObjectId)
                    On(IssueSeverity.Error, "Objects", who + ": id must be below 18000 (ids from 18000 belong to the player and party) and not negative.", "{0} objects have a negative id or one that belongs to the player and the party.", MapFix.Id);
                if (obj.Id == 0)
                {
                    // Original and modded maps often have objects without an id; the game accepts them.
                    zeroIdCount++;
                }
                else if (ids.TryGetValue(obj.Id, out MapObject first))
                    On(IssueSeverity.Info, "Objects", who + ": duplicate id, also used by object with PID 0x" + ((uint)first.Pid).ToString("X8") + ". Some original maps reuse ids; new objects get unique ids.", "{0} objects have the id of another object. Almost all maps of the game have this too, and the game accepts it.", MapFix.Id);
                else ids[obj.Id] = obj;

                if (!PidUtil.IsKnownObjectPid(obj.Pid))
                    On(IssueSeverity.Error, "Objects", who + ": invalid prototype PID. The high byte must be an object type 0..5 and the low part must not be zero.", "{0} objects have a number that is no prototype.");
                if (obj.Rotation < 0 || obj.Rotation > 5) On(IssueSeverity.Error, "Objects", who + ": rotation must be 0 to 5.", "{0} objects have a direction that does not exist.", MapFix.Turn);
                if (!nested)
                {
                    if (obj.Tile < 0 || obj.Tile >= MapConstants.HexCount) On(IssueSeverity.Error, "Objects", who + ": top-level objects need a tile from 0 to 39999.", "{0} objects lie outside the map.", place);
                    if (noSave) On(IssueSeverity.Warning, "Objects", who + " has the No Save flag and will not be written.", "{0} objects have the No Save flag and will not be written.");
                }
                else if (obj.Tile != -1)
                {
                    On(IssueSeverity.Warning, "Inventory", who + ": inventory items normally have tile -1.", "{0} items in inventories have a place on the map.", MapFix.Stored);
                }

                if (obj.Sid != -1)
                {
                    int stype = PidUtil.ScriptTypeOfSid(obj.Sid);
                    if (stype < 0 || stype > 4) On(IssueSeverity.Error, "Scripts", who + ": script id has an invalid script type.", "{0} objects have a script id of an unknown type.", MapFix.Script);
                    else if (stype != 1 && stype != 2 && !scriptSids.Contains(obj.Sid))
                        On(IssueSeverity.Error, "Scripts", who + ": script id 0x" + ((uint)obj.Sid).ToString("X8") + " has no record in the map script lists.", "{0} objects have a script id with no record in the map.", MapFix.Script);
                }
                if (obj.ScriptIndex < -1) On(IssueSeverity.Error, "Scripts", who + ": script index must be -1 or a scripts.lst line.", "{0} objects have a negative script number.");
                else if (haveScriptList && obj.ScriptIndex >= protos.ScriptNames.Length)
                    On(IssueSeverity.Error, "Scripts", who + " uses scripts.lst line " + obj.ScriptIndex + ", but the list has only " + protos.ScriptNames.Length + " lines.", "{0} objects use a script line that is not in scripts.lst.");

                int? subtype = null;
                int type = PidUtil.TypeOf(obj.Pid);
                if (protos != null)
                {
                    if (protos.TryGet(obj.Pid, out ProtoInfo proto))
                    {
                        subtype = proto.Subtype;
                    }
                    else
                    {
                        On(IssueSeverity.Error, "Objects", who + ": prototype was not found in the loaded game data.", "{0} objects have a prototype that the game data does not have.");
                    }
                }
                else if (type == (int)ObjectType.Item || type == (int)ObjectType.Scenery)
                {
                    On(IssueSeverity.Warning, "Objects", who + ": load the game folder to check item and scenery subtypes.", "{0} objects need the game folder to be checked.");
                }

                if ((type != (int)ObjectType.Item && type != (int)ObjectType.Scenery) || subtype.HasValue)
                {
                    int expected = ObjectLayouts.WordCount(obj.Pid, subtype, map.Version);
                    if (obj.Data == null || obj.Data.Length != expected)
                        On(IssueSeverity.Error, "Objects", who + ": has " + (obj.Data == null ? 0 : obj.Data.Length) + " data words, but its type needs " + expected + ".", "{0} objects have the wrong number of data words.");
                }

                // Deeper checks for objects that lead somewhere or carry a value.
                // LAYOUT-DEPENDENT: the data indices below come from the Fallout map object layout
                // (see ObjectLayouts). If that layout changes, update these indices.
                if (protos != null && obj.Data != null)
                {
                    if (PidUtil.IsExitGrid(obj.Pid) && obj.Data.Length >= 3)
                    {
                        // Exit grid layout: [0] = type, [1] = map, [2] = dest tile, [3] = dest elevation, [4] = dest rotation.
                        int destTile = obj.Data[2];
                        // A destination tile of -1 means "leads nowhere" (handled by What is missing), not a broken value.
                        if (destTile != -1 && (destTile < 0 || destTile >= MapConstants.HexCount))
                            On(IssueSeverity.Warning, "Objects",
                                who + ": exit grid leads to tile " + destTile + ", which is outside the map.",
                                "{0} exit grids lead outside the map.", MapFix.ExitGrid);
                        if (destTile != -1 && obj.Data.Length >= 4 && (obj.Data[3] < 0 || obj.Data[3] > 2))
                            On(IssueSeverity.Warning, "Objects",
                                who + ": exit grid leads to elevation " + obj.Data[3] + ", which does not exist.",
                                "{0} exit grids lead to a missing elevation.", MapFix.ExitGrid);
                        if (destTile != -1 && obj.Data.Length >= 5 && (obj.Data[4] < 0 || obj.Data[4] > 5))
                            On(IssueSeverity.Warning, "Objects",
                                who + ": exit grid leads to rotation " + obj.Data[4] + ", which does not exist.",
                                "{0} exit grids lead to a bad rotation.", MapFix.ExitGrid);
                    }
                    // Critter layout: hit points are data word 8 (0-based). See ObjectLayouts.
                    if (type == (int)ObjectType.Critter && obj.Data.Length >= 9 && obj.Data[8] < 0)
                        On(IssueSeverity.Warning, "Objects",
                            who + ": hit points are negative (" + obj.Data[8] + ").",
                            "{0} critters have negative hit points.", MapFix.CritterHp);
                }

                if (obj.InventoryPointer != 0)
                    On(IssueSeverity.Info, "Objects", who + ": inventory pointer placeholder is not zero.", "{0} objects have an inventory pointer that is not zero. The game accepts this.", MapFix.Pointer);

                foreach (var entry in obj.Inventory)
                {
                    if (entry.Item == null) { On(IssueSeverity.Error, "Inventory", who + ": has a null inventory entry.", "{0} objects have a broken entry in their inventory.", MapFix.Broken); continue; }
                    if (entry.Quantity <= 0) On(IssueSeverity.Warning, "Inventory", who + ": inventory item " + entry.Item.Id + " has quantity " + entry.Quantity + ".", "{0} inventory entries have a quantity of 0 or less.", MapFix.Quantity);
                    if (PidUtil.TypeOf(entry.Item.Pid) != (int)ObjectType.Item)
                        On(IssueSeverity.Error, "Inventory", who + ": inventory contains PID 0x" + ((uint)entry.Item.Pid).ToString("X8") + ", which is not an item.", "{0} inventories hold something that is not an item.");
                }
            }

            if (zeroIdCount > 0)
                add(IssueSeverity.Info, "Objects", zeroIdCount + " object(s) have object id 0. The game accepts this and the editor keeps these ids. New objects get unique ids from 1.");

            for (int listIndex = 0; listIndex < map.Scripts.Length; listIndex++)
            {
                var seenSids = new HashSet<int>();
                foreach (var rec in map.Scripts[listIndex])
                {
                    int type = PidUtil.ScriptTypeOfSid(rec.Sid);
                    if (type != listIndex) add(IssueSeverity.Error, "Scripts", "Script 0x" + ((uint)rec.Sid).ToString("X8") + " is in the wrong list. Its type must be " + listIndex + ".");
                    if (!seenSids.Add(rec.Sid)) add(IssueSeverity.Error, "Scripts", "Duplicate script id 0x" + ((uint)rec.Sid).ToString("X8") + ".");
                    if (rec.Index < 0) add(IssueSeverity.Error, "Scripts", "Script 0x" + ((uint)rec.Sid).ToString("X8") + " has a negative scripts.lst index.");
                    else if (protos != null && protos.ScriptNames.Length > 0 && rec.Index >= protos.ScriptNames.Length)
                        add(IssueSeverity.Error, "Scripts", "Script 0x" + ((uint)rec.Sid).ToString("X8") + " uses scripts.lst line " + rec.Index + ", but the list has only " + protos.ScriptNames.Length + " lines.");
                }
            }

            if (haveScriptList && map.ScriptIndex > 0 && map.ScriptIndex - 1 >= protos.ScriptNames.Length)
                add(IssueSeverity.Error, "Scripts", "Map script index " + map.ScriptIndex + " is past the end of scripts.lst (" + protos.ScriptNames.Length + " lines). It is 1-based; use 0 for no map script.");

            // Entering tile must be inside the view-centre box the original engine accepts.
            int hx = map.EnteringTile % MapConstants.HexWidth;
            int hy = map.EnteringTile / MapConstants.HexWidth;
            if (map.EnteringTile >= 0 && map.EnteringTile < MapConstants.HexCount && (hx < 44 || hx > 156 || hy < 45 || hy > 154))
            {
                ValidationIssue near = add(IssueSeverity.Warning, "Header", "Entering tile (" + hx + ", " + hy + ") is near the map edge. Some engines may clamp the starting view.");
                near.Tile = map.EnteringTile;
                near.Elevation = map.EnteringElevation;
            }

            AddPlayChecks(map, protos, issues);
            if ((compat & CompatibilityOptions.Sfall) != 0)
            {
                add(IssueSeverity.Info, "Sfall", "Sfall uses the standard MAP format. No extra map fields are needed. This file is Sfall-compatible.");
            }
            if ((compat & CompatibilityOptions.HiResPatch) != 0)
            {
                var present = map.PresentElevations();
                if (edges == null) add(IssueSeverity.Warning, "Hi-Res Patch", "No edge data is set. Saving will create default .edg edges for all elevations.", MapFix.Edges);
                else
                {
                    foreach (int e in present)
                    {
                        var b = edges.FirstOrDefault(x => x.Elevation == e);
                        if (b == null) { add(IssueSeverity.Warning, "Hi-Res Patch", "No edge block for elevation " + e + ". Saving will add default edges.", MapFix.Edges); continue; }
                        if (!ValidHex(b.Left) || !ValidHex(b.Top) || !ValidHex(b.Right) || !ValidHex(b.Bottom))
                            add(IssueSeverity.Error, "Hi-Res Patch", "Edge block for elevation " + e + " must use hex tile numbers from 0 to 39999.", MapFix.Edges);
                    }
                }
                add(IssueSeverity.Info, "Hi-Res Patch", "Saving writes a .edg edge file next to the .MAP. Install it in the same maps folder as the map.");
            }

            int errors = issues.Count(i => i.Severity == IssueSeverity.Error);
            int warnings = issues.Count(i => i.Severity == IssueSeverity.Warning);
            add(IssueSeverity.Info, "Summary", errors + " error(s), " + warnings + " warning(s).");
            return issues;
        }

        /// <summary>Things the game loads without a word but the player runs into: places nobody can reach, and art the map cannot name.</summary>
        private static void AddPlayChecks(FalloutMap map, ProtoDatabase protos, List<ValidationIssue> issues)
        {
            int e = map.EnteringElevation;
            ValidationIssue add(IssueSeverity sev, string cat, string msg)
            {
                issues.Add(new ValidationIssue { Severity = sev, Category = cat, Message = msg, Tile = map.EnteringTile, Elevation = e });
                return issues[issues.Count - 1];
            }
            // Scenery, walls and items have nothing in the bits after the art number, so anything there is a number that ran over.
            var tooHigh = map.Objects.SelectMany(l => l).Where(o => (o.ObjectType == ObjectType.Scenery || o.ObjectType == ObjectType.Wall || o.ObjectType == ObjectType.Item) && (o.Fid & 0x00FFF000) != 0).ToList();
            if (tooHigh.Count > 0) add(IssueSeverity.Warning, "Art", tooHigh.Count + " object(s) use art past line " + MapConstants.ArtLimit + " of its .lst file. The game cannot show it. Move that art up in the list. First at hex " + tooHigh[0].Tile + ".").Places = tooHigh;
            MapReach.Result r = MapReach.Check(map, protos);
            if (r == null) return;
            if (r.StartBlocked) { add(IssueSeverity.Warning, "Walking", "The player starts on a blocked hex (" + map.EnteringTile + ") and cannot move. Use Set entrance on free ground.").Fix = MapFix.Start; return; }
            if (r.Exits > 0 && r.ExitsReached == 0) add(IssueSeverity.Warning, "Walking", "The player cannot walk to any exit grid from the start. This is right only if a script, stairs or a ladder leads out.").Help = MapHelp.Entrance;
            if (r.CrittersCutOff > 0) add(IssueSeverity.Info, "Walking", r.CrittersCutOff + " of " + r.Critters + " critters cannot be reached on foot from the start, even through doors. First at hex " + string.Join(", ", r.CutOffAt) + ".").Places = r.CutOff;
        }

        private static bool ValidHex(int tile)
        {
            return tile >= 0 && tile < MapConstants.HexCount;
        }
    }
}
