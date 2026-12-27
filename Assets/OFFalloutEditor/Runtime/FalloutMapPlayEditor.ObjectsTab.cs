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
        private readonly ProtoPalette objectsPalette = new ProtoPalette();
        private ProtoDatabase objectsContainersFor;
        private List<ProtoInfo> objectsContainers;
        private string[] objectsContainerLabels;
        private string objectListSearch = "";
        private bool objectListAllElevations;
        private int objectListFilter;
        private Vector2 objectListScroll;
        private int objectListPicks;
        private const int ObjectListMost = 200;

        /// <summary>The container list is made the first time the storage section is open, and kept for the loaded game data.</summary>
        private List<ProtoInfo> ObjectContainers()
        {
            if (!ReferenceEquals(objectsContainersFor, protos))
            {
                objectsContainersFor = protos;
                objectsContainers = InventorySorter.ContainerProtos(protos);
                objectsContainerLabels = objectsContainers.Select(c => c.DisplayLabel).ToArray();
            }
            return objectsContainers;
        }

        private void DrawObjectsTab()
        {
            DrawSelectedObjectInspector();
            GUILayout.Space(6);
            DrawObjectList();
            GUILayout.Space(6);
            Section("Object palette");
            if (protos == null)
            {
                Box("Load the Fallout game folder to list real prototypes and their names.");
                return;
            }
            if (Section("objects.storage", "Storage container asset"))
            {
            Box("A storage container is a Fallout container prototype (Item, subtype Container). It holds items in its inventory. Add one here, or use Pick for placing and click the map.");
            List<ProtoInfo> containerProtos = ObjectContainers();
            if (containerProtos.Count == 0)
            {
                Box("No container prototype was found in the game data.");
            }
            else
            {
                if (storageProtoIndex < 0 || storageProtoIndex >= containerProtos.Count)
                    storageProtoIndex = Mathf.Max(0, containerProtos.IndexOf(InventorySorter.PickDefaultContainer(protos)));
                string[] containerLabels = objectsContainerLabels;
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
            }
            GUILayout.Space(6);
            protoSearch = TextField("Search", protoSearch);
            protoTypeFilter = Choice("protofilter", "Type", protoTypeFilter, ProtoFilterNames);
            string search = protoSearch;
            int wantedType = ProtoFilterTypes[Mathf.Clamp(protoTypeFilter, 0, ProtoFilterTypes.Length - 1)];
            IReadOnlyList<ProtoInfo> matches = objectsPalette.Matches(protos, search, wantedType);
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

        private void DrawObjectList()
        {
            if (!Section("objects.list", "Objects on this elevation")) return;
            if (map == null || !map.HasElevation(activeElevation)) { Box("This elevation is not present."); return; }
            objectListSearch = TextField("Find object", objectListSearch);
            objectListFilter = Choice("objectlistfilter", "Object type", objectListFilter, MapObjectList.FilterNames);
            objectListAllElevations = GUILayout.Toggle(objectListAllElevations, Tip("All elevations"));
            int type = MapObjectList.FilterTypes[Mathf.Clamp(objectListFilter, 0, MapObjectList.FilterTypes.Length - 1)];
            MapObject pinned = !objectListAllElevations && selectedObject != null && selectedObject.Elevation == activeElevation
                && map.Objects[activeElevation].Contains(selectedObject) ? selectedObject : null;
            List<MapObject> found = new List<MapObject>();
            int total = 0;
            if (objectListAllElevations)
            {
                foreach (int elev in map.PresentElevations())
                {
                    List<MapObject> part = MapObjectList.Filter(map, elev, protos, type, objectListSearch, null, out int partTotal);
                    total += partTotal;
                    found.AddRange(part);
                }
            }
            else
            {
                found = MapObjectList.Filter(map, activeElevation, protos, type, objectListSearch, pinned, out total);
            }
            string elevText = objectListAllElevations ? "all elevations" : "elevation " + activeElevation;
            Wrap(total + (total == 1 ? " object matches" : " objects match")
                + " on " + elevText
                + (pinned != null ? " (selected shown at top)" : "")
                + (total > ObjectListMost ? ", showing first " + ObjectListMost : "")
                + ". Click a row to select it.");
            if (total == 0 && pinned == null)
                Mini(objectListSearch.Trim().Length > 0 || objectListFilter > 0 ? "No objects match this filter. Try another type or search."
                    : "No objects here. Use Place object to add one.");
            MapObject pick = null;
            objectListScroll = GUILayout.BeginScrollView(objectListScroll, GUILayout.Height(180f));
            if (pinned != null && GUILayout.Button("Selected: " + ObjectRowLabel(pinned), accentStyleButton, GUILayout.MinWidth(60f))) pick = pinned;
            for (int i = 0; i < found.Count && i < ObjectListMost; i++)
            {
                string label = ObjectRowLabel(found[i]);
                if (objectListAllElevations) label = "[Elev " + found[i].Elevation + "] " + label;
                if (GUILayout.Button(label, GUILayout.MinWidth(60f))) pick = found[i];
            }
            GUILayout.EndScrollView();
            if (pick != null) SelectFromObjectList(pick);
        }

        private string ObjectRowLabel(MapObject o)
        {
            return ObjectName(o) + "  #" + o.Id + "  hex " + o.Tile;
        }

        private void SelectFromObjectList(MapObject o)
        {
            if (o == null) return;
            tool = ToolMode.Select;
            selectedObject = o;
            selectedObjects.Clear();
            selectedObjects.Add(o);
            if (map != null && map.HasElevation(o.Elevation)) activeElevation = o.Elevation;
            scriptIndexInput = o.ScriptIndex.ToString();
            canvas.CenterOnHex(o.Tile);
            canvasDirty = true;
            objectListPicks++;
            statusMessage = "Selected " + ObjectName(o) + " (id " + o.Id + ", tile " + o.Tile + "). See the map.";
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
