using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The Contents window: a double click on a container or a person shows what it holds, with pictures.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const int ContentsId = 73012;
        private const float ContentsWidth = 400f, ContentsHead = 28f;
        private bool contentsOpen;
        /// <summary>The selected object the window belongs to, and the bags opened inside it.</summary>
        private MapObject contentsRoot;
        private readonly List<MapObject> contentsInside = new List<MapObject>();
        private Rect contentsAt;
        private Vector2 contentsScroll;
        /// <summary>Counts opened windows, for the tutorial.</summary>
        private int contentsSeen;

        /// <summary>The second click of a double click: the first one has selected the object.</summary>
        private bool TryOpenContents(Rect canvasRect, Vector2 mouse)
        {
            if (map == null || tool != ToolMode.Select || selectedObject == null) return false;
            if (!canvas.ScreenToHex(canvasRect, mouse, out int tile, out _, out _) || ObjectAt(tile) != selectedObject) return false;
            return OpenContents(new Vector2(mouse.x + 40f, mouse.y - 60f));
        }

        /// <summary>Opens the window at a place in the map area. False when the selected object cannot hold anything.</summary>
        private bool OpenContents(Vector2 place)
        {
            if (!InventorySorter.CanHold(selectedObject, protos)) return false;
            if (!contentsOpen) contentsAt = new Rect(place.x, place.y, ContentsWidth, 0f);
            contentsOpen = true;
            contentsRoot = null;
            contentsSeen++;
            return true;
        }

        /// <summary>What the window shows now, or null when it has to close. It follows the selection, also after Undo.</summary>
        private MapObject ContentsOwner()
        {
            if (!contentsOpen || map == null || !InventorySorter.CanHold(selectedObject, protos)) return null;
            if (contentsRoot != selectedObject) { contentsRoot = selectedObject; contentsInside.Clear(); contentsScroll = Vector2.zero; }
            MapObject owner = contentsRoot;
            for (int i = 0; i < contentsInside.Count; i++)
            {
                if (!owner.Inventory.Any(e => e.Item == contentsInside[i])) { contentsInside.RemoveRange(i, contentsInside.Count - i); break; }
                owner = contentsInside[i];
            }
            return owner;
        }

        private void HandleContentsKey()
        {
            Event e = Event.current;
            if (!contentsOpen || e.type != EventType.KeyDown || e.keyCode != KeyCode.Escape) return;
            contentsOpen = false;
            GUIUtility.keyboardControl = 0;
            e.Use();
        }

        /// <summary>Drawn over the map; area is the part of the screen right of the side panel.</summary>
        private void DrawContents(Rect area)
        {
            if (!contentsOpen) return;
            if (ContentsOwner() == null) { contentsOpen = false; return; }
            float high = Mathf.Min(430f, area.height - 20f);
            if (contentsAt.height <= 0f) contentsAt.position += area.position;
            contentsAt = new Rect(Mathf.Clamp(contentsAt.x, area.x, Mathf.Max(area.x, area.xMax - ContentsWidth)), Mathf.Clamp(contentsAt.y, area.y, Mathf.Max(area.y, area.yMax - high)), ContentsWidth, high);
            contentsAt.position = new Vector2(Mathf.Round(contentsAt.x), Mathf.Round(contentsAt.y));
            // A window gets the mouse before the map under it.
            contentsAt.position = GUI.Window(ContentsId, contentsAt, DrawContentsWindow, GUIContent.none, GUIStyle.none).position;
        }

        private void DrawContentsWindow(int id)
        {
            DrawContentsBody();
            DrawGuide(); // A window lies over the light that the editor draws.
        }

        private void DrawContentsBody()
        {
            MapObject owner = ContentsOwner();
            if (owner == null) return;
            Rect all = new Rect(0, 0, contentsAt.width, contentsAt.height);
            DrawRect(all, ThemeAccent);
            DrawRect(new Rect(1, 1, all.width - 3, all.height - 3), ThemePanel);
            GUI.Label(new Rect(10, 4, all.width - 50, ContentsHead - 4), "Contents of " + ObjectName(owner), accentStyle);
            if (GUI.Button(new Rect(all.width - 29, 4, 24, ContentsHead - 6), Tip("×", "Contents:Close"))) { contentsOpen = false; GUIUtility.ExitGUI(); }

            GUILayout.BeginArea(new Rect(8, ContentsHead + 4, all.width - 16, all.height - ContentsHead - 10));
            if (contentsInside.Count > 0 && GUILayout.Button(Tip("< Back to " + ObjectName(contentsInside.Count > 1 ? contentsInside[contentsInside.Count - 2] : contentsRoot), "Contents:Back")))
            {
                contentsInside.RemoveAt(contentsInside.Count - 1);
                GUIUtility.ExitGUI();
            }
            Mini(InventoryTotals(owner));
            contentsScroll = GUILayout.BeginScrollView(contentsScroll);
            if (owner.Inventory.Count == 0) Mini("Nothing inside yet.");
            for (int i = 0; i < owner.Inventory.Count; i++) DrawContentsRow(owner, i);
            GUILayout.Space(6);
            DrawAddItemSearch(owner);
            GUILayout.EndScrollView(); MarkLast(GuideTarget.List, 0);
            KeepTip(); GUILayout.EndArea();
            GUI.DragWindow(new Rect(0, 0, all.width - 32, ContentsHead));
            if (Event.current.type == EventType.ScrollWheel) Event.current.Use();
            KeepTip();
        }

        /// <summary>One stack: picture, name, weight and price, how many, and what can be done with it.</summary>
        private void DrawContentsRow(MapObject owner, int i)
        {
            InventoryEntry entry = owner.Inventory[i];
            GUILayout.BeginHorizontal(boxStyle);
            Rect picture = GUILayoutUtility.GetRect(62, 40, GUILayout.Width(62), GUILayout.Height(40));
            Texture2D art = ItemPicture(entry.Item.Pid);
            if (art != null) GUI.DrawTexture(picture, art, ScaleMode.ScaleToFit);
            GUILayout.BeginVertical();
            GUILayout.Label(ObjectName(entry.Item) + WornText(entry.Item), wrapStyle);
            Mini(WeightText(entry.Item.Pid, entry.Quantity) + (protos.TryGet(entry.Item.Pid, out ProtoInfo p) ? ", worth " + p.Cost * entry.Quantity : ""));
            GUILayout.EndVertical();
            int count = Mathf.Max(1, IntBox(entry.Quantity));
            if (count != entry.Quantity) { entry.Quantity = count; MarkDirtyAs("Inventory"); }
            if (InventorySorter.IsStorage(entry.Item, protos) && GUILayout.Button(Tip("Open", "Contents:Open"), GUILayout.Width(50)))
            {
                contentsInside.Add(entry.Item);
                contentsScroll = Vector2.zero;
                GUIUtility.ExitGUI();
            }
            if (GUILayout.Button(Tip("Remove"), GUILayout.Width(66)))
            {
                map.DetachScriptsRecursive(entry.Item);
                owner.Inventory.RemoveAt(i);
                MarkDirtyAs("Inventory");
                statusMessage = "Took " + ObjectName(entry.Item) + " out of " + ObjectName(owner) + ".";
                GUIUtility.ExitGUI();
            }
            GUILayout.EndHorizontal();
        }

        private static string WornText(MapObject item)
        {
            return (item.Flags & 0x04000000) != 0 ? " (worn)" : (item.Flags & 0x03000000) != 0 ? " (in hand)" : "";
        }
    }
}
