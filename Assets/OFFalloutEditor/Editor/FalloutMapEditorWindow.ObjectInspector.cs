using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace OFFalloutEditor
{
    public sealed partial class FalloutMapEditorWindow : EditorWindow
    {
        private void DrawSelectedObjectInspector()
        {
            if (selectedObject == null)
            {
                EditorGUILayout.HelpBox("No object selected. Use the Select tool and click a marker, or pick one from the object list.", MessageType.Info);
                return;
            }
            if (!map.AllTopLevelObjects().Contains(selectedObject)) { selectedObject = null; return; }

            string name = ObjectName(selectedObject);
            EditorGUILayout.LabelField("Selected: " + name, EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Object ID / PID", selectedObject.Id + " / 0x" + ((uint)selectedObject.Pid).ToString("X8"));
            int newTile = EditorGUILayout.IntField("Tile", selectedObject.Tile);
            if (newTile != selectedObject.Tile) { selectedObject.Tile = Mathf.Clamp(newTile, 0, MapConstants.HexCount - 1); MarkDirty(); }
            int newRotation = EditorGUILayout.Popup("Rotation", Mathf.Clamp(selectedObject.Rotation, 0, 5), MapConstants.RotationNames);
            if (newRotation != selectedObject.Rotation) { selectedObject.Rotation = newRotation; MarkDirty(); }
            int newFrame = EditorGUILayout.IntField("Frame", selectedObject.Frame);
            if (newFrame != selectedObject.Frame) { selectedObject.Frame = newFrame; MarkDirty(); }

            string flagsHex = EditorGUILayout.TextField("Flags (hex)", "0x" + ((uint)selectedObject.Flags).ToString("X8"));
            uint parsed;
            if (TryParseHex(flagsHex, out parsed) && unchecked((int)parsed) != selectedObject.Flags)
            {
                selectedObject.Flags = unchecked((int)parsed);
                MarkDirty();
            }
            string fidHex = EditorGUILayout.TextField("Art FID (hex)", "0x" + ((uint)selectedObject.Fid).ToString("X8"));
            if (TryParseHex(fidHex, out parsed) && unchecked((int)parsed) != selectedObject.Fid)
            {
                selectedObject.Fid = unchecked((int)parsed);
                MarkDirty();
            }
            int newLightDist = EditorGUILayout.IntField("Light distance", selectedObject.LightDistance);
            if (newLightDist != selectedObject.LightDistance) { selectedObject.LightDistance = Mathf.Clamp(newLightDist, 0, 8); MarkDirty(); }
            int newLightInt = EditorGUILayout.IntField("Light intensity", selectedObject.LightIntensity);
            if (newLightInt != selectedObject.LightIntensity) { selectedObject.LightIntensity = newLightInt; MarkDirty(); }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Type data", EditorStyles.boldLabel);
            if (selectedObject.Data != null)
            {
                int? subtype = protos == null ? (int?)null : protos.SubtypeOf(selectedObject.Pid);
                string[] labels = ObjectLayouts.Labels(selectedObject.Pid, subtype, map.Version);
                for (int i = 0; i < labels.Length; i++)
                {
                    int value = i < selectedObject.Data.Length ? selectedObject.Data[i] : 0;
                    int newValue = EditorGUILayout.IntField(labels[i], value);
                    if (newValue == value) continue;
                    if (i < selectedObject.Data.Length) { selectedObject.Data[i] = newValue; MarkDirty(); }
                }
                if (labels.Length == 0) GUILayout.Label("No type data words.", EditorStyles.miniLabel);
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Script", EditorStyles.boldLabel);
            scriptIndexInput = EditorGUILayout.TextField(new GUIContent("scripts.lst line", "0-based scripts.lst line, or -1 for no script."), scriptIndexInput);
            if (selectedObject.ScriptIndex >= 0 && protos != null)
            {
                string sn = protos.ScriptName(selectedObject.ScriptIndex);
                if (sn != null) GUILayout.Label("Script: " + sn + ".int", EditorStyles.miniLabel);
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Apply script"))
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
            if (GUILayout.Button("Remove script")) { SetObjectScript(selectedObject, -1); scriptIndexInput = "-1"; }
            GUILayout.EndHorizontal();
            GUILayout.Label("Script SID: " + (selectedObject.Sid == -1 ? "none" : "0x" + ((uint)selectedObject.Sid).ToString("X8")), EditorStyles.miniLabel);

            EditorGUILayout.Space();
            bool holder = InventorySorter.CanHold(selectedObject, protos);
            bool isStorage = InventorySorter.IsStorage(selectedObject, protos);
            EditorGUILayout.LabelField((isStorage ? "Storage inventory" : "Inventory") + " (" + selectedObject.Inventory.Count + ") on object " + selectedObject.Id, EditorStyles.boldLabel);
            List<MapObject> storageTargets = map.AllTopLevelObjects()
                .Where(o => o != selectedObject && InventorySorter.IsStorage(o, protos))
                .OrderBy(o => o.Id).ToList();
            if (transferTarget == null || !storageTargets.Contains(transferTarget)) transferTarget = storageTargets.Count > 0 ? storageTargets[0] : null;
            int removeIndex = -1;
            for (int i = 0; i < selectedObject.Inventory.Count; i++)
            {
                var entry = selectedObject.Inventory[i];
                GUILayout.BeginHorizontal();
                GUILayout.Label(entry.Quantity + " x " + ObjectName(entry.Item), EditorStyles.miniLabel);
                GUILayout.FlexibleSpace();
                bool moved = false;
                if (transferTarget != null && holder)
                {
                    if (GUILayout.Button(new GUIContent("Move", "Move this stack to the storage target selected below."), EditorStyles.miniButton, GUILayout.Width(46)))
                    {
                        moved = InventorySorter.MoveItem(map, protos, selectedObject, transferTarget, i, entry.Quantity);
                        if (moved) statusMessage = "Moved " + entry.Quantity + " x " + ObjectName(entry.Item) + " to " + ObjectName(transferTarget) + " (id " + transferTarget.Id + ").";
                    }
                }
                if (GUILayout.Button("Remove", EditorStyles.miniButton, GUILayout.Width(58))) removeIndex = i;
                GUILayout.EndHorizontal();
                if (moved || removeIndex >= 0)
                {
                    if (removeIndex >= 0)
                    {
                        map.DetachScriptsRecursive(selectedObject.Inventory[removeIndex].Item);
                        selectedObject.Inventory.RemoveAt(removeIndex);
                    }
                    MarkDirty();
                    break;
                }
            }
            if (holder)
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Sort inventory", EditorStyles.miniButton))
                {
                    int merged = InventorySorter.Sort(selectedObject, protos);
                    MarkDirty();
                    statusMessage = "Sorted " + selectedObject.Inventory.Count + " stack(s) on object " + selectedObject.Id + (merged > 0 ? ", merged " + merged + " stack(s)." : ".");
                }
                if (isStorage && GUILayout.Button("Collect loose items", EditorStyles.miniButton))
                {
                    int collected = InventorySorter.CollectLooseItems(map, protos, selectedObject);
                    MarkDirty();
                    statusMessage = collected == 0 ? "No loose items on elevation " + selectedObject.Elevation + " to collect." : "Collected " + collected + " loose item(s) into storage object " + selectedObject.Id + " and sorted the inventory.";
                }
                GUILayout.EndHorizontal();
            }
            if (isStorage) GUILayout.Label("Storage container: it holds items in its inventory. Loose items on the same elevation can be collected here.", EditorStyles.wordWrappedMiniLabel);
            if (holder && selectedObject.Inventory.Count > 0)
            {
                if (storageTargets.Count == 0)
                {
                    GUILayout.Label("Add a storage container to move items between objects.", EditorStyles.wordWrappedMiniLabel);
                }
                else
                {
                    string[] targetNames = storageTargets.Select(o => ObjectName(o) + " (id " + o.Id + ", elev " + o.Elevation + ", " + o.Inventory.Count + " item(s))").ToArray();
                    int targetIndex = Mathf.Max(0, storageTargets.IndexOf(transferTarget));
                    int newIndex = EditorGUILayout.Popup("Storage target", targetIndex, targetNames);
                    if (newIndex >= 0 && newIndex < storageTargets.Count) transferTarget = storageTargets[newIndex];
                    if (GUILayout.Button("Move all to storage"))
                    {
                        int moved = InventorySorter.MoveAll(map, protos, selectedObject, transferTarget);
                        if (moved > 0)
                        {
                            MarkDirty();
                            statusMessage = "Moved " + moved + " stack(s) to storage object " + transferTarget.Id + ".";
                        }
                    }
                }
            }
            if (holder && selectedProto != null && PidUtil.TypeOf(selectedProto.Pid) == (int)ObjectType.Item)
            {
                inventoryQuantity = Mathf.Max(1, EditorGUILayout.IntField("Quantity", inventoryQuantity));
                bool isCritter = selectedObject.ObjectType == ObjectType.Critter;
                if (isCritter) inventoryEquip = EditorGUILayout.Popup("Equip", Mathf.Clamp(inventoryEquip, 0, 3), EquipNames);
                if (GUILayout.Button("Add " + selectedProto.Name + " to inventory"))
                {
                    MapObjectFactory.AddInventoryItem(map, selectedObject, selectedProto, inventoryQuantity, isCritter ? inventoryEquip : 0);
                    MarkDirty();
                    statusMessage = "Added " + inventoryQuantity + " x " + selectedProto.Name + " to object " + selectedObject.Id + ".";
                }
            }
            else if (holder)
            {
                GUILayout.Label("Pick an item in the palette below to add it to this object.", EditorStyles.wordWrappedMiniLabel);
            }

            if (GUILayout.Button("Delete selected object")) DeleteSelectedObject();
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
            MarkDirty();
        }

        private void DeleteSelectedObject()
        {
            if (selectedObject == null) return;
            MapObject victim = selectedObject;
            selectedObject = null;
            map.RemoveObject(victim);
            MarkDirty();
            statusMessage = "Object " + victim.Id + " deleted.";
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
