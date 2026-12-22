using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    [Serializable]
    public sealed class TestAmount { public int Id = -1, Value = 1; }

    /// <summary>
    /// "Test from here": where the player starts in a test and what they have. The place is written into the test copy of the map.
    /// The rest is a global script of sfall that runs once, when the new game has begun. Restore game files takes both away.
    /// </summary>
    [Serializable]
    public sealed class TestStart
    {
        public const string ScriptName = "gl_shtst";
        /// <summary>The clock of a new game, and how long after that the script may still act: a game loaded later is left alone.</summary>
        private const int NewGame = 302400, Grace = 600;

        public int Hex = -1, Level;
        public bool Equip;
        public int Xp;
        public List<TestAmount> Items = new List<TestAmount>(), Skills = new List<TestAmount>(), Special = new List<TestAmount>(), Globals = new List<TestAmount>();

        public bool HasPlace { get { return Hex >= 0; } }
        public bool GivesThings { get { return Equip && (Xp > 0 || Items.Count + Skills.Count + Special.Count + Globals.Count > 0); } }

        /// <summary>The map as the test needs it. The map in the editor stays as it is.</summary>
        public byte[] MapFor(FalloutMap map, Func<int, int?> subtypes)
        {
            if (!HasPlace) return FalloutMapIO.WriteBytes(map, subtypes);
            int hex = map.EnteringTile, level = map.EnteringElevation;
            try { map.EnteringTile = Hex; map.EnteringElevation = Level; return FalloutMapIO.WriteBytes(map, subtypes); }
            finally { map.EnteringTile = hex; map.EnteringElevation = level; }
        }

        public List<string> Problems(FalloutMap map, int globals)
        {
            var list = new List<string>();
            if (HasPlace && (Hex >= MapConstants.HexCount || !map.HasElevation(Level))) list.Add("The start hex is not on this map.");
            if (!Equip) return list;
            if (Items.Any(i => i.Id < 0)) list.Add("Choose the item for every item row.");
            if (Items.Any(i => i.Value < 1)) list.Add("The player needs at least 1 of each item.");
            if (Skills.Any(s => s.Id < 0 || s.Id > 17 || s.Value < 0 || s.Value > 300)) list.Add("Skills go from 0 to 300.");
            if (Special.Any(s => s.Id < 0 || s.Id > 6 || s.Value < 1 || s.Value > 10)) list.Add("SPECIAL values go from 1 to 10.");
            if (Globals.Any(g => g.Id < 0 || globals > 0 && g.Id >= globals)) list.Add("Choose the quest or variable for every row.");
            return list;
        }

        public string Source()
        {
            var sb = new StringBuilder("/* Written by S.H.E.L.T.E.R. for Test in Game. Restore game files deletes it. */\r\n\r\nvariable item_obj;\r\n\r\nprocedure start;\r\nprocedure start begin\r\n");
            sb.Append("   if (game_time < ").Append(NewGame + Grace).Append(") then begin\r\n");
            void Line(string s) { sb.Append("      ").Append(s).Append("\r\n"); }
            foreach (TestAmount g in Globals) Line("set_global_var(" + g.Id + ", " + g.Value + ");");
            foreach (TestAmount s in Special) Line("item_obj := set_critter_stat(dude_obj, " + s.Id + ", " + s.Value + " - get_critter_stat(dude_obj, " + s.Id + "));");
            foreach (TestAmount s in Skills) Line("critter_mod_skill(dude_obj, " + s.Id + ", " + s.Value + " - has_skill(dude_obj, " + s.Id + "));");
            foreach (TestAmount i in Items)
            {
                if (i.Id == DialogueRules.ProtoCaps) { Line("item_obj := item_caps_adjust(dude_obj, " + i.Value + ");"); continue; }
                Line("item_obj := create_object_sid(" + i.Id + ", 0, 0, -1);");
                Line("add_mult_objs_to_inven(dude_obj, item_obj, " + i.Value + ");");
            }
            if (Xp > 0) Line("give_exp_points(" + Xp + ");");
            // The map's own script may have moved the player.
            if (HasPlace) Line("move_to(dude_obj, " + Hex + ", " + Level + ");");
            return sb.Append("   end\r\nend\r\n").ToString();
        }

        public byte[] Compile(string compilerPath)
        {
            string dir = Path.Combine(Path.GetTempPath(), "shelter_test_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string ssl = Path.Combine(dir, ScriptName + ".ssl"), made = Path.Combine(dir, ScriptName + ".int");
                File.WriteAllBytes(ssl, Encoding.GetEncoding(28591).GetBytes(Source()));
                string log = DialogueExport.RunCompiler(compilerPath, ssl, made, out bool ok);
                if (!ok) throw new InvalidDataException("The compiler reported a problem with the script for the test:\n" + log);
                return File.ReadAllBytes(made);
            }
            finally { Directory.Delete(dir, true); }
        }
    }
}
