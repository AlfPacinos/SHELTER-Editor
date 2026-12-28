using System;
using System.Collections.Generic;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The menu of a right click on an object, with the Select tool. Elsewhere a right click still changes the tool.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const float MenuRow = 25f;
        private readonly List<(string Label, Action Do)> objectMenu = new List<(string, Action)>();
        private Rect objectMenuAt;
        private string objectMenuTitle = "";

        /// <summary>False when no object stands there.</summary>
        private bool OpenObjectMenu(Rect canvasRect, Vector2 mouse)
        {
            if (tool != ToolMode.Select || !canvas.ScreenToHex(canvasRect, mouse, out int hex, out _, out _)) return false;
            MapObject o = ObjectAt(hex);
            if (o == null) return false;
            if (!selectedObjects.Contains(o))
            {
                selectedObjects.Clear();
                selectedObjects.Add(o);
            }
            selectedObject = o;
            scriptIndexInput = o.ScriptIndex.ToString();
            canvasDirty = true;
            FillObjectMenu(o, mouse);
            float w = 210f, h = (objectMenu.Count + 1) * MenuRow + 6f;
            Vector2 at = mouse + canvasCorner;
            objectMenuAt = new Rect(Mathf.Min(at.x, UiWidth - w - 4f), Mathf.Max(0f, Mathf.Min(at.y, UiHeight - h - 4f)), w, h);
            return true;
        }

        private void FillObjectMenu(MapObject o, Vector2 mouse)
        {
            objectMenu.Clear();
            int many = selectedObjects.Count;
            objectMenuTitle = many > 1 ? many + " objects" : ObjectName(o);
            if (many == 1)
            {
                objectMenu.Add(("Edit", () => { pendingTab = SideTab.Objects; hasPendingTab = true; sideScroll = Vector2.zero; }));
                if (InventorySorter.CanHold(o, protos)) objectMenu.Add(("Contents", () => OpenContents(mouse)));
                if (protos != null && protos.TryGet(o.Pid, out _)) objectMenu.Add(("Place another", () => TakeObject(o)));
                objectMenu.Add(("Copy its properties", () =>
                {
                    SetCopyProperties(true);
                    copyPropsOnce = true; // For one object only: nobody turned a mode on.
                    copyPropsTool = tool;
                    copyPropsSource = o;
                    statusMessage = "Copy properties: click the object that gets them.";
                }));
            }
            if (many == 1) AddOrderLines(o);
            objectMenu.Add(("Duplicate", DuplicateSelectedObject));
            objectMenu.Add(("Turn", () => { RotateSelected(); canvasDirty = true; }));
            objectMenu.Add(("Delete", DeleteSelectedObjects));
        }

        private int MenuRowAt(Vector2 mouse)
        {
            if (!objectMenuAt.Contains(mouse)) return -1;
            int row = Mathf.FloorToInt((mouse.y - objectMenuAt.y - 3f) / MenuRow) - 1;
            return row >= 0 && row < objectMenu.Count ? row : -1;
        }

        /// <summary>Before the map gets the mouse: a click takes a line, and one beside the menu only closes it.</summary>
        private void HandleObjectMenu()
        {
            if (objectMenu.Count == 0) return;
            Event e = Event.current;
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape) { objectMenu.Clear(); e.Use(); return; }
            if (e.type == EventType.KeyDown || e.type == EventType.ScrollWheel) { objectMenu.Clear(); return; }
            if (e.type != EventType.MouseDown) return;
            int row = MenuRowAt(e.mousePosition);
            bool title = row < 0 && objectMenuAt.Contains(e.mousePosition);
            Action action = row < 0 || e.button != 0 ? null : objectMenu[row].Do;
            if (action != null) MarkUsed(objectMenu[row].Label);
            e.Use();
            if (title) return;
            objectMenu.Clear();
            if (action == null) return;
            history.BreakGroup();
            action();
            GUIUtility.ExitGUI();
        }

        private void DrawObjectMenu()
        {
            if (objectMenu.Count == 0 || Event.current.type != EventType.Repaint) return;
            Vector2 mouse = Event.current.mousePosition;
            DrawRect(new Rect(objectMenuAt.x - 1f, objectMenuAt.y - 1f, objectMenuAt.width + 2f, objectMenuAt.height + 2f), ThemeAccent);
            DrawRect(objectMenuAt, ThemePanel);
            GUI.Label(new Rect(objectMenuAt.x + 10f, objectMenuAt.y + 4f, objectMenuAt.width - 20f, MenuRow), objectMenuTitle, accentStyle);
            int over = MenuRowAt(mouse);
            for (int i = 0; i < objectMenu.Count; i++)
            {
                Rect row = new Rect(objectMenuAt.x + 2f, objectMenuAt.y + 3f + (i + 1) * MenuRow, objectMenuAt.width - 4f, MenuRow);
                if (i == over)
                {
                    DrawRect(row, ThemeHover);
                    areaTip = Tip("", "Menu:" + objectMenu[i].Label).tooltip;
                }
                GUI.Label(new Rect(row.x + 10f, row.y + 3f, row.width - 12f, row.height), objectMenu[i].Label, GUI.skin.label);
                Mark(objectMenu[i].Label, row, 0);
            }
        }
    }
}
