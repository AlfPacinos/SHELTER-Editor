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
        private void DrawSelectedObjectInspector()
        {
            if (selectedObjects.Count > 1)
            {
                Box(selectedObjects.Count + " objects selected. Rotate or delete them all.");
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(Tip("Rotate all selected")))
                {
                    RotateSelected();
                }
                if (GUILayout.Button(Tip("Delete all selected"))) { DeleteSelectedObjects(); GUIUtility.ExitGUI(); }
                GUILayout.EndHorizontal();
                return;
            }
            if (selectedObject == null)
            {
                Box("No object selected. Use the Select tool and click a marker, or pick one from the object list.");
                return;
            }
            if (!map.AllTopLevelObjects().Contains(selectedObject)) { selectedObject = null; return; }

            Section("Selected: " + ObjectName(selectedObject));
            Mini("Object ID / PID: " + selectedObject.Id + " / 0x" + ((uint)selectedObject.Pid).ToString("X8"));
            DrawProtoOfObject(selectedObject);
            DrawTypedField(TypedTile, "Tile", "Object tile", selectedObject.Tile.ToString(System.Globalization.CultureInfo.InvariantCulture));
            int newRotation = Choice("objrot", "Rotation", Mathf.Clamp(selectedObject.Rotation, 0, 5), MapConstants.RotationNames);
            if (newRotation != selectedObject.Rotation) ChangeWithBlockers(selectedObject, () => selectedObject.Rotation = newRotation);
            int newFrame = IntField("Frame", selectedObject.Frame);
            if (newFrame != selectedObject.Frame) { selectedObject.Frame = newFrame; MarkDirtyAs("Object setting"); }

            DrawTypedField(TypedFlags, "Flags (hex)", "Flags (hex)", "0x" + ((uint)selectedObject.Flags).ToString("X8"));
            DrawTypedField(TypedArt, "Art FID (hex)", "Art FID (hex)", "0x" + ((uint)selectedObject.Fid).ToString("X8"));
            int newLightDist = IntField("Light distance", selectedObject.LightDistance);
            if (newLightDist != selectedObject.LightDistance) { selectedObject.LightDistance = Mathf.Clamp(newLightDist, 0, 8); MarkDirtyAs("Object setting"); }
            int newLightInt = IntField("Light intensity", selectedObject.LightIntensity);
            if (newLightInt != selectedObject.LightIntensity) { selectedObject.LightIntensity = newLightInt; MarkDirtyAs("Object setting"); }

            GUILayout.Space(6);
            if (Section("object.typedata", "Type data"))
            {
            DrawLinkInspector(selectedObject);
            if (selectedObject.Data != null)
            {
                int? subtype = protos == null ? (int?)null : protos.SubtypeOf(selectedObject.Pid);
                string[] labels = ObjectLayouts.Labels(selectedObject.Pid, subtype, map.Version);
                for (int i = 0; i < labels.Length; i++)
                {
                    int value = i < selectedObject.Data.Length ? selectedObject.Data[i] : 0;
                    int newValue = labels[i] == "Destination built tile" ? DrawPlace(value) : IntField(labels[i], value);
                    if (newValue == value) continue;
                    if (i < selectedObject.Data.Length) { selectedObject.Data[i] = newValue; MarkDirtyAs("Object setting"); }
                }
                if (labels.Length == 0) Mini("No type data words.");
                if (labels.Contains("Destination built tile")) Mini("Hex -1: leads nowhere yet. Map 0 (stairs: -1): a place on this map.");
            }

            }
            GUILayout.Space(6);
            if (Section("object.script", "Script"))
            {
            scriptIndexInput = TextField("scripts.lst line (-1 = none)", scriptIndexInput);
            if (selectedObject.ScriptIndex >= 0 && protos != null)
            {
                string sn = protos.ScriptName(selectedObject.ScriptIndex);
                if (sn != null) Mini("Script: " + sn + ".int");
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(Tip("Apply script")))
            {
                int idx;
                if (!int.TryParse(scriptIndexInput.Trim(), out idx) || idx < -1)
                    statusMessage = "Script index must be -1 or a scripts.lst line number.";
                else
                {
                    SetObjectScript(selectedObject, idx);
                    statusMessage = idx < 0 ? "Script removed from object " + selectedObject.Id + "." : "Script line " + idx + " assigned to object " + selectedObject.Id + ".";
                }
            }
            if (GUILayout.Button(Tip("Remove script"))) { SetObjectScript(selectedObject, -1); scriptIndexInput = "-1"; }
            GUILayout.EndHorizontal();
            Mini("Script SID: " + (selectedObject.Sid == -1 ? "none" : "0x" + ((uint)selectedObject.Sid).ToString("X8")));
            if (selectedObject.ObjectType == ObjectType.Critter) DrawCritterHead(selectedObject);
            DrawUsesButton(selectedObject);
            DrawDayButton(selectedObject);

            }
            GUILayout.Space(6);
            bool holder = InventorySorter.CanHold(selectedObject, protos);
            bool isStorage = InventorySorter.IsStorage(selectedObject, protos);
            if (Section("object.inventory", (isStorage ? "Storage inventory" : "Inventory") + " (" + selectedObject.Inventory.Count + ") on object " + selectedObject.Id))
            {
            if (holder) Mini(InventoryTotals(selectedObject));
            if (holder && GUILayout.Button(Tip("Contents..."))) { OpenContents(new Vector2(40f, 40f)); GUIUtility.ExitGUI(); }
            List<MapObject> storageTargets = map.AllTopLevelObjects()
                .Where(o => o != selectedObject && InventorySorter.IsStorage(o, protos))
                .OrderBy(o => o.Id).ToList();
            if (transferTarget == null || !storageTargets.Contains(transferTarget)) transferTarget = storageTargets.Count > 0 ? storageTargets[0] : null;
            int removeIndex = -1;
            for (int i = 0; i < selectedObject.Inventory.Count; i++)
            {
                var entry = selectedObject.Inventory[i];
                GUILayout.BeginHorizontal();
                int qty = Mathf.Max(1, IntBox(entry.Quantity));
                if (qty != entry.Quantity) { entry.Quantity = qty; MarkDirtyAs("Inventory"); }
                GUILayout.Label(ObjectName(entry.Item) + "  " + WeightText(entry.Item.Pid, entry.Quantity), miniStyle);
                GUILayout.FlexibleSpace();
                bool moved = false;
                if (transferTarget != null && holder)
                {
                    if (GUILayout.Button(Tip("Move"), GUILayout.Width(53)))
                    {
                        moved = InventorySorter.MoveItem(map, protos, selectedObject, transferTarget, i, entry.Quantity);
                        if (moved) statusMessage = "Moved " + entry.Quantity + " x " + ObjectName(entry.Item) + " to " + ObjectName(transferTarget) + " (id " + transferTarget.Id + ").";
                    }
                }
                if (GUILayout.Button(Tip("Remove"), GUILayout.Width(66))) removeIndex = i;
                GUILayout.EndHorizontal();
                if (moved || removeIndex >= 0)
                {
                    if (removeIndex >= 0)
                    {
                        map.DetachScriptsRecursive(selectedObject.Inventory[removeIndex].Item);
                        selectedObject.Inventory.RemoveAt(removeIndex);
                    }
                    MarkDirtyAs("Inventory");
                    GUIUtility.ExitGUI();
                    break;
                }
            }
            if (holder) DrawAddItemSearch(selectedObject);
            if (holder)
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(Tip("Sort inventory")))
                {
                    int merged = InventorySorter.Sort(selectedObject, protos);
                    MarkDirtyAs("Inventory");
                    statusMessage = "Sorted " + selectedObject.Inventory.Count + " stack(s) on object " + selectedObject.Id + (merged > 0 ? ", merged " + merged + " stack(s)." : ".");
                }
                if (isStorage && GUILayout.Button(Tip("Collect loose items")))
                {
                    int collected = InventorySorter.CollectLooseItems(map, protos, selectedObject);
                    MarkDirtyAs("Inventory");
                    statusMessage = collected == 0 ? "No loose items on elevation " + selectedObject.Elevation + " to collect." : "Collected " + collected + " loose item(s) into storage object " + selectedObject.Id + " and sorted the inventory.";
                }
                GUILayout.EndHorizontal();
            }
            if (isStorage) Wrap("Storage container: it holds items in its inventory. Loose items on the same elevation can be collected here.");
            if (holder && selectedObject.Inventory.Count > 0)
            {
                if (storageTargets.Count == 0)
                {
                    Wrap("Add a storage container to move items between objects.");
                }
                else
                {
                    string[] targetNames = storageTargets.Select(o => ObjectName(o) + " (id " + o.Id + ", elev " + o.Elevation + ", " + o.Inventory.Count + " item(s))").ToArray();
                    int targetIndex = Mathf.Max(0, storageTargets.IndexOf(transferTarget));
                    int newIndex = Choice("storagetarget", "Storage target", targetIndex, targetNames);
                    if (newIndex >= 0 && newIndex < storageTargets.Count) transferTarget = storageTargets[newIndex];
                    if (GUILayout.Button(Tip("Move all to storage")))
                    {
                        int moved = InventorySorter.MoveAll(map, protos, selectedObject, transferTarget);
                        if (moved > 0)
                        {
                            MarkDirtyAs("Inventory");
                            statusMessage = "Moved " + moved + " stack(s) to storage object " + transferTarget.Id + ".";
                        }
                    }
                }
            }
            if (holder && selectedProto != null && PidUtil.TypeOf(selectedProto.Pid) == (int)ObjectType.Item)
            {
                inventoryQuantity = Mathf.Max(1, IntField("Quantity", inventoryQuantity));
                bool isCritter = selectedObject.ObjectType == ObjectType.Critter;
                if (isCritter) inventoryEquip = Choice("equip", "Equip", Mathf.Clamp(inventoryEquip, 0, 3), EquipNames);
                if (GUILayout.Button(Tip("Add " + selectedProto.Name + " to inventory", "Add to inventory")))
                {
                    MapObjectFactory.AddInventoryItem(map, selectedObject, selectedProto, inventoryQuantity, isCritter ? inventoryEquip : 0);
                    MarkDirtyAs("Inventory");
                    statusMessage = "Added " + inventoryQuantity + " x " + selectedProto.Name + " to object " + selectedObject.Id + ".";
                }
            }
            else if (holder)
            {
                Wrap("Pick an item in the palette below to add it to this object.");
            }

            }
            if (GUILayout.Button(Tip("Delete selected object"))) DeleteSelectedObject();
        }

        private static bool TryParseHex(string text, out uint value)
        {
            string cleaned = (text ?? "").Trim();
            if (cleaned.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) cleaned = cleaned.Substring(2);
            return uint.TryParse(cleaned, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
        }

        private void SetObjectScript(MapObject obj, int newIndex)
        {
            if (obj == null) return;
            if (newIndex < 0)
            {
                map.DetachObjectScript(obj);
            }
            else
            {
                var record = obj.Sid == -1 ? null : map.FindScriptBySid(obj.Sid);
                if (record != null)
                {
                    record.Index = newIndex;
                    record.OwnerId = obj.Id;
                    obj.ScriptIndex = newIndex;
                }
                else
                {
                    map.AttachObjectScript(obj, newIndex, obj.ObjectType == ObjectType.Critter ? (int?)ScriptType.Critter : (int?)ScriptType.Item);
                }
            }
            scriptIndexInput = obj.ScriptIndex.ToString();
            MarkDirtyAs("Object script");
        }

        /// <summary>
        /// Keeps the list of selected objects true: Undo, another map or a tool that picks one object change the selection
        /// without knowing the list, and an object that is gone must not be edited any more.
        /// </summary>
        private void SyncSelection()
        {
            if (map == null || selectedObject == null) { selectedObjects.Clear(); return; }
            if (!selectedObjects.Contains(selectedObject)) { selectedObjects.Clear(); selectedObjects.Add(selectedObject); }
            else if (selectedObjects.Count > 1)
                selectedObjects.RemoveAll(o => o != selectedObject && (!map.HasElevation(o.Elevation) || !map.Objects[o.Elevation].Contains(o)));
        }

        private void RotateSelected()
        {
            if (selectedObjects.Count == 1)
            {
                MapObject one = selectedObjects[0];
                ChangeWithBlockers(one, () => one.Rotation = (one.Rotation + 1) % 6);
                return;
            }
            StartMapStep();
            var owned = new List<(MapObject Owner, List<MapObject> Blockers)>();
            if (autoWallBlockers && protos != null)
                foreach (MapObject o in selectedObjects.Where(o => !BuildingTemplate.IsBlocker(protos, o.Pid)).ToList())
                {
                    List<MapObject> its = SceneryBlockers.Of(map, o, protos, canvas.Art, out _);
                    foreach (MapObject b in its) map.RemoveObject(b);
                    owned.Add((o, its));
                }
            foreach (MapObject o in selectedObjects) o.Rotation = (o.Rotation + 1) % 6;
            foreach (var pair in owned) SceneryBlockers.PutAgain(map, pair.Owner, protos, canvas.Art, pair.Blockers);
            blockersFor = default;
            MarkDirtyAs("Object edit");
            statusMessage = "Rotated " + selectedObjects.Count + " object(s).";
        }

        private void DeleteSelectedObjects()
        {
            if (selectedObjects.Count == 0) return;
            StartMapStep();
            int count = selectedObjects.Count;
            foreach (MapObject victim in selectedObjects.ToList())
            {
                selectedObject = victim;
                RemoveBlockersOf(victim);
                map.RemoveObject(victim);
            }
            selectedObject = null;
            selectedObjects.Clear();
            MarkDirtyAs("Delete objects");
            statusMessage = count + " object(s) deleted.";
        }

        private void DeleteSelectedObject()
        {
            if (selectedObject == null) return;
            MapObject victim = selectedObject;
            selectedObject = null;
            string blockers = RemoveBlockersOf(victim);
            map.RemoveObject(victim);
            MarkDirtyAs("Delete object");
            statusMessage = "Object " + victim.Id + " deleted." + blockers;
        }

        private string ObjectName(MapObject obj)
        {
            if (obj == null) return "(null)";
            ProtoInfo p;
            if (protos != null && protos.TryGet(obj.Pid, out p)) return p.Name;
            return PidUtil.TypeName(obj.Pid) + " 0x" + ((uint)obj.Pid).ToString("X8");
        }

    }
}
