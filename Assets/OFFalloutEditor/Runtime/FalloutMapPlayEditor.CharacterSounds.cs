using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Whose sounds a new character makes when it fights, gets hurt and falls.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private List<string> soundCritters;
        private string[] soundNames;
        private GameFileSystem soundsOf;

        private void DrawCharacterSounds()
        {
            if (gameFs == null || protos == null) return;
            if (soundsOf != gameFs)
            {
                soundsOf = gameFs;
                soundCritters = CritterSounds.Critters(gameFs);
                soundNames = soundCritters.Select(SoundName).ToArray();
            }
            if (soundCritters.Count == 0) { Mini("This game has no list of sounds, so it cannot get other ones."); return; }
            string auto = chr.Sort == 2 ? "Those of the critter it copies" : "The game's " + (chr.Sort == 0 ? "male" : "female") + " voices";
            var choices = new List<string> { auto };
            if (chr.Sort == 2) choices.Add("None");
            int first = choices.Count;
            choices.AddRange(soundNames);
            int at = SoundChoice(chr, soundCritters, first);
            GUILayout.Label("Sounds", miniStyle);
            int picked = Pick("chrsounds", at, choices.ToArray(), 0);
            if (picked != at) chr.SoundsOf = picked == 0 ? CritterSounds.Like : picked < first ? CritterSounds.None : soundCritters[picked - first];
            if (chr.Sort != 2 || picked != 0 || !protos.TryGet(chr.Like, out ProtoInfo like)) return;
            string art = System.IO.Path.GetFileName(canvas.Art.ResolveObjectArt(like.Fid) ?? "");
            if (art.Length >= 6 && !soundCritters.Contains(art.Substring(0, 6).ToLowerInvariant())) Mini("That critter has no sounds of its own. Choose another one here, or it stays silent.");
        }

        /// <summary>The line of the list that is chosen: the usual sounds, none, or a critter.</summary>
        public static int SoundChoice(CharacterProject p, List<string> critters, int first)
        {
            int critter = critters.IndexOf(p.SoundsOf ?? CritterSounds.Like);
            return critter >= 0 ? critter + first : p.SoundsOf == CritterSounds.None && p.Sort == 2 ? 1 : 0;
        }

        private string SoundName(string art)
        {
            ProtoInfo p = protos.Catalog.FirstOrDefault(c => PidUtil.TypeOf(c.Pid) == (int)ObjectType.Critter
                && System.IO.Path.GetFileName(canvas.Art.ResolveObjectArt(c.Fid) ?? "").StartsWith(art, StringComparison.OrdinalIgnoreCase));
            return p == null ? art : p.Name + " (" + art + ")";
        }
    }
}
