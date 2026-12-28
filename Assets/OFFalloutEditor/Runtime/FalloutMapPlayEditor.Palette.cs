using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Recent pictures and stars in the strip below the map, and Q: another one of what is under the mouse.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const string PrefPalette = "OFFalloutEditor.Play.Palette.";
        private MapPalette palette;
        private string paletteFor;
        private List<PaletteEntry> stripRecent = new List<PaletteEntry>();
        private int stripPerPage = 8;

        private bool StripShowsRecent { get { return stripCategory == StripCategory.Recent; } }

        /// <summary>Every game folder has its own: another game has other things under the same numbers.</summary>
        private MapPalette Palette
        {
            get
            {
                if (palette != null && paletteFor == gameFolder) return palette;
                paletteFor = gameFolder;
                return palette = MapPalette.FromText(PlayerPrefs.GetString(PaletteKey, ""));
            }
        }

        private string PaletteKey { get { return PrefPalette + (gameFolder ?? "").Replace('\\', '/').TrimEnd('/').ToLowerInvariant(); } }

        private void RememberUsed(PaletteKind kind, int id)
        {
            if (Palette.Use(new PaletteEntry(kind, id))) PlayerPrefs.SetString(PaletteKey, Palette.ToText());
        }

        private List<PaletteEntry> RecentPictures(string search)
        {
            return Palette.All.Where(p => EntryName(p) != null && (search.Length == 0 || EntryName(p).ToLowerInvariant().Contains(search))
                && FromHere(stripOrigin.Length == 0 ? "" : OriginOf(p))).ToList();
        }

        /// <summary>Null when the open game does not have it.</summary>
        private string EntryName(PaletteEntry p)
        {
            if (protos == null) return null;
            if (p.Kind == PaletteKind.Object) return protos.TryGet(p.Id, out ProtoInfo info) ? info.Name : null;
            return p.Id >= 0 && p.Id < protos.TileNames.Length ? p.Id + " " + protos.TileNames[p.Id] : null;
        }

        private PaletteEntry EntryAt(int index)
        {
            if (StripShowsRecent) return stripRecent[index];
            if (StripShowsTiles) return new PaletteEntry(stripCategory == StripCategory.RoofTiles ? PaletteKind.Roof : PaletteKind.Floor, stripTiles[index]);
            return new PaletteEntry(PaletteKind.Object, stripProtos[index].Pid);
        }

        private void LookOf(PaletteEntry p, out string label, out bool selected, out Texture2D picture)
        {
            label = EntryName(p) ?? "";
            if (p.Kind == PaletteKind.Object)
            {
                selected = selectedProto != null && selectedProto.Pid == p.Id && tool == ToolMode.Object;
                picture = protos.TryGet(p.Id, out ProtoInfo info) ? thumbs.ForObject(canvas.Art, info.Fid, placeRotation) : null;
                return;
            }
            selected = brushArtId == p.Id && tool == (p.Kind == PaletteKind.Roof ? ToolMode.Roof : ToolMode.Floor);
            picture = thumbs.ForTile(canvas.Art, p.Id);
        }

        /// <summary>The star in the corner of a picture. True when it took the click.</summary>
        private bool DrawStar(Rect cell, PaletteEntry p, Event e)
        {
            bool on = Palette.Stars.Contains(p);
            if (!on && !cell.Contains(e.mousePosition)) return false;
            Rect star = new Rect(cell.xMax - 23f, cell.y + 3f, 20f, 20f);
            if (e.type == EventType.Repaint)
            {
                DrawRect(star, new Color(0f, 0f, 0f, 0.55f));
                if (starStyle == null)
                {
                    starStyle = new GUIStyle(accentStyle) { alignment = TextAnchor.MiddleCenter };
                    starStyle.padding = starStyle.margin = new RectOffset();
                }
                GUI.Label(star, Tip(on ? "★" : "☆", "Star"), starStyle);
            }
            if (e.type != EventType.MouseDown || e.button != 0 || !star.Contains(e.mousePosition)) return false;
            Palette.ToggleStar(p);
            PlayerPrefs.SetString(PaletteKey, Palette.ToText());
            statusMessage = on ? "The star is gone." : "Marked with a star. You find it under Recent, in front.";
            e.Use();
            return true;
        }

        private GUIStyle starStyle;

        /// <summary>Makes it the object to place or the tile to paint with.</summary>
        private void TakeEntry(PaletteEntry p)
        {
            if (p.Kind == PaletteKind.Object)
            {
                if (!protos.TryGet(p.Id, out ProtoInfo info) || AddToSpray(info)) return;
                selectedProto = info;
                tool = ToolMode.Object;
                statusMessage = "Placing " + info.Name + ". Click a hex. Press R to rotate.";
            }
            else
            {
                brushArtId = p.Id;
                tool = p.Kind == PaletteKind.Roof ? ToolMode.Roof : ToolMode.Floor;
                statusMessage = "Brush: tile " + EntryName(p) + ". Click or drag on the map to paint.";
            }
            canvasDirty = true;
        }

        /// <summary>Q: the object under the mouse, or the floor where nothing stands. With a paint tool always the tile.</summary>
        private void PickUnderMouse(Vector2 mouse)
        {
            if (map == null || protos == null || !map.HasElevation(activeElevation)) return;
            bool paint = tool == ToolMode.Floor || tool == ToolMode.Roof;
            MapObject o = paint || !canvas.ScreenToHex(lastCanvasRect, mouse, out int hex, out _, out _) ? null : ObjectAt(hex);
            if (o != null && !BuildingTemplate.IsBlocker(protos, o.Pid) && protos.TryGet(o.Pid, out _))
            {
                TakeObject(o);
                return;
            }
            if (!canvas.ScreenToSquare(lastCanvasRect, mouse, out int sx, out int sy)) return;
            uint both = map.Tiles[activeElevation][sy * MapConstants.SquareWidth + sx];
            int id = (int)((tool == ToolMode.Roof ? both >> 16 : both) & 0x0FFF);
            if (id <= 1) { statusMessage = "Nothing to pick here."; return; }
            var tile = new PaletteEntry(tool == ToolMode.Roof ? PaletteKind.Roof : PaletteKind.Floor, id);
            TakeEntry(tile);
            ShowInStrip(tile);
        }

        /// <summary>Another one like this object, turned the same way.</summary>
        private void TakeObject(MapObject o)
        {
            placeRotation = Mathf.Clamp(o.Rotation, 0, 5);
            var entry = new PaletteEntry(PaletteKind.Object, o.Pid);
            TakeEntry(entry);
            ShowInStrip(entry);
        }

        private void ShowInStrip(PaletteEntry p)
        {
            ObjectType type = (ObjectType)PidUtil.TypeOf(p.Id);
            stripCategory = p.Kind == PaletteKind.Floor ? StripCategory.FloorTiles : p.Kind == PaletteKind.Roof ? StripCategory.RoofTiles
                : type == ObjectType.Wall ? StripCategory.Walls : type == ObjectType.Item ? StripCategory.Items
                : type == ObjectType.Critter ? StripCategory.Critters : StripCategory.Scenery;
            stripSearch = stripOrigin = "";
            RefreshStripList();
            int at = StripShowsTiles ? stripTiles.IndexOf(p.Id) : stripProtos.FindIndex(x => x.Pid == p.Id);
            if (at >= 0) stripPage = at / Mathf.Max(1, stripPerPage);
        }
    }
}
