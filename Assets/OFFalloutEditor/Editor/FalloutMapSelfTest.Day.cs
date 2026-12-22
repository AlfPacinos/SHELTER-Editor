using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    /// <summary>Self tests for a critter's day: the script is played hour by hour in a small world.</summary>
    public static partial class FalloutMapSelfTest
    {
        private sealed class DayWorld
        {
            public int Time, At, Face, Player = 500, Follows;
            public bool Hidden, Sees, Dead;
            public readonly List<string> Did = new List<string>();
            public readonly HashSet<int> Blocked = new HashSet<int>();
            public readonly Dictionary<int, int> Globals = new Dictionary<int, int>();
            public readonly ScriptPlayer Play;
            private readonly Random dice = new Random(5);

            public DayWorld(byte[] script, byte[] msg)
            {
                Dictionary<int, string> words = Words(DialogueDocument.Read("A.MSG", msg));
                Play = new ScriptPlayer(ScriptCode.Read(script), 1, 1, n => "") { World = (name, a) => Answer(name, a, words) };
                foreach (string v in new[] { "day_part", "day_step", "day_next", "day_tries", "guard_count", "guard_next" }) Play.Set(v, 0);
            }

            public int Hour { get { return Time / 36000 % 24; } }

            /// <summary>Lets time go by until the hour, a second at a time.</summary>
            public List<int> Until(int hour, int minute = 0)
            {
                var been = new List<int>();
                int end = (hour * 60 + minute) * 600;
                while (Time < end) { Time += 10; Play.Do("critter_p_proc"); if (been.Count == 0 || been[been.Count - 1] != At) been.Add(At); }
                return been;
            }

            private object Answer(string name, List<object> a, Dictionary<int, string> words)
            {
                int I(int i) { return a[i] is int n ? n : 0; }
                switch (name)
                {
                    case "self_obj": return "<self>";
                    case "dude_obj": return "<dude>";
                    case "game_time": return Time;
                    case "game_time_hour": return Hour * 100 + Time / 600 % 60;
                    case "obj_pid": return 1;
                    case "party_member_obj": return Follows;
                    case "anim_busy": case "elevation": return 0;
                    case "critter_state": return Dead ? 1 : 0;
                    case "tile_num": return (string)a[0] == "<self>" ? At : Player;
                    // A world in one line: a hex is as far away as its number says.
                    case "tile_distance": return Math.Abs(I(0) - I(1));
                    case "tile_distance_objs": return Math.Abs(At - Player);
                    case "tile_num_in_direction": return I(0) + (I(1) < 3 ? I(2) : -I(2));
                    case "random": return dice.Next(I(0), I(1) + 1);
                    case "has_trait": return Face;
                    case "obj_can_see_obj": return Sees ? 1 : 0;
                    case "global_var": return Globals.TryGetValue(I(0), out int v) ? v : 0;
                    case "local_var": case "set_local_var": return 0;
                    case "message_str": return words[I(1)];
                    case "animate_move_obj_to_tile": if (!Blocked.Contains(I(1))) At = I(1); return 0;
                    case "move_to": At = I(1); Did.Add("put on " + At); return 0;
                    case "anim": if (I(1) == 1000) Face = I(2); return 0;
                    case "set_obj_visibility": Hidden = I(1) == 1; return 0;
                    case "float_msg": Did.Add("says " + a[1]); return 0;
                    case "attack_complex": Did.Add("attacks"); return 0;
                    case "display_msg": Did.Add("old " + a[0]); return 0;
                    default: return null;
                }
            }
        }

        private static SceneryScript GuardDay()
        {
            var s = new SceneryScript { Title = "Guard", Name = "DGUARD1" };
            CritterDay d = s.Day;
            d.On = true;
            d.Parts.Add(new DayPart { Hour = 20, Kind = DayKind.Away, Hexes = { 100 } });
            d.Parts.Add(new DayPart { Hour = 6, Kind = DayKind.Stand, Hexes = { 200 }, Facing = 4 });
            d.Parts.Add(new DayPart { Hour = 9, Kind = DayKind.Round, Hexes = { 300, 310, 320 }, Wait = 20 });
            d.Parts.Add(new DayPart { Hour = 15, Kind = DayKind.Wander, Hexes = { 400 }, Radius = 6, Wait = 3 });
            d.Guards = true;
            d.GuardHex = 700; d.GuardRadius = 5; d.Warnings = 2; d.GuardWait = 8;
            d.MayPass.Add(new DialogueCondition { Kind = CondKind.GlobalVar, Ref = 5, Op = CondOp.AtLeast, Value = 1 });
            return s;
        }

        private static void TestDay()
        {
            SceneryScript s = GuardDay();
            Check(s.Problems().Count == 0, "Critter's day: a full day has no problems (" + string.Join("; ", s.Problems()) + ")");
            SceneryScript bad = GuardDay().Copy();
            bad.Day.Parts[0].Hour = 6; bad.Day.Parts[2].Hexes.Clear(); bad.Day.Parts[3].Radius = 0; bad.Day.WarnSays = "";
            Check(bad.Problems().Count == 4 && s.Copy().Day.Parts[2].Hexes.Count == 3, "Critter's day: twice the same hour, no hex, no room to wander and no warning are found (" + string.Join("; ", bad.Problems()) + ")");
            string sslc = Environment.GetEnvironmentVariable("OF_SSLC");
            if (string.IsNullOrEmpty(sslc) || !File.Exists(sslc)) return;
            string dir = Path.Combine(Path.GetTempPath(), "of_day_" + Guid.NewGuid().ToString("N"));
            try
            {
                WriteTestDat(Path.Combine(dir, "master.dat"), "maps/one.map", "X");
                string scripts = Path.Combine(dir, "data", "scripts"), old = Path.Combine(dir, "oldman.ssl");
                Directory.CreateDirectory(scripts);
                File.WriteAllText(old, "variable day_next := 7;\r\nprocedure start;\r\nprocedure critter_p_proc;\r\nprocedure map_enter_p_proc;\r\nprocedure talk_p_proc;\r\nprocedure start begin end\r\nprocedure critter_p_proc begin\r\n   display_msg(\"always\");\r\nend\r\nprocedure map_enter_p_proc begin\r\n   display_msg(\"enters\");\r\nend\r\nprocedure talk_p_proc begin\r\n   display_msg(\"talks\");\r\nend\r\n");
                DialogueExport.RunCompiler(sslc, old, Path.Combine(scripts, "oldman.int"), out _);
                File.WriteAllText(Path.Combine(scripts, "scripts.lst"), "obj_dude.int    ; player # local_vars=0\r\noldman.int ; x # local_vars=2\r\n");
                using (GameFileSystem fs = GameFileSystem.Open(dir))
                {
                    string report = s.Export(fs, sslc, out bool compiled);
                    Check(compiled, "Critter's day: the script compiles" + (compiled ? "" : ": " + report));
                    if (!compiled) return;
                    PlayDay(fs, "dguard1");
                    PlayGuard(fs, "dguard1");
                    SceneryScript back = SceneryScript.Load(fs, "DGUARD1");
                    Check(back.Day.On && back.Day.Parts.Count == 4 && back.Day.MayPass.Count == 1, "Critter's day: it can be opened again");

                    foreach (bool drop in new[] { false, true })
                    {
                        SceneryScript t = GuardDay();
                        t.Name = drop ? "DGUARD3" : "DGUARD2"; t.BaseName = "oldman"; t.Day.DropOld = drop;
                        report = t.Export(fs, sslc, out compiled);
                        if (!compiled) { Check(false, "Critter's day: joined with an old script: " + report); return; }
                        var w = new DayWorld(fs.ReadFile("scripts/" + t.Name.ToLowerInvariant() + ".int"), fs.ReadFile("text/english/dialog/" + t.Name.ToLowerInvariant() + ".msg")) { Time = 7 * 36000 };
                        w.Play.Do("map_enter_p_proc"); w.Play.Do("talk_p_proc"); w.Play.Do("critter_p_proc");
                        string did = string.Join("; ", w.Did);
                        Check(did == "old enters; put on 200; old talks" + (drop ? "" : "; old always") && w.Face == 4, "Critter's day: " + (drop ? "the old script's own walking can be left out" : "the old script goes on beside it") + " (" + did + ")");
                    }
                }
            }
            finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
        }

        private static DayWorld World(GameFileSystem fs, string name) { return new DayWorld(fs.ReadFile("scripts/" + name + ".int"), fs.ReadFile("text/english/dialog/" + name + ".msg")); }

        private static void PlayDay(GameFileSystem fs, string name)
        {
            DayWorld w = World(fs, name);
            w.Play.Do("map_enter_p_proc");
            bool night = w.At == 100 && w.Hidden;
            w.Until(6, 1);
            bool morning = w.At == 200 && w.Face == 4 && !w.Hidden;
            w.Until(9, 1);
            List<int> round = w.Until(9, 10);
            bool rounds = round.Distinct().OrderBy(h => h).SequenceEqual(new[] { 300, 310, 320 }) && round.Count > 12 && Enumerable.Range(1, round.Count - 1).All(i => (round[i] - 300) / 10 == ((round[i - 1] - 300) / 10 + 1) % 3);
            w.Blocked.Add(310);
            bool past = w.Until(9, 20).Count(h => h == 320) > 2;
            w.Until(15, 1);
            List<int> free = w.Until(16);
            bool wanders = free.Distinct().Count() > 6 && free.All(h => Math.Abs(h - 400) <= 6);
            w.Until(20, 1);
            bool gone = w.At == 100 && w.Hidden;
            Check(night && morning && rounds && past && wanders && gone, "Critter's day: a day played hour by hour: gone, stands, walks its round past a blocked hex, wanders, gone (" + night + morning + rounds + past + wanders + gone + ")");
            DayWorld late = World(fs, name), dead = World(fs, name), mate = World(fs, name);
            late.Time = 10 * 36000; late.Play.Do("map_enter_p_proc");
            dead.Dead = true; dead.At = 5; dead.Play.Do("map_enter_p_proc");
            mate.Follows = 1; mate.At = 5; mate.Play.Do("map_enter_p_proc"); mate.Until(10);
            Check(late.At == 300 && dead.At == 5 && mate.At == 5, "Critter's day: it is in its place when the player arrives; the dead and followers are left alone");
        }

        private static void PlayGuard(GameFileSystem fs, string name)
        {
            DayWorld w = World(fs, name);
            w.Time = 7 * 36000; w.At = 200; w.Player = 703;
            w.Until(7, 1);
            bool blind = w.Did.Count == 0;
            w.Sees = true;
            w.Until(7, 1); w.Time += 10; w.Play.Do("critter_p_proc");
            string first = string.Join("; ", w.Did);
            int start = w.Time;
            while (w.Time < start + 240) { w.Time += 10; w.Play.Do("critter_p_proc"); }
            string all = string.Join("; ", w.Did);
            w.Did.Clear(); w.Player = 720; w.Time += 100; w.Play.Do("critter_p_proc"); w.Player = 700; w.Play.Do("critter_p_proc");
            string back = string.Join("; ", w.Did);
            w.Did.Clear(); w.Globals[5] = 1; w.Time += 1000; w.Play.Do("critter_p_proc");
            Check(blind && first == "says Stay back." && all.StartsWith("says Stay back.; says Stay back.; says I warned you!; attacks") && back == "says Stay back." && w.Did.Count == 0, "Critter's day: a guard warns twice, then attacks; it starts over when the player goes away, and lets friends pass (" + blind + " | " + first + " | " + all + " | " + back + " | " + w.Did.Count + ")");
        }
    }
}
