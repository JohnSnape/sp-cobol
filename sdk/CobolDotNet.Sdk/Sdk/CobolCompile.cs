// MSBuild task: COBOL -> C# with cobc -fcsharp.
// Turns cobc's messages ("PROG.cbl:12: error: ...") into Visual Studio errors
// (Error List entries you can double-click), adding a plain-English hint for
// the mistakes beginners make most.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;

public class CobolCompile : Task
{
    [Required] public ITaskItem[] Sources { get; set; }
    public ITaskItem[] Copybooks { get; set; }
    [Required] public string Compiler { get; set; }
    [Required] public string ToolsDir { get; set; }
    [Required] public string OutputDir { get; set; }
    [Required] public string ProjectDir { get; set; }
    public string SourceFormat { get; set; }
    public string MainProgram { get; set; }
    /// <summary>Copybooks the build writes (FORM1.cpy from Form1.Designer.cs): searched, and newer ones recompile.</summary>
    public ITaskItem[] GeneratedCopybooks { get; set; }

    [Output] public ITaskItem[] Generated { get; set; }
    [Output] public string MainClass { get; set; }

    static readonly Regex Diag = new Regex(@"^(?<file>.+?):(?<line>\d+):\s*(?<kind>error|warning|note):\s*(?<msg>.*)$");
    static readonly Regex ClassName = new Regex(@"public static partial class (?<c>\w+)_Program\b");

    // cobc message (start) -> hint for a beginner
    static readonly (string, string)[] Hints =
    {
        ("'END-", "Check the spelling of the scope terminator: END-IF, END-PERFORM, END-EVALUATE, END-COMPUTE, END-READ, END-STRING ..."),
        ("syntax error, unexpected", "Check this line and the one above it: a missing period, a misspelled COBOL word, or code starting before column 8 are the usual causes."),
        ("is not defined", "Every data name must be declared in the DATA DIVISION (usually WORKING-STORAGE SECTION). Check the spelling, too."),
        ("is not a procedure name", "PERFORM and GO TO need a paragraph or SECTION name that exists in the PROCEDURE DIVISION."),
        ("invalid indicator", "In fixed format, column 7 is only for '*' (comment), '-' (continuation) or 'D'. Code starts in column 8."),
        ("source text exceeds", "In fixed format, code must end by column 72. Split the line, or set <CobolSourceFormat>free</CobolSourceFormat> in the project."),
        ("unexpected end of file", "The program ended early: is a period, END-IF or END-PERFORM missing?"),
        ("PROGRAM-ID", "Every program starts with IDENTIFICATION DIVISION. and PROGRAM-ID. name."),
        ("is a reserved word", "That name is a COBOL reserved word; pick another name, for example add a prefix like WS-."),
        ("not numeric", "Arithmetic needs numeric items (PIC 9...)."),
        ("is not a numeric name", "Arithmetic needs numeric items (PIC 9...). This item isn't numeric: calculate in a PIC 9 item, and MOVE the answer where it's needed."),
        ("continuation character expected", "Code must end by column 72, and a literal (text in quotes) can't run past it. Split it into two literals joined with &, for example \"first part \" & \"second part\"."),
    };

    static readonly Regex NotDefined = new Regex(@"^'(?<name>[^']+)' is not defined");
    static readonly Regex Unexpected = new Regex(@"^syntax error, unexpected (?<tok>[A-Z][A-Z0-9-]*)\b");
    static readonly Regex LevelThen = new Regex(@"^\s*\d{1,2}\s+(?<word>[A-Za-z0-9-]+)");
    readonly Dictionary<string, string[]> sourceLines = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

    /// <summary>The text of a source line, columns 8 to the end for fixed format; null if unknown.</summary>
    string SourceLine(string file, int line)
    {
        if (!sourceLines.TryGetValue(file, out var lines))
        {
            try { lines = File.ReadAllLines(file); } catch { lines = null; }
            sourceLines[file] = lines;
        }
        if (lines == null || line < 1 || line > lines.Length) return null;
        return lines[line - 1];
    }

