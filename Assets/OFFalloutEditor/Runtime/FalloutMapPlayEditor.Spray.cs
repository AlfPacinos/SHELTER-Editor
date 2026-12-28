using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>The Spray tool: hold the mouse and scatter plants, stones or trash. One stroke is one Undo step.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private int sprayRadius = 5, sprayAmount = 6, sprayCount;
        private bool sprayRemove, sprayOutside = true;
        private string sprayMix = "";
        private Dictionary<string, int[]> sprayMixes;
        private ProtoDatabase sprayFor;
        private readonly List<int> sprayOwn = new List<int>();
        private readonly HashSet<int> sprayDone = new HashSet<int>();
        private HashSet<int> sprayTaken;

        private void EnsureSpray()
        {
            if (protos == null || canvas.Art == null || sprayFor == protos) return;
            sprayFor = protos;
            sprayMixes = SprayBrush.Mixes(protos, canvas.Art);
            sprayOwn.RemoveAll(p => !protos.TryGet(p, out _));
            if (sprayMix != SprayBrush.Own && !sprayMixes.ContainsKey(sprayMix)) sprayMix = sprayMixes.Keys.FirstOrDefault() ?? SprayBrush.Own;
        }

        private int[] SprayPids() { return sprayMix == SprayBrush.Own ? sprayOwn.ToArray() : sprayMixes != null
            && sprayMixes.TryGetValue(sprayMix, out int[] m) ? m : new int[0]; }

        private void DrawSpraySettings()
        {
            if (protos == null) { Mini("Load the game folder to use the spray brush."); return; }
            EnsureSpray();
            string[] names = sprayMixes.Keys.Concat(new[] { SprayBrush.Own }).ToArray();
            sprayMix = names[Pick("spraymix", Mathf.Max(0, System.Array.IndexOf(names, sprayMix)), names, 0)];
            int[] shown = SprayPids().Distinct().ToArray();
            const float size = 46f;
            int across = Mathf.Max(1, (int)((sidePanelWidth - 50f) / size));
            for (int i = 0; i < shown.Length; i += across)
            {
                GUILayout.BeginHorizontal();
                foreach (int pid in shown.Skip(i).Take(across))
                {
                    Rect at = GUILayoutUtility.GetRect(size, size, GUILayout.ExpandWidth(false));
                    bool own = sprayMix == SprayBrush.Own;
                    if (GUI.Button(at, Tip("", own ? "Spray:Out" : "Spray:In")) && own) { sprayOwn.Remove(pid); GUIUtility.ExitGUI(); }
                    Texture2D t = protos.TryGet(pid, out ProtoInfo p) ? thumbs.ForObject(canvas.Art, p.Fid, 0) : null;
                    if (t != null) DrawPicture(t, new Rect(at.x + 3f, at.y + 3f, size - 6f, size - 6f));
                }
                GUILayout.EndHorizontal();
            }
            if (sprayMix == SprayBrush.Own) Mini("Click scenery in the strip under the map to add it to your mix. Click a picture here to take it out.");
            sprayRadius = IntSlider("Brush size (hexes)", sprayRadius, 1, 12);
            GUI.enabled = !sprayRemove;
            sprayAmount = IntSlider("Amount, %", sprayAmount, 1, 50);
            GUI.enabled = true;
            sprayOutside = GUILayout.Toggle(sprayOutside, Tip(" Not under roofs"));
            sprayRemove = GUILayout.Toggle(sprayRemove, Tip(" Take away"));
            Mini("Nothing lands on a hex that has something on it, on squares without floor, or on the start of the map.");
        }

        /// <summary>A click in the strip while the spray brush is chosen adds the picture to the own mix. False for everything else.</summary>
        private bool AddToSpray(ProtoInfo p)
        {
            if (tool != ToolMode.Spray) return false;
            EnsureSpray();
            if (!SprayBrush.IsScenery(p)) { statusMessage = "Only scenery can be sprayed, without doors, stairs and ladders. Choose Place object to put this down."; return true; }
            if (sprayMix != SprayBrush.Own) { sprayMix = SprayBrush.Own; sprayOwn.Clear(); }
            if (!sprayOwn.Contains(p.Pid)) sprayOwn.Add(p.Pid);
            statusMessage = p.Name + " is in your mix now (" + sprayOwn.Count + ").";
            return true;
        }

        private void SprayStroke(int from, int to)
        {
            EnsureSpray();
            int[] mix = SprayPids();
            if (mix.Length == 0) { statusMessage = "Your mix is empty. Click scenery in the strip under the map to add it."; return; }
            if (from < 0)
            {
                sprayDone.Clear();
                sprayCount = 0;
                sprayTaken = SprayBrush.Taken(map, activeElevation);
                from = to;
            }
            // Every hex gets its chance only once in a stroke, however long the mouse stays there.
            List<int> hexes = HexLattice.Line(from, to).SelectMany(t => HexLattice.Disc(t, sprayRadius - 1)).Where(sprayDone.Add).ToList();
            if (hexes.Count == 0) return;
            int before = sprayCount;
            if (sprayRemove) TakeSprayAway(new HashSet<int>(hexes), new HashSet<int>(mix));
            else
                foreach (KeyValuePair<int, int> put in SprayBrush.Scatter(map, activeElevation, protos, hexes, mix, sprayAmount, sprayOutside,
                    sprayTaken, toolRandom))
                {
                    if (!protos.TryGet(put.Value, out ProtoInfo p)) continue;
                    MapObject o = MapObjectFactory.CreateFromProto(map, p, put.Key, activeElevation, 0, true);
                    map.Objects[activeElevation].Add(o);
                    AddBlockersFor(o);
                    sprayCount++;
                }
            statusMessage = (sprayRemove ? "Took away " : "Sprayed ") + sprayCount + (sprayCount == 1 ? " object." : " objects.");
            if (sprayCount != before) MarkDirtyAs(sprayRemove ? "Take away sprayed scenery" : "Spray scenery");
        }

        private void TakeSprayAway(HashSet<int> hexes, HashSet<int> pids)
        {
            foreach (MapObject o in map.Objects[activeElevation].Where(o => hexes.Contains(o.Tile) && pids.Contains(o.Pid)).ToList())
            {
                RemoveBlockersOf(o);
                map.RemoveObject(o);
                selectedObjects.Remove(o);
                if (selectedObject == o) selectedObject = null;
                sprayCount++;
            }
        }

        /// <summary>The edge of the brush around the mouse.</summary>
        private void DrawSprayRing(Rect canvasRect)
        {
            if (Event.current.type != EventType.Repaint || tool != ToolMode.Spray || hoverTile < 0 || !canvasRect.Contains(Event.current.mousePosition)) return;
            HashSet<int> ring = HexLattice.Disc(hoverTile, sprayRadius - 1);
            if (sprayRadius > 1) ring.ExceptWith(HexLattice.Disc(hoverTile, sprayRadius - 2));
            canvas.DrawHexMarks(canvasRect, ring.ToList(), sprayRemove ? new Color(1f, 0.4f, 0.3f, 0.9f) : new Color(1f, 0.85f, 0.2f, 0.9f));
        }
    }
}
