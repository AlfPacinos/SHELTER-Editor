using System;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Items and scenery screen: the values of the open prototype, drawn from the table in ProtoLayout.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const float ProtoLabelW = 200f;
        private bool protoRawOpen;
        /// <summary>The number box being typed in, with its text: a lone minus sign is not a number yet, but must stay in the box.</summary>
        private string protoTypingKey, protoTyping;

        private void DrawProtoFields()
        {
            Mini(protoInfo.SubtypeName.ToUpperInvariant() + "   no. " + PidUtil.Low24(protoInfo.Pid));
            if (gameFs.IsFallout1) Box("Fallout 1: you can look at everything here, but not change it. Saving was only checked for Fallout 2.");
            GUI.enabled = !gameFs.IsFallout1;
            DrawProtoTexts(protoDraft);
            Mini("*  Only new objects get this. Objects already on maps keep theirs.");
            ProtoField[] fields = protoDraft.Fields;
            foreach (string group in ProtoLayout.Groups(fields))
            {
                if (group == ProtoLayout.Raw)
                {
                    GUILayout.Space(10);
                    GUI.enabled = true;
                    if (GUILayout.Button(Tip((protoRawOpen ? "v " : "> ") + group, group), GUILayout.Width(ProtoLabelW))) { protoRawOpen = !protoRawOpen; GUIUtility.ExitGUI(); }
                    GUI.enabled = !gameFs.IsFallout1;
                    if (!protoRawOpen) continue;
                    Mini("Values without a name, and values the game does not use. They stay as they are unless you change them.");
                }
                else Section(group);
                ProtoField[] some = fields.Where(f => f.Group == group).ToArray();
                for (int i = 0; i < some.Length; i++)
                {
                    if (some[i].Row == null) { DrawProtoField(some[i]); continue; }
                    int n = some.Skip(i).TakeWhile(f => f.Row == some[i].Row).Count();
                    if (i == 0 || some[i - 1].Row == null) DrawProtoTableHead(some.Skip(i).Take(n).ToArray());
                    DrawProtoTableRow(some.Skip(i).Take(n).ToArray());
                    i += n - 1;
                }
            }
            GUI.enabled = true;
        }

        private void DrawProtoTexts(ProtoRecord r)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(Tip("Name", "Proto:Name"), GUILayout.Width(ProtoLabelW));
            string name = GUILayout.TextField(r.Name, ProtoWriter.LongestName);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label(Tip("Description", "Proto:Description"), GUILayout.Width(ProtoLabelW));
            string about = TextBox("protoabout", r.Description, 60f).Replace("\r", "").Replace('\n', ' ');
            GUILayout.EndHorizontal();
            if (name == r.Name && about == r.Description) return;
            r.Name = name;
            r.Description = about;
            TouchProto();
        }

        private static readonly GUILayoutOption ProtoLabel = GUILayout.Width(ProtoLabelW);
        private static GUIContent ProtoTip(ProtoField f) { return UiTips.Tip(f.Label + (f.OnlyNew ? " *" : ""), "Proto:" + f.Key); }

        private void SetProto(ProtoField f, int value)
        {
            if (f.Get(protoDraft.Raw) == value) return;
            // A click is an undo step of its own; what is typed is one step per box.
            bool typed = f.Kind == ProtoKind.Number || f.Kind == ProtoKind.Hex || f.Kind == ProtoKind.Place;
            if (!typed) CommitProtoStep();
            f.Set(protoDraft.Raw, value);
            TouchProto();
            if (!typed) CommitProtoStep();
        }

        private void DrawProtoField(ProtoField f)
        {
            int value = f.Get(protoDraft.Raw);
            if (f.Kind == ProtoKind.Tick) { SetProto(f, GUILayout.Toggle(value != 0, ProtoTip(f)) ? 1 : 0); return; }
            GUILayout.BeginHorizontal();
            GUILayout.Label(ProtoTip(f), ProtoLabel);
            switch (f.Kind)
            {
                case ProtoKind.Number: SetProto(f, ProtoNumber(f.Key, value, 100f, false)); if (f.Key == "Leads to map") Mini(ProtoMapName(value)); break;
                case ProtoKind.Hex: SetProto(f, ProtoNumber(f.Key, value, 120f, true)); break;
                case ProtoKind.Choice: case ProtoKind.Letter: ProtoDrop(f, value); break;
                case ProtoKind.Place: DrawProtoPlace(f, value); break;
                default: DrawProtoPicked(f, value); break;
            }
            if (f.Kind == ProtoKind.Number || f.Kind == ProtoKind.Hex || f.Kind == ProtoKind.Place) GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            DrawProtoDropList(f, value);
        }

        private int ProtoNumber(string key, int value, float width, bool hex)
        {
            string name = "proto:" + key, shown = hex ? "0x" + ((uint)value).ToString("X8") : value.ToString(CultureInfo.InvariantCulture);
            if (protoTypingKey == name)
            {
                if (GUI.GetNameOfFocusedControl() == name) shown = protoTyping;
                else if (Event.current.type == EventType.Repaint) protoTypingKey = null;
            }
            GUI.SetNextControlName(name);
            string typed = GUILayout.TextField(shown, GUILayout.Width(width));
            if (typed == shown) return value;
            protoTypingKey = name;
            protoTyping = typed;
            if (hex) return TryParseHex(typed, out uint u) ? unchecked((int)u) : value;
            return int.TryParse(typed, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : value;
        }

        private void ProtoDrop(ProtoField f, int value, params GUILayoutOption[] size)
        {
            if (!GUILayout.Button(ProtoWords.List(f.List).NameOf(value), size)) return;
            openChoiceKey = openChoiceKey == "proto:" + f.Key ? null : "proto:" + f.Key;
            choiceScroll = new Vector2(0f, Mathf.Max(0f, (ProtoWords.List(f.List).IndexOf(value) - 3) * 25f));
            GUIUtility.ExitGUI();
        }

        /// <summary>The open list of a drop-down, on rows of its own under it.</summary>
        private void DrawProtoDropList(ProtoField f, int value)
        {
            if (openChoiceKey != "proto:" + f.Key) return;
            ProtoNames.Options o = ProtoWords.List(f.List);
            GUILayout.BeginVertical(boxStyle);
            choiceScroll = GUILayout.BeginScrollView(choiceScroll, GUILayout.Height(Mathf.Min(260f, o.Names.Length * 25f + 6f)));
            for (int i = 0; i < o.Names.Length; i++)
            {
                if (!GUILayout.Button((o.Values[i] == value ? "> " : "") + o.Names[i])) continue;
                SetProto(f, o.Values[i]);
                openChoiceKey = null;
                GUIUtility.ExitGUI();
            }
            GUILayout.EndScrollView();
            GUILayout.EndVertical();
        }

        private void DrawProtoTableHead(ProtoField[] row)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("", GUILayout.Width(90f));
            foreach (ProtoField f in row) GUILayout.Label(Tip(f.Column, "Proto column:" + f.Column), GUILayout.Width(ProtoCellW(f)));
            GUILayout.EndHorizontal();
        }

        private static float ProtoCellW(ProtoField f) { return f.Kind == ProtoKind.Choice ? 200f : 80f; }

        private void DrawProtoTableRow(ProtoField[] row)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(row[0].Row, GUILayout.Width(90f));
            foreach (ProtoField f in row)
            {
                int value = f.Get(protoDraft.Raw);
                if (f.Kind == ProtoKind.Choice) ProtoDrop(f, value, GUILayout.Width(ProtoCellW(f)));
                else SetProto(f, ProtoNumber(f.Key, value, ProtoCellW(f), false));
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            foreach (ProtoField f in row.Where(f => f.Kind == ProtoKind.Choice)) DrawProtoDropList(f, f.Get(protoDraft.Raw));
        }

        private string ProtoMapName(int index)
        {
            if (index <= 0) return "the same map";
            if (mapIndexLookup == null) mapIndexLookup = MapIndexLookup.Build(gameFs);
            return mapIndexLookup.FileFor(index) ?? "no such map";
        }

        /// <summary>A place on a map: the game keeps hex, level and direction in one number.</summary>
        private void DrawProtoPlace(ProtoField f, int value)
        {
            int hex = value == -1 ? -1 : value & 0x03FFFFFF, level = value == -1 ? 0 : (value >> 29) & 7, turn = value == -1 ? 0 : (value >> 26) & 7;
            int h = ProtoNumber(f.Key, hex, 80f, false);
            GUILayout.Label(Tip("level", "Proto:Level"), GUILayout.Width(40f));
            int l = Mathf.Clamp(ProtoNumber(f.Key + " level", level, 36f, false), 0, MapConstants.ElevationCount - 1);
            GUILayout.Label(Tip("facing", "Proto:Facing"), GUILayout.Width(48f));
            int t = Mathf.Clamp(ProtoNumber(f.Key + " facing", turn, 36f, false), 0, 5);
            if (h != hex || l != level || t != turn) SetProto(f, h < 0 ? -1 : PidUtil.PackBuiltTile(h, l, t));
        }
    }
}