    /// <summary>A beginner's hint for a cobc message, using the source line where it helps.</summary>
    string HintFor(string msg, string lineText, string prevLine = null)
    {
        // "continuation character expected" is reported on the line after the open literal:
        // a literal cut off at column 72 needs splitting; on a short line, it lacks its closing quote
        if (msg.StartsWith("continuation character expected", StringComparison.OrdinalIgnoreCase)
            && prevLine != null && prevLine.TrimEnd().Length <= 72)
            return "A literal (text in quotes) on the line before has no closing quotation mark. Add the closing \" (or ') before the end of that line.";
        string code = lineText == null ? null
            : (lineText.Length > 7 ? lineText.Substring(7) : "").ToUpperInvariant();
        var nd = NotDefined.Match(msg);
        if (nd.Success)
        {
            string name = nd.Groups["name"].Value.ToUpperInvariant();
            if (lineText != null && lineText.TrimEnd().Length > 72 && code.Length >= 65
                && code.Substring(0, 65).TrimEnd().EndsWith(nd.Groups["name"].Value, StringComparison.OrdinalIgnoreCase))
                return "This line runs past column 72, so the compiler saw only the start of the name. Split the line so the whole name fits by column 72.";
            if (Regex.IsMatch(name, @"^END(IF|PERFORM|EVALUATE|READ|WRITE|COMPUTE|STRING|UNSTRING|SEARCH|ADD|SUBTRACT|MULTIPLY|DIVIDE|CALL|START|RETURN|REWRITE|DELETE|ACCEPT|DISPLAY)$"))
                return "Scope terminators are written with a hyphen: END-" + name.Substring(3) + ".";
            if (code != null && Regex.IsMatch(code, @"\b(PERFORM|GO\s+TO|GO|THRU|THROUGH)\s+(\S+\s+)?" + Regex.Escape(name) + @"(?![A-Z0-9-])"))
                return "There is no paragraph or SECTION called " + name + " in the PROCEDURE DIVISION. Check its spelling against the paragraph's name.";
        }
        var un = Unexpected.Match(msg);
        if (un.Success && code != null)
        {
            var lv = LevelThen.Match(code);
            if (lv.Success && string.Equals(lv.Groups["word"].Value, un.Groups["tok"].Value, StringComparison.OrdinalIgnoreCase))
                return un.Groups["tok"].Value + " is a COBOL reserved word, so it can't be a data name. Pick another name, for example WS-" + un.Groups["tok"].Value + ".";
        }
        if (msg.StartsWith("invalid literal", StringComparison.OrdinalIgnoreCase) && lineText != null && lineText.TrimEnd().Length > 72)
            return Hints.First(h => h.Item1 == "continuation character expected").Item2;
        return Hints.FirstOrDefault(h => msg.IndexOf(h.Item1, StringComparison.OrdinalIgnoreCase) >= 0).Item2;
    }

    public override bool Execute()
    {
        Directory.CreateDirectory(OutputDir);
        if (!File.Exists(Compiler))
        {
            Log.LogError(null, "COB0001", null, null, 0, 0, 0, 0,
                "The COBOL compiler wasn't found at {0}. Reinstall CobolDotNet.Sdk.", Compiler);
            return false;
        }

        var copyDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ProjectDir };
        DateTime newestCopy = DateTime.MinValue;
        foreach (var cb in Copybooks ?? Array.Empty<ITaskItem>())
        {
            var p = Path.GetFullPath(Path.Combine(ProjectDir, cb.ItemSpec));
            copyDirs.Add(Path.GetDirectoryName(p));
            var t = File.GetLastWriteTimeUtc(p);
            if (t > newestCopy) newestCopy = t;
        }
        foreach (var cb in GeneratedCopybooks ?? Array.Empty<ITaskItem>())
        {
            var p = cb.GetMetadata("FullPath");
            copyDirs.Add(Path.GetDirectoryName(p));
            var t = File.GetLastWriteTimeUtc(p);
            if (t > newestCopy) newestCopy = t;
        }
        var compilerTime = File.GetLastWriteTimeUtc(Compiler);

        var generated = new List<ITaskItem>();
        string mainClass = null, firstClass = null;
        bool ok = true;
        string mainName = ChooseMain();

