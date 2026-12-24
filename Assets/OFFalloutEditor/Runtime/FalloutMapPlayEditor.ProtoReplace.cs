using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>In the object inspector: another prototype in the place of this one, on this map or on all maps.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const int MostProtoChoices = 40;
        private int replacePid;
        private bool replaceOpen, replaceEverywhere;
        private string replaceTarget = "";

        private void DrawReplaceProto(MapObject o, ProtoInfo from)
        {
            if (GUILayout.Button(Tip("Replace this prototype in this map..."))) { OpenReplace(o.Pid, false); GUIUtility.ExitGUI(); }
            if (GUILayout.Button(Tip("Replace this prototype in all maps..."))) { OpenReplace(o.Pid, true); GUIUtility.ExitGUI(); }
            if (!replaceOpen || replacePid != o.Pid) return;
            GUILayout.Label(Tip("Replace with (PID or name)"));
            replaceTarget = GUILayout.TextField(replaceTarget ?? "");
            GUILayout.BeginHorizontal();
            if (replaceEverywhere)
            {
                if (GUILayout.Button(Tip("Preview all maps"))) { PickTarget(from, to => PreviewBatch(ReplaceTitle(from, to), EveryMap(from, to))); GUIUtility.ExitGUI(); }
                if (GUILayout.Button(Tip("Replace all maps"))) { PickTarget(from, to => AskBatch(ReplaceTitle(from, to), EveryMap(from, to),
                    () => replaceOpen = false)); GUIUtility.ExitGUI(); }
            }
            else if (GUILayout.Button(Tip("Replace now"))) { PickTarget(from, to => AskReplaceHere(from, to)); GUIUtility.ExitGUI(); }
            GUILayout.EndHorizontal();
            if (GUILayout.Button(Tip("Cancel"))) { replaceOpen = false; GUIUtility.ExitGUI(); }
        }

        private void OpenReplace(int pid, bool everywhere) { replaceOpen = true; replacePid = pid; replaceEverywhere = everywhere; replaceTarget = ""; }

        private Func<bool, ICollection<string>, MapBatch.Result> EveryMap(ProtoInfo from, ProtoInfo to)
        {
            return (write, not) => ProtoReplace.Run(gameFs, protos, from, to, write, not);
        }

        private static string NameOf(ProtoInfo p) { return string.IsNullOrEmpty(p.Name) ? p.FileName : p.Name; }
        private static string ReplaceTitle(ProtoInfo from, ProtoInfo to) { return "Replace " + NameOf(from) + " with " + NameOf(to); }

        private void AskReplaceHere(ProtoInfo from, ProtoInfo to)
        {
            int n = ProtoReplace.Count(map, from, to);
            if (n == 0) { ShowMessage(ReplaceTitle(from, to), "Nothing on this map can be replaced. A box with things inside only becomes another box."); return; }
            ShowConfirm(ReplaceTitle(from, to) + "?", n + " on this map. You can undo it.", () =>
            {
                StartMapStep();
                ProtoReplace.Replace(map, from, to);
                MarkDirtyAs("Replace prototype");
                CommitPendingEdit();
                history.BreakGroup();
                if (canvas.Art != null) canvas.Art.Preload(map);
                RefreshValidation();
                replaceOpen = false;
                statusMessage = "Replaced " + n + " on this map.";
            });
        }

        /// <summary>The prototypes a number or a name can mean. An exact name comes before a part of a name.</summary>
        private List<ProtoInfo> TargetsOf(ProtoInfo from, string text)
        {
            text = (text ?? "").Trim();
            if (text.Length == 0) return new List<ProtoInfo>();
            if (ProtoUsage.TryParsePid(text, out int pid)) return protos.TryGet(pid, out ProtoInfo p) ? new List<ProtoInfo> { p } : new List<ProtoInfo>();
            var fit = protos.Catalog.Where(c => ProtoReplace.Problem(from, c) == null && !string.IsNullOrEmpty(c.Name)).ToList();
            var exact = fit.Where(c => string.Equals(c.Name, text, StringComparison.OrdinalIgnoreCase)).ToList();
            return exact.Count > 0 ? exact : fit.Where(c => c.Name.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
        }

        /// <summary>Goes on with the prototype that was typed. When several have that name, the user picks one.</summary>
        private void PickTarget(ProtoInfo from, Action<ProtoInfo> then)
        {
            List<ProtoInfo> found = TargetsOf(from, replaceTarget);
            string problem = found.Count == 0 ? "Type the number or the name of a prototype of the same kind." : found.Count == 1 ? ProtoReplace.Problem(from, found[0])
                : found.Count > MostProtoChoices ? found.Count + " prototypes have that in their name. Type more of the name, or the number." : null;
            if (problem != null) { ShowMessage("Replace " + NameOf(from), problem); return; }
            if (found.Count == 1) { then(found[0]); return; }
            ShowChoices("Which one?", "Several prototypes fit \"" + replaceTarget.Trim() + "\".", found.Select(p => p.DisplayLabel).ToArray(),
                picked => then(found.First(p => p.DisplayLabel == picked)));
        }
    }
}
