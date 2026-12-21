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
        private void DrawObjectsTab()
        {
            DrawSelectedObjectInspector();
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Object palette", EditorStyles.boldLabel);
            if (protos == null)
            {
                EditorGUILayout.HelpBox("Load the Fallout game folder to list real prototypes and their names.", MessageType.Warning);
                return;
            }
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Storage container asset", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("A storage container is a Fallout container prototype (Item, subtype Container). It holds items in its inventory. Add one here, or use Pick for placing and click the map.", MessageType.None);
            List<ProtoInfo> containerProtos = InventorySorter.ContainerProtos(protos);
            if (containerProtos.Count == 0)
            {
                EditorGUILayout.HelpBox("No container prototype was found in the game data.", MessageType.Warning);
            }
            else
            {
                if (storageProtoIndex < 0 || storageProtoIndex >= containerProtos.Count) storageProtoIndex = Mathf.Max(0, containerProtos.IndexOf(InventorySorter.PickDefaultContainer(protos)));
                string[] containerLabels = containerProtos.Select(c => c.DisplayLabel).ToArray();
                storageProtoIndex = EditorGUILayout.Popup("Storage prototype", storageProtoIndex, containerLabels);
                ProtoInfo chosenContainer = containerProtos[Mathf.Clamp(storageProtoIndex, 0, containerProtos.Count - 1)];
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Add storage container to map")) AddStorageContainer(chosenContainer);
                if (GUILayout.Button("Pick for placing", GUILayout.Width(112))) { selectedProto = chosenContainer; tool = ToolMode.Object; }
                GUILayout.EndHorizontal();
                var storages = map.Objects[activeElevation].Where(o => InventorySorter.IsStorage(o, protos)).ToList();
                if (storages.Count > 0)
                {
                    GUILayout.Label("Storage containers on elevation " + activeElevation + ":", EditorStyles.miniLabel);
                    storageScroll = GUILayout.BeginScrollView(storageScroll, GUILayout.Height(Mathf.Min(96f, storages.Count * 20f + 4f)));
                    foreach (var s in storages)
                    {
                        if (GUILayout.Button(ObjectName(s) + " (id " + s.Id + ", " + s.Inventory.Count + " item(s))", EditorStyles.miniButton))
                        {
                            selectedObject = s;
                            scriptIndexInput = s.ScriptIndex.ToString();
                            tool = ToolMode.Select;
                            canvasDirty = true;
                        }
                    }
                    GUILayout.EndScrollView();
                }
            }
            EditorGUILayout.Space();
            protoSearch = EditorGUILayout.TextField("Search", protoSearch);
            protoTypeFilter = EditorGUILayout.Popup("Type", protoTypeFilter, ProtoFilterNames);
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
            GUILayout.Label(matches.Count + " match(es)" + (matches.Count > 150 ? ", showing first 150. Type more to narrow the list." : ". Click one, then click the map."), EditorStyles.wordWrappedMiniLabel);
            paletteScroll = GUILayout.BeginScrollView(paletteScroll, GUILayout.Height(260));
            for (int i = 0; i < matches.Count && i < 150; i++)
            {
                var info = matches[i];
                bool isSelected = selectedProto != null && selectedProto.Pid == info.Pid;
                bool newSelected = GUILayout.Toggle(isSelected, info.DisplayLabel, EditorStyles.miniButton);
                if (newSelected && !isSelected)
                {
                    selectedProto = info;
                    tool = ToolMode.Object;
                }
            }
            GUILayout.EndScrollView();
            if (selectedProto != null)
            {
                EditorGUILayout.HelpBox("Selected for placement: " + selectedProto.DisplayLabel + "\nFID 0x" + ((uint)selectedProto.Fid).ToString("X8") + ", size " + ProtosSizeText(selectedProto), MessageType.None);
                EditorGUILayout.LabelField("Placement tool", (tool == ToolMode.Object ? "Place object" : ToolNames[(int)tool]));
                if (GUILayout.Button("Use Place object tool")) tool = ToolMode.Object;
            }
        }

        private string ProtosSizeText(ProtoInfo info)
        {
            if (info.Subtype.HasValue && PidUtil.TypeOf(info.Pid) == 0) return PidUtil.ItemSubtypeName(info.Subtype.Value);
            if (info.Subtype.HasValue && PidUtil.TypeOf(info.Pid) == 2) return PidUtil.ScenerySubtypeName(info.Subtype.Value);
            return info.TypeName;
        }

    }
}
