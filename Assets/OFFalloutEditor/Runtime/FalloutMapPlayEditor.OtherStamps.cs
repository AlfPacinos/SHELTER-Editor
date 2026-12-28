using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Stamps that were cut from another game: that game is opened beside the open one, and what is missing is brought over.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private const string TakeTiles = "Add its tiles", NearTiles = "Use the closest tiles of my game";
        /// <summary>The set the other game was opened for.</summary>
        private StampLibrary.Set stampOtherSet;
        private int otherStampsPlaced;

        private bool StampIsOther { get { return stampSet != null && stampSet == stampOtherSet && otherSide != null; } }

        private void OpenOtherSet(StampLibrary.Set set)
        {
            if (set == stampOtherSet && otherSide != null) { ShowStampSet(set); return; }
            AskOtherGame("Where is this game?", "The stamps of " + set.Name + " are made of pieces of that game, so it must be on this computer too. It is only read.", () =>
            {
                if (set.In(otherSide.Fs, otherSide.Db) == StampLibrary.Fit.No)
                {
                    ShowMessage("Another game", "The stamps of " + set.Name + " were not cut from " + OtherName + ". Click " + set.Name + " again and choose its own folder.");
                    return;
                }
                stampPictures.Clear();
                stampOtherSet = set;
                ShowStampSet(set);
            });
        }

        private static FalloutGame GameOf(GameFileSystem fs) { return fs.IsFallout1 ? FalloutGame.Fallout1 : FalloutGame.Fallout2; }

        /// <summary>Says what the stamp needs, brings it over and puts the stamp on the mouse.</summary>
        private void PlaceOtherStamp(StampLibrary.Item item)
        {
            StampFile file = StampFile.Read(item.Path);
            StampFile.Variant v = file.variants[0];
            int[] pids = v.objects.Select(o => unchecked((int)o.proPid)).ToArray();
            // When there is not room for all tiles, the ones used most come along.
            int[] tiles = v.floor.Concat(v.roof).GroupBy(t => t.tileId).OrderByDescending(g => g.Count()).Select(g => g.Key).ToArray();
            PieceImport import = Importer();
            PieceImport.Plan plan = import.Make(pids, tiles, true);
            if (plan.Empty) { PutOtherStamp(item, file, import, plan); return; }
            string text = "Close the game first.\n\n" + item.Name + " needs " + PlanText(import, plan);
            if (plan.Nearest.Count > 0)
                text += "\n\nThere is no room for " + Many(plan.Nearest.Count, "more tile", "more tiles") + ". The closest one of your game is used there.";
            if (plan.Refused.Count > 0) text += "\n\n" + Many(plan.Refused.Count, "piece stays", "pieces stay") + " behind: " + string.Join(" ", plan.Refused.Values.Distinct());
            if (plan.NewTiles == 0) { ShowConfirm("Bring this stamp into your game?", text, () => PutOtherStamp(item, file, import, plan)); return; }
            ShowChoices("Bring this stamp into your game?", text, new[] { TakeTiles, NearTiles }, pick =>
                PutOtherStamp(item, file, import, pick == TakeTiles ? plan : import.Make(pids, tiles, false)));
        }

        private void PutOtherStamp(StampLibrary.Item item, StampFile file, PieceImport import, PieceImport.Plan plan)
        {
            if (!BringOver(import, plan)) return;
            string from = stampSet.Name;
            if (!PutOnMouse(item, file.Converted(plan, protos))) return;
            otherStampsPlaced++;
            statusMessage += plan.Nearest.Count > 0 ? " " + Many(plan.Nearest.Count, "tile is", "tiles are") + " the closest of your game." : "";
            statusMessage += " Name the makers of " + from + " when you share your map.";
        }
    }
}
