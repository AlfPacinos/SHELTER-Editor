using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>New character screen: writing the character into the game, and picking it for the map.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private void AskAddCharacter()
        {
            CharacterImport.Enter(gameFs, chr);
            chrBuildAt = 0f;
            BuildCharacter();
            if (chrProblems.Count > 0) { ShowMessage("Not ready yet", string.Join("\n", chrProblems)); return; }
            bool update = chrStanding != CharacterImport.Standing.New;
            List<string> borrowed = chrSet.Moves.Where(m => m.Value.Source == MoveSource.Borrowed).Select(m => CritterCodes.Find(m.Key).Name).ToList();
            bool newStats = update && (chr.WrittenLike != chr.Like || chr.WrittenScript != chr.KeepScript);
            string text = "Close the game first.\n\nThis writes into " + gameFs.WriteFolder + ":\n"
                + "- its pictures: art\\critters\\" + chr.ArtName + "*.frm\n"
                + (update && !newStats ? "" : "- its prototype in proto\\critters" + (newStats ? ". The old one is made again: changes you made to it are lost, it is kept as .bak, .bak.2 and so on (up to 5 copies)" : ". It is read-only, or the game would delete it when it starts") + "\n")
                + "- its name in text\\english\\game\\pro_crit.msg\n"
                + (update ? "Its numbers stay, so maps that use it stay right.\n" : "- one line at the end of art\\critters\\critters.lst and proto\\critters\\critters.lst. No old line moves. These lines stay for good; correct the character later with Update in the game\n")
                + "Changed files of the game are kept as .bak, .bak.2 and so on (up to 5 copies).\n\n"
                + (chr.KeepScript ? "It also gets the script of the critter it copies, and may talk like it.\n" : "")
                + (chrSet.HasWeapon ? "" : "It fights with bare hands, as it has no weapon pictures.\n")
                + (borrowed.Count > 0 ? "It borrows pictures of " + chr.BorrowFrom + " for: " + string.Join(", ", borrowed) + ". They are art of the game: think of that before you share them.\n" : "")
                + "\nA mod with its own critter lists that you add or update later is hidden by these lists. This cannot be undone here.";
            ShowConfirm(update ? "Update " + chr.Name + " in the game?" : "Add " + chr.Name + " to the game?", text, AddCharacter);
        }

        private void AddCharacter()
        {
            List<string> files;
            // What is written is always the whole set, never a picture of a moment ago.
            var set = new CharacterSet(chr, Cutter, PictureOf, BorrowMove);
            try { files = CharacterImport.Write(gameFs, protos, chr, set); }
            catch (Exception ex)
            {
                // The project remembers how far it came, so a second try goes on from there.
                string lost = SaveAfterWriting();
                ShowMessage("The character was not added", ex.Message + "\n\nClose the game if it is running, then try again. What was written so far is used again." + lost);
                return;
            }
            string unsaved = SaveAfterWriting();
            int pid = chr.Pid;
            string name = chr.Name;
            ReloadGameFolder();
            if (!protos.TryGet(pid, out ProtoInfo proto)) { ShowMessage("The character was not found", "The files were written, but the game data does not show " + name + ". Load the game folder again." + unsaved); return; }
            if (unsaved.Length == 0) CloseCharacters();
            stripCategory = StripCategory.Critters;
            stripSearch = proto.Name;
            stripOrigin = "";
            stripPage = 0;
            selectedProto = proto;
            tool = ToolMode.Object;
            if (map != null) canvasDirty = true;
            statusMessage = "Placing " + proto.Name + ". Click a hex. Press R to rotate.";
            ShowMessage(name + " is in the game", (unsaved.Length > 0 ? unsaved.Trim() + "\n\n" : "") + "It is picked: click the map to place it. Later you find it under Critters.\n\nIts files in " + gameFs.WriteFolder + ". A mod with this character must bring all of them:\n" + string.Join("\n", files));
        }

        /// <summary>Saves the project, which knows now where the character stands. Returns a warning when that failed, or "".</summary>
        private string SaveAfterWriting()
        {
            if (SaveCharacter()) return "";
            return "\n\nIts project could not be saved: " + pendingModalMessage + "\nKeep it open and save it again. Without that you cannot update this character later.";
        }
    }
}