        foreach (var src in Sources)
        {
            string full = Path.GetFullPath(Path.Combine(ProjectDir, src.ItemSpec));
            string name = Path.GetFileNameWithoutExtension(full);
            string cs = Path.Combine(OutputDir, name + ".cs");
            copyDirs.Add(Path.GetDirectoryName(full));
            // the main program is an executable (-x); the others are CALLed subprograms
            bool isMain = name.Equals(mainName, StringComparison.OrdinalIgnoreCase);

            bool upToDate = File.Exists(cs)
                && File.GetLastWriteTimeUtc(cs) >= File.GetLastWriteTimeUtc(full)
                && File.GetLastWriteTimeUtc(cs) >= newestCopy
                && File.GetLastWriteTimeUtc(cs) >= compilerTime
                && File.ReadAllText(cs).Contains("static void Main (") == isMain;
            if (!upToDate)
            {
                if (File.Exists(cs)) File.Delete(cs);
                // FirstName.Enabled -> FirstName-Enabled (FORMS.md): compile a rewritten copy,
                // then point the generated code's #line back at the original file
                string from = WithHyphens(full);
                bool rewritten = from != full;
                if (!RunCobc(from, copyDirs, isMain, rewritten ? full : null) || !File.Exists(cs)) { ok = false; continue; }
                if (rewritten) File.WriteAllText(cs, File.ReadAllText(cs).Replace(from, full), new UTF8Encoding(false));
            }
            generated.Add(new TaskItem(cs));

            var m = ClassName.Match(File.ReadAllText(cs));
            if (m.Success)
            {
                string cls = "CobolPrograms." + m.Groups["c"].Value + "_Program";
                firstClass ??= cls;
                if (isMain && mainClass == null) mainClass = cls;
            }
        }

