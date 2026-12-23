using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace OFFalloutEditor
{
    /// <summary>The rules for the code itself, as AGENTS.md has them.</summary>
    public static partial class FalloutMapSelfTest
    {
        private const int AimScriptLines = 300, MaxScriptLines = 400, MaxLineLength = 160;
        /// <summary>Lines that were too long when the rule came. This number only goes down: lower it when old lines are split.</summary>
        private const int OldLongLines = 1532;

        private static void TestCodeRules()
        {
            var files = Directory.GetFiles(Path.Combine(UnityEngine.Application.dataPath, "OFFalloutEditor"), "*.cs", SearchOption.AllDirectories)
                .Select(f => (name: Path.GetFileName(f), lines: File.ReadAllLines(f))).ToList();
            string over = string.Join(", ", files.Where(f => f.lines.Length > MaxScriptLines).Select(f => f.name + " " + f.lines.Length));
            string near = string.Join(", ", files.Where(f => f.lines.Length > AimScriptLines).Select(f => f.name + " " + f.lines.Length));
            Check(over.Length == 0, "Code: no script is longer than " + MaxScriptLines + " lines " + over
                + (near.Length > 0 ? " (over the aim of " + AimScriptLines + ": " + near + ")" : ""));

            var tooLong = files.Select(f => (f.name, count: f.lines.Count(l => LengthWithoutTexts(l) > MaxLineLength))).Where(f => f.count > 0).ToList();
            int now = tooLong.Sum(f => f.count);
            string most = string.Join(", ", tooLong.OrderByDescending(f => f.count).Take(5).Select(f => f.name + " " + f.count));
            Check(now <= OldLongLines, "Code: no new line is longer than " + MaxLineLength + " letters, texts not counted (" + now + " now, " + OldLongLines + " old ones allowed"
                + (now > OldLongLines ? "; most in " + most : "") + ")");
            Check(LengthWithoutTexts("a(\"b\\\"c\", 'd');") == 11, "Code: the length of a line leaves its texts out");
        }

        /// <summary>Tips, help and tutorial lines are long texts, not long code.</summary>
        private static int LengthWithoutTexts(string line)
        {
            return Regex.Replace(line, "\"(?:[^\"\\\\]|\\\\.)*\"", "\"\"").Length;
        }
    }
}
