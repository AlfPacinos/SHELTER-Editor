using System.IO;
using System.Linq;
using System.Text;

namespace OFFalloutEditor
{
    /// <summary>Reads the joined script back: every part must say what it said before.</summary>
    public sealed partial class ScriptLink
    {
        public void Check(byte[] result)
        {
            ScriptCode now = ScriptCode.Read(result);
            now.CheckMarks();
            if (now.Procedures.Count != old.Procedures.Count + added.Count || now.Globals.Count != old.Globals.Count + variables.Count) throw Wrong("its lists");
            for (int i = 0; i < now.Procedures.Count; i++)
            {
                ScriptProcedure p = now.Procedures[i];
                if (!p.HasBody) continue;
                bool isNew = i >= old.Procedures.Count;
                string from = null;
                bool fromOld = isNew ? kept.TryGetValue(p.Name, out from) : !replaced.TryGetValue(p.Name, out from);
                ScriptProcedure was = fromOld ? isNew ? old.Find(from) : old.Procedures[i] : made.Find(from ?? p.Name);
                if (Says(was, !fromOld) != Says(p, false)) throw Wrong(p.Name);
            }
        }

        private static InvalidDataException Wrong(string part) { return new InvalidDataException("Nothing was changed: the joined script did not read back right (" + part + ")."); }

        /// <summary>The code as text. Variables go by their number in the result: names are only a help for the reader.</summary>
        private string Says(ScriptProcedure p, bool isMade)
        {
            var sb = new StringBuilder();
            new ScriptText { GlobalName = e => e.Kind != ExprKind.Global ? e.Name : "g" + (isMade ? GlobalOf(e.Number) : e.Number) }.Procedure(sb, p);
            string text = sb.ToString();
            return text.Substring(text.IndexOf(" begin", System.StringComparison.Ordinal));
        }
    }
}
