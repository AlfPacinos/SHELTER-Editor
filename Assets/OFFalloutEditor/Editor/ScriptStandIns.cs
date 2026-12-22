using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace OFFalloutEditor
{
    /// <summary>For tests: a script made ready for the first script compiler, which knows neither sfall's commands nor #define.</summary>
    public static class ScriptStandIns
    {
        private static readonly HashSet<string> Known = new HashSet<string> { "abs", "get_sfall_global_int", "set_sfall_global", "get_ini_setting", "set_pc_extra_stat", "set_pc_base_stat", "show_iface_tag", "set_fake_perk", "set_critter_extra_stat", "set_critter_base_stat", "get_pc_extra_stat", "get_pc_base_stat", "get_critter_base_stat", "get_critter_extra_stat", "is_iface_tag_active" };

        public static string ForOldCompiler(string ssl)
        {
            foreach (Match m in Regex.Matches(ssl, @"^#define (\w+) \((-?\d+)\).*$", RegexOptions.Multiline)) ssl = Regex.Replace(ssl.Replace(m.Value, ""), @"\b" + m.Groups[1].Value + @"\b", "(" + m.Groups[2].Value + ")");
            var words = new HashSet<string>(Regex.Matches(ssl, @"\w+").Cast<Match>().Select(m => m.Value));
            var head = new StringBuilder();
            foreach (ScriptCommand c in ScriptCommands.All.Values.Where(c => (c.Code > 0x8155 || c.Name == "tokenize") && !c.Infix && !Known.Contains(c.Name) && words.Contains(c.Name)))
            {
                head.Append("procedure ").Append(c.Name).Append(c.Args > 0 ? "(" + string.Join(", ", Enumerable.Range(0, c.Args).Select(i => "variable a" + i)) + ")" : "").Append(" begin\r\nend\r\n");
                if (c.Args == 0) ssl = Regex.Replace(ssl, @"\b" + c.Name + @"\b(?!\()", c.Name + "()");
                ssl = Regex.Replace(ssl, @"^(\s*)" + c.Name + @"\(", "$1call " + c.Name + "(", RegexOptions.Multiline);
                ssl = Regex.Replace(ssl, @"\bcall " + c.Name + @"\(\);", "call " + c.Name + ";");
            }
            ssl = Regex.Replace(ssl, @"\bandalso\b", "and");
            ssl = Regex.Replace(ssl, @"\borelse\b", "or");
            // It stops when a line of the talk is the answer of a procedure.
            ssl = Regex.Replace(ssl, @", sprintf\(", ", \"\" + sprintf(");
            // The compiler reads no number as large as this one.
            ssl = ssl.Replace("0x80000000", "(-2147483647 - 1)");
            int at = ssl.IndexOf("\r\nprocedure ", System.StringComparison.Ordinal) + 2;
            return ssl.Insert(at, head.ToString());
        }
    }
}