        Generated = generated.ToArray();
        MainClass = mainClass ?? firstClass;
        return ok && !Log.HasLoggedErrors;
    }

    /// <summary>
    /// Control.Property in the PROCEDURE DIVISION is the data item CONTROL-PROPERTY (FORMS.md):
    /// a period between two names, with no space, becomes a hyphen. Never in literals or
    /// comments, and only when the name before it has a letter (1.5 stays a number). The
    /// file keeps every line and column, so messages and the debugger point at the right place.
    /// Returns the path to compile: the source itself, or a rewritten copy in the output folder.
    /// </summary>
    string WithHyphens(string path)
    {
        string text = File.ReadAllText(path, Encoding.GetEncoding(28591));
        bool free = string.Equals(SourceFormat, "free", StringComparison.OrdinalIgnoreCase);
        var lines = text.Split('\n');
        bool proc = false, changed = false;
        for (int n = 0; n < lines.Length; n++)
        {
            var line = lines[n].ToCharArray();
            int start = 0, end = line.Length;
            if (end > 0 && line[end - 1] == '\r') end--;
            if (!free)
            {
                if (end < 7) continue;
                char ind = line[6];
                if (ind == '*' || ind == '/') continue;
                if (ind == '-') continue;                          // a continued literal
                start = 7;
                end = Math.Min(end, 72);
            }
            string upper = new string(line, start, Math.Max(0, end - start)).ToUpperInvariant();
            int procAt = upper.IndexOf("PROCEDURE DIVISION", StringComparison.Ordinal);
            if (upper.Contains("END PROGRAM") || upper.Contains("DATA DIVISION") || upper.Contains("IDENTIFICATION DIVISION")) proc = false;
            if (procAt >= 0) { proc = true; }
            if (!proc) continue;
            char quote = '\0';
            for (int i = start; i < end; i++)
            {
                char c = line[i];
                if (quote != '\0') { if (c == quote) quote = '\0'; continue; }
                if (c == '"' || c == '\'') { quote = c; continue; }
                if (c == '*' && i + 1 < end && line[i + 1] == '>') break;          // inline comment
                if (c != '.' || i == start || i + 1 >= end || !char.IsLetter(line[i + 1]) || !Word(line[i - 1])) continue;
                int j = i - 1;
                while (j >= start && Word(line[j])) j--;
                bool letter = false;
                for (int k = j + 1; k < i; k++) letter |= char.IsLetter(line[k]);
                if (!letter) continue;
                line[i] = '-';
                changed = true;
            }
            lines[n] = new string(line);
        }
        if (!changed) return path;
        string dir = Path.GetFullPath(Path.Combine(OutputDir, "src"));
        Directory.CreateDirectory(dir);
        string copy = Path.Combine(dir, Path.GetFileName(path));
        string result = string.Join("\n", lines);
        if (!File.Exists(copy) || File.ReadAllText(copy, Encoding.GetEncoding(28591)) != result)
            File.WriteAllText(copy, result, Encoding.GetEncoding(28591));
        return copy;

        static bool Word(char c) => char.IsLetterOrDigit(c) || c == '-' || c == '_';
    }

    static readonly Regex UsingClause = new Regex(@"PROCEDURE\s+DIVISION\s+USING", RegexOptions.IgnoreCase);

    /// <summary>
    /// The file that is the program (the rest are subprograms it CALLs):
    /// CobolMainProgram if set, else Program.cbl, else the only file, else the first
    /// whose PROCEDURE DIVISION has no USING (a main program can't take parameters).
    /// </summary>
    string ChooseMain()
    {
        if (!string.IsNullOrEmpty(MainProgram)) return Path.GetFileNameWithoutExtension(MainProgram);
        var names = Sources.Select(s => Path.GetFullPath(Path.Combine(ProjectDir, s.ItemSpec))).ToList();
        var program = names.FirstOrDefault(n => Path.GetFileNameWithoutExtension(n).Equals("Program", StringComparison.OrdinalIgnoreCase));
        if (program != null) return "Program";
        if (names.Count == 1) return Path.GetFileNameWithoutExtension(names[0]);
        foreach (var n in names)
        {
            try { if (!UsingClause.IsMatch(File.ReadAllText(n))) return Path.GetFileNameWithoutExtension(n); }
            catch (IOException) { }
        }
        return names.Count > 0 ? Path.GetFileNameWithoutExtension(names[0]) : null;
    }

    bool RunCobc(string source, IEnumerable<string> copyDirs, bool isMain, string original = null)
    {
        // -Wno-unfinished: GnuCOBOL flags BY VALUE / PIC N as "unfinished" in ITS runtime;
        // ours implements them (tests CALLS, NATIONAL), so the warning would only mislead
        var args = new StringBuilder(isMain ? "-C -x -fcsharp -Wno-unfinished" : "-C -fcsharp -Wno-unfinished");
        if (string.Equals(SourceFormat, "free", StringComparison.OrdinalIgnoreCase)) args.Append(" -free");
        foreach (var d in copyDirs) args.Append(" -I \"").Append(d.TrimEnd('\\')).Append('"');
        args.Append(" \"").Append(source).Append('"');

        var psi = new ProcessStartInfo(Compiler, args.ToString())
        {
            WorkingDirectory = OutputDir,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.GetEncoding(28591),
            StandardErrorEncoding = Encoding.GetEncoding(28591),
        };
        // cobc.exe and its DLLs ship together; config and copybooks live beside them
        psi.Environment["PATH"] = Path.Combine(ToolsDir, "bin") + ";" + Environment.GetEnvironmentVariable("PATH");
        psi.Environment["COB_CONFIG_DIR"] = Path.Combine(ToolsDir, "config");
        psi.Environment["COB_COPY_DIR"] = Path.Combine(ToolsDir, "copy");
        psi.Environment["LANG"] = "C";

        Log.LogMessage(MessageImportance.Low, "cobc {0}", psi.Arguments);
        var lines = new List<string>();
        using (var p = new Process { StartInfo = psi })
        {
            p.OutputDataReceived += (s, e) => { if (e.Data != null) lock (lines) lines.Add(e.Data); };
            p.ErrorDataReceived += (s, e) => { if (e.Data != null) lock (lines) lines.Add(e.Data); };
            p.Start();
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            p.WaitForExit();
            bool reported = Report(lines, source, original);
            if (p.ExitCode != 0 && !reported)
                Log.LogError(null, "COB0001", null, source, 0, 0, 0, 0,
                    "The COBOL compiler stopped (exit code {0}): {1}", p.ExitCode, string.Join(" ", lines));
            return p.ExitCode == 0;
        }
    }

    /// <summary>Log cobc's diagnostics; true if any error was logged.</summary>
    bool Report(List<string> lines, string source, string original = null)
    {
        bool anyError = false;
        foreach (var raw in lines)
        {
            var m = Diag.Match(raw.Trim());
            if (!m.Success) continue;
            string file = m.Groups["file"].Value;
            if (file == "cobc" || file.StartsWith("cobc")) file = source;
            if (!Path.IsPathRooted(file)) file = Path.Combine(Path.GetDirectoryName(source), file);
            string compiled = file;
            if (original != null && string.Equals(Path.GetFullPath(file), Path.GetFullPath(source), StringComparison.OrdinalIgnoreCase)) file = original;
            int line = int.Parse(m.Groups["line"].Value);
            string msg = m.Groups["msg"].Value;
            string hint = HintFor(msg, SourceLine(compiled, line), SourceLine(compiled, line - 1));
            string text = hint == null ? msg : msg + "  -- " + hint;
            switch (m.Groups["kind"].Value)
            {
                case "error":
                    Log.LogError("COBOL", "COB1001", null, file, line, 0, 0, 0, text);
                    anyError = true;
                    break;
                case "warning":
                    Log.LogWarning("COBOL", "COB1002", null, file, line, 0, 0, 0, text);
                    break;
                default:
                    Log.LogMessage(MessageImportance.High, "{0}({1}): {2}", file, line, text);
                    break;
            }
        }
        return anyError;
    }
}
