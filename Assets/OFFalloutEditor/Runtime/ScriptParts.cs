using System.Collections.Generic;

namespace OFFalloutEditor
{
    public enum ExprKind { Number, Decimal, Text, Local, Global, Shared, Command, Procedure, Either, AndAlso, OrElse }

    /// <summary>A value in a script: a number, a text, a variable, or something worked out from other values.</summary>
    public sealed class ScriptExpr
    {
        public ExprKind Kind;
        public int Number;
        public float Decimal;
        /// <summary>The text, the name of a variable, or the name of a command or procedure.</summary>
        public string Name = "";
        public ScriptCommand Command;
        public List<ScriptExpr> Args = new List<ScriptExpr>();
        /// <summary>The value that picks the procedure while the script runs, when a call does not name it.</summary>
        public ScriptExpr Picked;
        /// <summary>Where the number stands in the file; jumps are found by it.</summary>
        internal int At;
        /// <summary>How many statements came before this value, when it is the result of something that was done.</summary>
        internal int After = -1;

        public bool Is(string command, int args = -1) { return Kind == ExprKind.Command && Command.Name == command && (args < 0 || Args.Count == args); }

        /// <summary>A plain number, also one written as "minus 3".</summary>
        public bool IsNumber(out int value)
        {
            value = Number;
            if (Kind == ExprKind.Number) return true;
            if (!Is("-", 1) || Args[0].Kind != ExprKind.Number) return false;
            value = -Args[0].Number;
            return true;
        }

        public static ScriptExpr Of(int number) { return new ScriptExpr { Kind = ExprKind.Number, Number = number }; }
        public static ScriptExpr Of(string command, params ScriptExpr[] args)
        {
            foreach (ScriptCommand c in ScriptCommands.All.Values)
                if (c.Name == command && c.Args == args.Length) return new ScriptExpr { Kind = ExprKind.Command, Command = c, Name = c.Name, Args = new List<ScriptExpr>(args) };
            throw new KeyNotFoundException(command);
        }
    }

    public enum StepKind { Do, Set, If, While, Return, CallLater, Break, Continue }

    /// <summary>One statement of a script.</summary>
    public sealed class ScriptStep
    {
        public StepKind Kind;
        /// <summary>What is done, set, tested or returned.</summary>
        public ScriptExpr Value;
        /// <summary>The variable of "Set", or when a "CallLater" happens.</summary>
        public ScriptExpr Target;
        public List<ScriptStep> Then = new List<ScriptStep>(), Else = new List<ScriptStep>();
    }

    public sealed class ScriptProcedure
    {
        public const int Timed = 1, Conditional = 2, Import = 4, Export = 8, Critical = 16;
        public string Name = "";
        public int Flags, Time, ArgCount;
        /// <summary>First values of the procedure's own variables; the arguments come before them.</summary>
        public List<ScriptExpr> Locals = new List<ScriptExpr>();
        public List<ScriptStep> Steps = new List<ScriptStep>();
        /// <summary>Why it could not be read, or null.</summary>
        public string Problem;
        internal int Body, When, End;
        /// <summary>False for the unnamed first entry every file has, and for procedures of other scripts.</summary>
        public bool HasBody { get { return Body > 0 && IsNamed; } }
        public bool IsNamed { get { return Name.Length > 0 && Name[0] != (char)46; } }

        public string LocalName(int i) { return i < ArgCount ? "arg" + i : "var" + (i - ArgCount); }
    }

    public sealed class ScriptVariable { public string Name; public ScriptExpr First; }
}
