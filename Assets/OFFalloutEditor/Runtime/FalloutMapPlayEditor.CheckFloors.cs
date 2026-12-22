using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>Check tab: the strip of bare ground at the back wall of houses drawn with an older version.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private List<BuildingKit> wallKits;
        private ProtoDatabase wallKitsFor;

        private BackFloors FindBackFloors(int e)
        {
            if (wallKits == null || wallKitsFor != protos) { wallKits = BackFloors.Kits(protos, canvas.Art); wallKitsFor = protos; }
            return BackFloors.Find(map, e, protos, wallKits);
        }

        private List<ValidationIssue> BareBackWalls()
        {
            var hints = new List<ValidationIssue>();
            if (protos == null || canvas.Art == null || moduleEdit != null) return hints;
            foreach (int e in map.PresentElevations())
                foreach (int tile in FindBackFloors(e).Spots)
                    hints.Add(new ValidationIssue
                    {
                        Severity = IssueSeverity.Info, Category = MapMissing.Category, Fix = MapFix.BackFloor, Tile = tile, Elevation = e,
                        Message = "A house has a strip of bare ground between its floor and its back wall.",
                        Many = "{0} houses have a strip of bare ground between their floor and their back wall."
                    });
            return hints;
        }

        private void FixBackFloors()
        {
            if (protos == null || canvas.Art == null) { FinishFix(new List<string>()); return; }
            StartMapStep();
            int houses = map.PresentElevations().ToList().Sum(e => FindBackFloors(e).Fill(map, e));
            FinishFix(houses == 0 ? new List<string>() : new List<string> { "The floor of " + houses + (houses == 1 ? " house" : " houses") + " now reaches the back wall." });
        }
    }
}
