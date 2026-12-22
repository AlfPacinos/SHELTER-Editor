using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace OFFalloutEditor
{
    /// <summary>Self tests for how a follower grows, fights and speaks in a fight, on copies of the game's own files.</summary>
    public static partial class FalloutMapSelfTest
    {
        private static void TestFightSetup(string root, string dir)
        {
            string data = Path.Combine(dir, "data"), file;
            void Put(string rel, byte[] d) { string p = Path.Combine(data, rel); Directory.CreateDirectory(Path.GetDirectoryName(p)); File.WriteAllBytes(p, d); }
            const int pid = 0x01000003;
            int critters;
            using (GameFileSystem real = GameFileSystem.Open(root))
            {
                ProtoDatabase.Load(real).TryGet(pid, out ProtoInfo p);
                file = "proto/critters/" + p.FileName;
                foreach (string rel in new[] { file, FollowerSetup.CritterList, "text/english/game/pro_crit.msg", FollowerSetup.Lines }) Put(rel, real.ReadFile(rel));
                Put("data/ai.txt", real.ReadFile(FollowerSetup.Packets));
                critters = ProtoDatabase.SplitLines(real.ReadFile(FollowerSetup.CritterList)).Length;
            }
            using (GameFileSystem fs = GameFileSystem.Open(dir))
            {
                string Text(string rel) { return Encoding.GetEncoding(28591).GetString(fs.ReadFile(rel)); }
                int Number(byte[] d, int at) { return d[at] << 24 | d[at + 1] << 16 | d[at + 2] << 8 | d[at + 3]; }
                ProtoDatabase db = ProtoDatabase.Load(fs);
                FollowerSetup f = FollowerSetup.Load(fs, pid, "Tester");
                string aiBefore = Text(FollowerSetup.Packets);
                f.Steps = 2; f.Hp = 12; f.Mood = 1; f.BestWeapon = 4;
                f.Says[0] = "Ouch!\nThat hurt.\n"; f.Says[1] = "I'm out of here!";
                byte[] was = fs.ReadFile(file);
                f.Save(fs, db);
                string ai = Text(FollowerSetup.Packets);
                List<int> numbers = Regex.Matches(ai, @"^packet_num=(\d+)", RegexOptions.Multiline).Cast<Match>().Select(m => int.Parse(m.Groups[1].Value)).ToList();
                string aggressive = Regex.Match(ai, @"\[SHELTER 3 AGGRESSIVE\][^\[]*").Value;
                byte[] now = fs.ReadFile(file);
                Check(ai.StartsWith(aiBefore.TrimEnd()) && numbers.Distinct().Count() == numbers.Count && numbers.Max() == f.FirstPacket + 4 && Number(now, 0x24) == f.FirstPacket + 1 && aggressive.Contains("disposition=aggressive") && aggressive.Contains("best_weapon=ranged"),
                    "Follower fights: five combat packets are added with numbers of their own, and the critter uses the chosen one");
                // The game reads every packet or none: each needs all the numbers the others have.
                string[] Keys(string section) { return Regex.Matches(section, @"^(\w+)=-?\d+", RegexOptions.Multiline).Cast<Match>().Select(m => m.Groups[1].Value).ToArray(); }
                string lost = string.Join(", ", Keys(Regex.Match(aiBefore, @"\[PARTY SULIK CUSTOM\][^\[]*").Value).Except(Keys(aggressive)));
                Check(lost.Length == 0, "Follower fights: a packet has every number the game asks for" + (lost.Length == 0 ? "" : ", but not " + lost));
                DialogueDocument said = DialogueDocument.Read("COMBATAI.MSG", fs.ReadFile(FollowerSetup.Lines));
                Check(said.Entries.Any(e => e.Id == f.FirstLine + 1 && e.Text == "That hurt.") && aggressive.Contains("hit_torso_start=" + f.FirstLine) && aggressive.Contains("hit_torso_end=" + (f.FirstLine + 1)) && aggressive.Contains("run_end=" + (f.FirstLine + 10)) && aggressive.Contains("attack_start=2") && aggressive.Contains("attack_end=0"),
                    "Follower fights: its lines are in the game, and moments without a line stay silent");
                string[] list = ProtoDatabase.SplitLines(fs.ReadFile(FollowerSetup.CritterList));
                byte[] second = fs.ReadFile("proto/critters/" + list[critters + 1].Trim());
                const int hp = 0x30 + 35 * 4 + 28;
                Check(list.Length == critters + 2 && f.StepPids[1] == (1 << 24 | critters + 2) && Number(second, 0) == f.StepPids[1] && Number(second, hp) == Number(was, hp) + 24 && second.Length == was.Length && Text(FollowerList.List).Contains("level_pids=" + f.StepPids[0] + "," + f.StepPids[1]),
                    "Follower fights: each step it grows is a stronger copy of the critter");
                FollowerSetup again = FollowerSetup.Load(fs, pid, "Tester");
                again.Hp = 20;
                again.Save(fs, ProtoDatabase.Load(fs));
                second = fs.ReadFile("proto/critters/" + list[critters + 1].Trim());
                Check(ProtoDatabase.SplitLines(fs.ReadFile(FollowerSetup.CritterList)).Length == critters + 2 && Text(FollowerSetup.Packets).TrimEnd() == ai.TrimEnd() && Number(second, hp) == Number(was, hp) + 40, "Follower fights: changing it again uses the same numbers");
                foreach (string p in Directory.GetFiles(data, "*.pro", SearchOption.AllDirectories)) File.SetAttributes(p, FileAttributes.Normal);
            }
        }
    }
}
