using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The strip under the map, split by where the pictures come from: the game, or one of the mods.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        /// <summary>Only pictures from here; empty for all.</summary>
        private string stripOrigin = "";
        private GUIStyle originStyle;

        private AssetOrigins StripOrigins { get { return gameFs == null || protos == null || canvas.Art == null ? null : gameFs.Origins(); } }

        private static string ProtoFile(ProtoInfo p)
        {
            ObjectType type = (ObjectType)PidUtil.TypeOf(p.Pid);
            string folder = type == ObjectType.Item ? "items" : type == ObjectType.Critter ? "critters" : type == ObjectType.Scenery ? "scenery"
                : type == ObjectType.Wall ? "walls" : "misc";
            return "proto/" + folder + "/" + p.FileName;
        }

        private string OriginOf(ProtoInfo p) { return StripOrigins?.AddedBy(ProtoFile(p), canvas.Art.ResolveObjectArt(p.Fid)) ?? ""; }

        private string OriginOfTile(int id) { return StripOrigins?.AddedBy(canvas.Art.ResolveTileArt(id)) ?? ""; }

        private string OriginOf(PaletteEntry p)
        {
            if (p.Kind != PaletteKind.Object) return OriginOfTile(p.Id);
            return protos != null && protos.TryGet(p.Id, out ProtoInfo info) ? OriginOf(info) : "";
        }

        private bool FromHere(string origin) { return stripOrigin.Length == 0 || origin == stripOrigin; }

        private void DrawOriginButton()
        {
            // The houses are put together from pieces of many places.
            if (StripShowsStyles || StripOrigins == null || StripOrigins.Names.Count < 2) return;
            string shown = stripOrigin.Length == 0 ? "From: all" : "From: " + stripOrigin;
            GUIStyle style = stripOrigin.Length == 0 ? GUI.skin.button : accentStyleButton;
            if (GUILayout.Button(Tip(shown, "Strip:From"), style, GUILayout.Width(StripFromWidth))) { AskOrigin(); GUIUtility.ExitGUI(); }
        }

        private const float StripFromWidth = 150f;

        /// <summary>Every place that has pictures in the open part of the strip, with their number.</summary>
        private List<KeyValuePair<string, int>> OriginsHere()
        {
            string was = stripOrigin;
            stripOrigin = "";
            stripCacheKey = null;
            RefreshStripList();
            var count = Enumerable.Range(0, StripCount).Select(i => OriginOf(EntryAt(i))).GroupBy(n => n).ToDictionary(g => g.Key, g => g.Count());
            stripOrigin = was;
            stripCacheKey = null;
            RefreshStripList();
            return StripOrigins.Names.Where(count.ContainsKey).Select(n => new KeyValuePair<string, int>(n, count[n])).ToList();
        }

        private void AskOrigin()
        {
            List<KeyValuePair<string, int>> here = OriginsHere();
            var names = new List<string> { "" };
            names.AddRange(here.Select(h => h.Key));
            var choices = new List<string> { "All (" + here.Sum(h => h.Value) + ")" };
            choices.AddRange(here.Select(h => h.Key + " (" + h.Value + ")"));
            ShowChoices("Show " + StripCategoryNames[(int)stripCategory] + " from", "The game itself, or what one mod added. A map with something of a mod needs that mod to be installed.", choices.ToArray(), pick =>
            {
                stripOrigin = names[Mathf.Max(0, choices.IndexOf(pick))];
                stripPage = 0;
            });
        }

        /// <summary>The name of the mod on a picture that is not of the game itself.</summary>
        private void DrawOriginTag(Rect cell, PaletteEntry p, bool hovered)
        {
            AssetOrigins all = StripOrigins;
            if (all == null || all.Names.Count < 2) return;
            string origin = OriginOf(p);
            if (hovered) stripHoverLabel += OriginText(p, origin);
            if (origin.Length == 0 || origin == all.Base || stripOrigin.Length > 0) return;
            if (originStyle == null)
                originStyle = new GUIStyle(miniStyle) { fontSize = Mathf.Max(8, miniStyle.fontSize - 2), wordWrap = false, clipping = TextClipping.Clip };
            float w = Mathf.Min(originStyle.CalcSize(new GUIContent(origin)).x + 2f, cell.width - 28f);
            Rect tag = new Rect(cell.x + 3f, cell.y + 3f, w, 16f);
            DrawRect(tag, new Color(0f, 0f, 0f, 0.6f));
            GUI.Label(tag, origin, originStyle);
        }

        private string OriginText(PaletteEntry p, string origin)
        {
            if (origin.Length == 0) return "";
            string picture = p.Kind != PaletteKind.Object ? canvas.Art.ResolveTileArt(p.Id)
                : protos.TryGet(p.Id, out ProtoInfo info) ? canvas.Art.ResolveObjectArt(info.Fid) : null;
            string changed = StripOrigins.ChangedBy(picture);
            return "  from " + origin + (changed.Length > 0 && changed != origin ? ", picture changed by " + changed : "");
        }
    }
}
