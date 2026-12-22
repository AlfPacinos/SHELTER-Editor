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
        private void DrawObjectsTab()
        {
            DrawSelectedObjectInspector();
            GUILayout.Space(6);
            Section("Object palette");
            if (protos == null)
            {
                Box("Load the Fallout game folder to list real prototypes and their names.");
                return;
            }
            DrawProtoButtons(null);
            GUILayout.Space(4);
            Section("Storage container asset");
            Box("A storage container is a Fallout container prototype (Item, subtype Container). It holds items in its inventory. Add one here, or use Pick for placing and click the map.");
            List<ProtoInfo> containerProtos = InventorySorter.ContainerProtos(protos);
            if (containerProtos.Count == 0)
            {
                Box("No container prototype was found in the game data.");
            }
            else
            {
                if (storageProtoIndex < 0 || storageProtoIndex >= containerProtos.Count) storageProtoIndex = Mathf.Max(0, containerProtos.IndexOf(InventorySorter.PickDefaultContainer(protos)));
                string[] containerLabels = containerProtos.Select(c => c.DisplayLabel).ToArray();
                storageProtoIndex = Choice("storageproto", "Storage prototype", storageProtoIndex, containerLabels);
                ProtoInfo chosenContainer = containerProtos[Mathf.Clamp(storageProtoIndex, 0, containerProtos.Count - 1)];
                if (GUILayout.Button(Tip("Add storage container to map"))) AddStorageContainer(chosenContainer);
                if (GUILayout.Button(Tip("Pick for placing"))) { selectedProto = chosenContainer; tool = ToolMode.Object; }
                var storages = map.Objects[activeElevation].Where(o => InventorySorter.IsStorage(o, protos)).ToList();
                if (storages.Count > 0)
                {
                    Mini("Storage containers on elevation " + activeElevation + ":");
                    storageScroll = GUILayout.BeginScrollView(storageScroll, GUILayout.Height(Mathf.Min(96f, storages.Count * 24f + 4f)));
                    MapObject pick = null;
                    foreach (var s in storages)
                    {
                        if (GUILayout.Button(ObjectName(s) + " (id " + s.Id + ", " + s.Inventory.Count + " item(s))", GUILayout.MinWidth(60f))) pick = s;
                    }
                    GUILayout.EndScrollView();
                    if (pick != null)
                    {
                        selectedObject = pick;
                        scriptIndexInput = pick.ScriptIndex.ToString();
                        tool = ToolMode.Select;
                        canvasDirty = true;
                    }
                }
            }
            GUILayout.Space(6);
            protoSearch = TextField("Search", protoSearch);
            protoTypeFilter = Choice("protofilter", "Type", protoTypeFilter, ProtoFilterNames);
            string search = (protoSearch ?? "").Trim().ToLowerInvariant();
            int wantedType = ProtoFilterTypes[Mathf.Clamp(protoTypeFilter, 0, ProtoFilterTypes.Length - 1)];
            var matches = new List<ProtoInfo>();
            foreach (var info in protos.Catalog)
            {
                if (wantedType == StorageFilter)
                {
                    if (!(PidUtil.TypeOf(info.Pid) == (int)ObjectType.Item && info.Subtype == 1)) continue;
                }
                else if (wantedType >= 0 && PidUtil.TypeOf(info.Pid) != wantedType) continue;
                if (search.Length > 0)
                {
                    string hay = (info.Name + " " + info.TypeName + " " + info.SubtypeName + " " + ((uint)info.Pid).ToString("X8") + " " + info.Pid).ToLowerInvariant();
                    if (!hay.Contains(search)) continue;
                }
                matches.Add(info);
            }
            Wrap(matches.Count + " match(es)" + (matches.Count > 150 ? ", showing first 150. Type more to narrow the list." : ". Click one, then click the map."));
            paletteScroll = GUILayout.BeginScrollView(paletteScroll, GUILayout.Height(260));
            ProtoInfo clickedProto = null;
            for (int i = 0; i < matches.Count && i < 150; i++)
            {
                var info = matches[i];
                bool isSelected = selectedProto != null && selectedProto.Pid == info.Pid;
                bool newSelected = GUILayout.Toggle(isSelected, info.DisplayLabel);
                if (newSelected && !isSelected) clickedProto = info;
            }
            GUILayout.EndScrollView();
            if (clickedProto != null)
            {
                selectedProto = clickedProto;
                tool = ToolMode.Object;
            }
            if (selectedProto != null)
            {
                Box("Selected for placement: " + selectedProto.DisplayLabel + "\nFID 0x" + ((uint)selectedProto.Fid).ToString("X8") + ", size " + ProtosSizeText(selectedProto));
                Mini("Placement tool: " + (tool == ToolMode.Object ? "Place object" : ToolNames[(int)tool]));
                if (GUILayout.Button(Tip("Use Place object tool"))) tool = ToolMode.Object;
                DrawProtoButtons(selectedProto);
            }
            if (GUILayout.Button(Tip("New character..."))) { OpenCharacters(); GUIUtility.ExitGUI(); }
        }

        private string ProtosSizeText(ProtoInfo info)
        {
            if (info.Subtype.HasValue && PidUtil.TypeOf(info.Pid) == 0) return PidUtil.ItemSubtypeName(info.Subtype.Value);
            if (info.Subtype.HasValue && PidUtil.TypeOf(info.Pid) == 2) return PidUtil.ScenerySubtypeName(info.Subtype.Value);
            return info.TypeName;
        }

        // ---------- Variables tab ----------

    }
}
