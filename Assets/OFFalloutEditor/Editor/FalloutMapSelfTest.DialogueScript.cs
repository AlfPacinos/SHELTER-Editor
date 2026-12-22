using System;
using System.IO;
using System.Linq;

namespace OFFalloutEditor
{
    public static partial class FalloutMapSelfTest
    {
        /// <summary>The result "Run script": checked before export, written as a procedure of its own, kept in the saved dialogue.</summary>
        private static void TestDialogueScript()
        {
            const string good = "variable n;\nn := local_var(6) + 1; // procedure begin (\nset_local_var(6, n);\nif (n > 2) then begin\n   display_msg(\"The end (begin\");\nend";
            string[] bad = { "", "// only a note", "display_msg(\"hi);", "/* open", "if (1) then begin\n   give_exp_points(5);", "give_exp_points((5);", "give_exp_points(5)", "procedure x begin\nend" };
            Check(DialogueScript.Problem(good) == null && DialogueScript.Problem(DialogueScript.Example) == null, "A good script passes the check, also with brackets and \"begin\" inside texts and notes");
            string[] missed = bad.Where(b => DialogueScript.Problem(b) == null).ToArray();
            Check(missed.Length == 0, "Scripts that would not compile are found" + (missed.Length > 0 ? "; missed: " + string.Join(" | ", missed) : " (" + bad.Length + " kinds)"));
            Check(DialogueScript.Tidy("\u201Chi\u201D\r\n") == "\"hi\"", "Curly quotes from other programs become straight ones");

            DialogueGraph g = TalkGraph(out DialogueNode hello, out DialogueNode shop, out DialogueNode rude);
            hello.Replies[0].Actions.Add(new DialogueAction { Kind = ActionKind.RunScript, Text = good });
            shop.OnEnter.Add(new DialogueAction { Kind = ActionKind.RunScript, Text = DialogueScript.Example });
            g = DialogueGraph.FromJson(g.ToJson());
            hello = g.Nodes[0];
            Check(hello.Replies[0].Actions[0].Kind == ActionKind.RunScript && hello.Replies[0].Actions[0].Text == good && g.Validate().Count == 0, "A script is kept when the dialogue is saved and opened");
            Check(g.LocalVarCount() == 8 && g.QuietVar == 7, "Local variables used in a script are counted, and the editor's own takes the next one");
            string ssl = DialogueExport.WriteSsl(g).Replace("\r\n", "\n");
            string reply = ssl.Substring(ssl.LastIndexOf("procedure Node1_0 begin", StringComparison.Ordinal));
            Check(ssl.Contains("procedure OwnScript1;\n") && ssl.Contains("procedure OwnScript2 begin\n   " + DialogueScript.Example + "\nend\n") && reply.IndexOf("call OwnScript1;", StringComparison.Ordinal) is int run && run > 0 && run < reply.IndexOf("call Node2;", StringComparison.Ordinal),
                "The exported reply runs its script, then goes on to the next node");
            string dir = Path.Combine(Path.GetTempPath(), "of_sslc_test");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "tstown.ssl"), DialogueExport.WriteSsl(g));

            var sim = new DialogueSim(g, new TestCharacter(), 1);
            sim.Start();
            sim.Choose(0);
            Check(sim.Current != null && sim.Current.Id == 2 && sim.Transcript.Any(t => t.Contains("Your script runs here")), "The test says where a script runs, and goes on");
            hello.Replies[0].Actions[0].Text = "give_exp_points(5)";
            Check(g.Validate().Any(v => v.Contains("does not end with ;")), "A broken script stops the export and says why");
        }
    }
}
