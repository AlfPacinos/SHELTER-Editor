using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Items and scenery screen: choosing a picture, an item, a shot or a script. The list takes the place of the right side.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private ProtoField protoPicking;
        private string protoPickSearch = "", protoPickKey;
        private List<(int value, string name)> protoPicks = new List<(int, string)>();
        private Vector2 protoPickScroll;

        /// <summary>A value chosen from a long list: its picture or name, and a button that opens the list.</summary>
        private void DrawProtoPicked(ProtoField f, int value)
        {
            if (f.Kind == ProtoKind.Art)
            {
                Rect r = GUILayoutUtility.GetRect(72f, 54f, GUILayout.Width(72f));
                if (Event.current.type == EventType.Repaint) { DrawRect(r, new Color(0f, 0f, 0f, 0.3f)); DrawSprite(r, ProtoPicture(value)); }
                string name = canvas.Art.NameOf(value);
                GUILayout.Label(value == -1 ? "None" : name.Length > 0 ? name : "Missing picture", GUILayout.Width(110f));
            }
            else GUILayout.Label(ProtoWords.Say(f, value), GUILayout.MinWidth(120f));
            if (GUILayout.Button(Tip(protoPicking == f ? "Choosing..." : "Choose...", "Choose for prototype"), GUILayout.Width(92f)))
            {
                protoPicking = protoPicking == f ? null : f;
                protoPickSearch = "";
                protoPickScroll = Vector2.zero;
                GUIUtility.ExitGUI();
            }
            GUILayout.FlexibleSpace();
        }

        private Texture2D ProtoPicture(int fid) { return fid == -1 ? null : thumbs.ForObject(canvas.Art, fid, ((fid >> 24) & 0xF) == 1 ? 2 : 0); }

        /// <summary>What can be chosen, made again only when the value or the search changes.</summary>
        private List<(int value, string name)> ProtoPicks(ProtoField f)
        {
            string search = protoPickSearch.Trim().ToLowerInvariant(), key = protoInfo.Pid + "/" + f.Key + "/" + search;
            if (key == protoPickKey) return protoPicks;
            protoPickKey = key;
            IEnumerable<(int, string)> all;
            switch (f.Kind)
            {
                case ProtoKind.Art:
                    all = canvas.Art.ListOf(f.Type).Take(MapConstants.ArtLimit).Select((n, i) => (f.Type << 24 | i, System.IO.Path.GetFileNameWithoutExtension(n.Split(',')[0]).ToLowerInvariant())).Where(a => a.Item2.Length > 0 && !a.Item2.StartsWith("reserve"));
                    break;
                case ProtoKind.Script: all = protos.ScriptNames.Select((n, i) => ((int)ScriptType.Item << 24 | i, n)); break;
                case ProtoKind.Shot: all = protos.Catalog.Where(p => PidUtil.TypeOf(p.Pid) == (int)ObjectType.Misc && p.SubtypeName != "Built-in").Select(p => (p.Pid, p.Name + "  (no. " + PidUtil.Low24(p.Pid) + ")")); break;
                default: all = protos.Catalog.Where(p => PidUtil.TypeOf(p.Pid) == (int)ObjectType.Item && p.Subtype == f.Type).Select(p => (p.Pid, p.Name + "  (no. " + PidUtil.Low24(p.Pid) + ")")); break;
            }
            return protoPicks = all.Where(a => search.Length == 0 || a.Item2.ToLowerInvariant().Contains(search)).ToList();
        }

        private void DrawProtoPicker(float width)
        {
            ProtoField f = protoPicking;
            GUILayout.BeginHorizontal();
            GUILayout.Label(f.Label, accentStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(Tip("Done", "Done choosing"), GUILayout.Width(60f))) { protoPicking = null; GUIUtility.ExitGUI(); }
            GUILayout.EndHorizontal();
            string typed = TextField("Find by name", protoPickSearch);
            if (typed != protoPickSearch) { protoPickSearch = typed; protoPickScroll = Vector2.zero; }
            bool art = f.Kind == ProtoKind.Art;
            int now = f.Get(protoDraft.Raw);
            // Everything but a picture on the map can be empty.
            GUI.enabled = now != -1;
            if ((!art || f.Type == GameArt.InventoryArt) && GUILayout.Button(Tip("None", "No value for prototype"))) { SetProto(f, -1); GUIUtility.ExitGUI(); }
            GUI.enabled = true;
            List<(int value, string name)> list = ProtoPicks(f);
            Mini(list.Count + " found. Click one; you can go on changing it.");
            float cellW = art ? 76f : width - 10f, cellH = art ? 84f : 24f;
            int cols = Mathf.Max(1, (int)(width / cellW)), rows = (list.Count + cols - 1) / cols;
            protoPickScroll = GUILayout.BeginScrollView(protoPickScroll);
            Rect all = GUILayoutUtility.GetRect(cols * cellW, rows * cellH, GUILayout.ExpandWidth(false));
            int first = Mathf.Max(0, (int)(protoPickScroll.y / cellH) - 1), last = Mathf.Min(rows - 1, first + (int)(UiHeight / cellH) + 3);
            for (int i = first * cols; i < Mathf.Min(list.Count, (last + 1) * cols); i++)
            {
                var r = new Rect(all.x + i % cols * cellW, all.y + i / cols * cellH, cellW - 3f, cellH - 3f);
                if (Event.current.type == EventType.Repaint)
                {
                    DrawRect(r, list[i].value == now ? new Color(0.87f, 0.62f, 0.2f, 0.45f) : new Color(1f, 1f, 1f, 0.05f));
                    if (art) DrawSprite(new Rect(r.x + 2f, r.y + 2f, r.width - 4f, r.height - 20f), ProtoPicture(list[i].value));
                    GUI.Label(new Rect(r.x + 3f, r.yMax - (art ? 18f : 20f), r.width - 4f, 18f), list[i].name, overlaySmallStyle);
                }
                if (Event.current.type != EventType.MouseDown || Event.current.button != 0 || !r.Contains(Event.current.mousePosition)) continue;
                SetProto(f, list[i].value);
                GUIUtility.keyboardControl = 0;
                Event.current.Use();
            }
            GUILayout.EndScrollView();
        }
    }
}
