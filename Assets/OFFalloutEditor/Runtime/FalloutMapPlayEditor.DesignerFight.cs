using System;
using System.Linq;
using UnityEngine;

namespace OFFalloutEditor
{
    /// <summary>How a follower grows, fights and speaks in a fight: the settings under Follower in the dialogue designer.</summary>
    public sealed partial class FalloutMapPlayEditor : MonoBehaviour
    {
        private static readonly string[] FightMoodNames = { "Berserk", "Aggressive", "Defensive", "Coward", "As set below" };
        private static readonly string[] FleeNames = { "At the first wound", "When lightly hurt", "When bleeding", "When badly hurt", "When nearly dead", "Never" };
        private static readonly string[] WeaponNames = { "No preference", "Only melee weapons", "Melee before guns", "Guns before melee", "Only guns", "Fists" };
        private static readonly string[] KeepNames = { "Stays close to the player", "Charges", "Shoots from afar", "Goes its own way", "Stays where it is" };
        private static readonly string[] TargetNames = { "Whoever attacks it", "The strongest enemy", "The weakest enemy", "Anybody", "The closest enemy" };
        private static readonly string[] DrugNames = { "None", "Stimpaks when a little hurt", "Stimpaks when badly hurt", "Sometimes", "Often", "Always" };
        private static readonly string[] MomentNames = { "When it is hit", "When it flees", "When it attacks", "When an attack misses it", "When it moves" };
        private FollowerSetup fight;
        private GameFileSystem fightFor;
        private bool fightOpen, fightKnown;

        /// <summary>All of this is about a kind of critter, so it needs an NPC on the map.</summary>
        private void DrawFightSetup()
        {
            GUILayout.Space(4);
            if (gameFs == null || gameFs.IsFallout1) return;
            MapObject npc = PickedCritter();
            if (npc == null) { Mini("To let it grow with the player and choose how it fights, select the NPC on the map and come back here."); return; }
            if (fightFor != gameFs || fight == null || fight.Pid != npc.Pid)
            {
                fightFor = gameFs;
                fight = FollowerSetup.Load(gameFs, npc.Pid, ObjectName(npc));
                fightKnown = FollowerList.Has(gameFs, npc.Pid);
            }
            if (GUILayout.Button(Tip(fightOpen ? "Hide levels and combat" : "Levels and combat...", "Fight setup"))) { fightOpen = !fightOpen; GUIUtility.ExitGUI(); }
            if (!fightOpen) { Mini(fightKnown ? ObjectName(npc) + " is in the game's list of companions: the player can tell it how to fight." : ObjectName(npc) + " keeps its strength and fights as its kind does."); return; }
            FollowerSetup f = fight;
            GUILayout.BeginVertical(boxStyle);
            Bold("Levels");
            f.Steps = Mathf.Clamp(IntField("Grows (0-6 times)", f.Steps), 0, 6);
            if (f.Steps > 0)
            {
                f.Every = Mathf.Max(1, IntField("Every ... player levels", f.Every));
                f.From = Mathf.Max(1, IntField("From player level", f.From));
                f.Hp = IntField("Hit points each time", f.Hp);
                f.Skill = IntField("All skills, % each time", f.Skill);
                f.Armor = IntField("Armor class each time", f.Armor);
                f.Damage = IntField("Melee damage each time", f.Damage);
            }
            Bold("In a fight");
            f.Mood = Pick("fightmood", f.Mood, FightMoodNames, 0);
            Mini("The player can change this in the game, with the combat control screen.");
            GUILayout.Label("Weapons"); f.BestWeapon = Pick("fightweapon", f.BestWeapon, WeaponNames, 0);
            if (f.Mood == 4)
            {
                GUILayout.Label("Distance"); f.Keeps = Pick("fightkeeps", f.Keeps, KeepNames, 0);
                GUILayout.Label("Attacks"); f.Targets = Pick("fighttargets", f.Targets, TargetNames, 0);
                GUILayout.Label("Flees"); f.FleeAt = Pick("fightflee", f.FleeAt, FleeNames, 0);
                GUILayout.Label("Drugs"); f.Drugs = Pick("fightdrugs", f.Drugs, DrugNames, 0);
            }
            Bold("What it says in a fight");
            Mini("One line for each thing it can say, up to 10. Empty: it says nothing.");
            for (int i = 0; i < MomentNames.Length; i++) { GUILayout.Label(MomentNames[i]); f.Says[i] = TextBox("fightsays" + i, f.Says[i], 36f); }
            f.Chance = Mathf.Clamp(IntField("Chance to speak, %", f.Chance), 0, 100);
            if (GUILayout.Button(Tip("Put it in the game", "Save fight setup"), accentStyleButton)) { AskFightSetup(npc); GUIUtility.ExitGUI(); }
            GUILayout.EndVertical();
        }

        private void AskFightSetup(MapObject npc)
        {
            string name = ObjectName(npc);
            bool games = fightKnown && fight.FirstPacket < 0;
            ShowConfirm("Levels and combat for " + name + "?", (games ? name + " is one of the companions of the game or of a mod. Its levels and its way to fight are replaced by yours.\n\n" : "")
                + name + " gets " + (fightKnown ? "its own" : "an entry in the game's list of companions and its own") + " combat settings (party.txt, ai.txt), lines (combatai.msg)" + (fight.Steps > 0 ? " and " + fight.Steps + " stronger copies, one for each time it grows" : "") + ". The old files are kept as .bak, .bak.2 and so on (up to 5 copies). Close the game first."
                + (fightKnown ? "" : "\n\nGames saved before this will not load any more. Start a new game, or do this before you begin to play.")
                + "\n\nThis is for the kind of critter: others of the same kind on any map fight the same way. For somebody special, make a character of their own first.", () =>
            {
                try
                {
                    string report = fight.Save(gameFs, protos);
                    int at = Array.IndexOf(ObjectLayouts.Labels(npc.Pid, SubtypeResolver(npc.Pid), map.Version), "AI packet");
                    if (at >= 0 && npc.Data != null && at < npc.Data.Length) { npc.Data[at] = fight.FirstPacket + fight.Mood; MarkDirty(); }
                    fightKnown = true;
                    ShowMessage("It is in the game", report + "\n\nNow save the map: the NPC on it remembers how it fights.");
                }
                catch (Exception ex) { fight = null; ShowMessage("Could not write it", ex.Message); }
            });
        }
    }
}
