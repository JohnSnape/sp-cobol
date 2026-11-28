// Windows dialogs from COBOL: CALL "SP-MESSAGE", "SP-INPUT", "SP-OPEN-FILE", "SP-SAVE-FILE",
// "SP-PICK-FOLDER", "SP-PICK-LIST" (design: DIALOGS.md).
//
// The routines are built in: CALL finds them after the program's own programs, so a
// program with its own SP-MESSAGE keeps calling that. Each one reads its arguments from
// the caller's cob_procedure_params (codegen fills it before every CALL, with each
// argument's size and type), then
//   - in the window (FormsRenderer, an IDialogRenderer) shows the real Windows dialog;
//   - on the console screen, or under the test renderer, draws a text version in a box
//     on the 80x25 grid and answers it with an ordinary ACCEPT;
//   - with no screen at all (output redirected) prints the question and reads a line.
// The answer comes back in RETURN-CODE: 0 OK/Yes/chosen, 1 No, 2 Cancel, 3 didn't fit,
// 9 bad CALL (SPDIALOG.cpy has 88-levels for them).

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using static CobolDotNet.Runtime.CobConst;

namespace CobolDotNet.Runtime;

/// <summary>A routine CALL finds by name when no program of that name exists.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class CobolBuiltinAttribute : Attribute
{
    public string Name { get; }
    public CobolBuiltinAttribute(string name) => Name = name;
}

public static partial class Cob
{
    // ------------------------------------------------------------ the routines

    /// <summary>CALL "SP-MESSAGE" USING text [title] [buttons] [icon]</summary>
    [CobolBuiltin("SP-MESSAGE")]
    public static int SP_MESSAGE()
    {
        const string who = "SP-MESSAGE";
        var text = ArgText(0);
        if (text == null) return BadCall(who, "the first argument, the message to show, is missing");
        string buttons = (ArgText(2) ?? "OK").ToUpperInvariant();
        if (buttons is "" or "OK-ONLY") buttons = "OK";
        if (buttons is not ("OK" or "OK-CANCEL" or "YES-NO" or "YES-NO-CANCEL"))
            return BadCall(who, $"the buttons \"{buttons}\" aren't known; use OK, OK-CANCEL, YES-NO or YES-NO-CANCEL (SP-OK-ONLY ... in SPDIALOG)");
        string icon = (ArgText(3) ?? "INFO").ToUpperInvariant();
        if (icon == "") icon = "INFO";
        if (icon is not ("INFO" or "WARNING" or "ERROR" or "QUESTION"))
            return BadCall(who, $"the icon \"{icon}\" isn't known; use INFO, WARNING, ERROR or QUESTION");
        return Show(new DialogRequest
        {
            Kind = DialogKind.Message, Text = text, Title = ArgText(1) ?? "", Buttons = buttons, Icon = icon,
        });
    }

    /// <summary>CALL "SP-INPUT" USING prompt answer-field [title]</summary>
    [CobolBuiltin("SP-INPUT")]
    public static int SP_INPUT()
    {
        const string who = "SP-INPUT";
        var prompt = ArgText(0);
        var f = Arg(1);
        if (prompt == null) return BadCall(who, "the first argument, the prompt, is missing");
        if (f == null) return BadCall(who, "the second argument, the field for the answer, is missing");
        bool numeric = IsNumericItem(f);
        var r = new DialogRequest
        {
            Kind = DialogKind.Input, Text = prompt, Title = ArgText(2) ?? "",
            Answer = numeric ? ScreenTextOf(f).Trim() : Latin1(f.Span).TrimEnd(),
            MaxLength = numeric ? 0 : (int)f.size, Numeric = numeric,
        };
        if (numeric) r.Check = t => t.Trim().Length == 0 ? ("0", null) : CheckNumber(f, t);
        int rc = Show(r);
        if (rc != DialogAnswer.Ok) return rc;
        if (numeric) { StoreTyped(f, r.Answer.Trim().Length == 0 ? "0" : r.Answer); return DialogAnswer.Ok; }
        return PutText(f, r.Answer);
    }

    /// <summary>CALL "SP-OPEN-FILE" USING file-name-field [filter] [title]</summary>
    [CobolBuiltin("SP-OPEN-FILE")]
    public static int SP_OPEN_FILE() => FileDialog("SP-OPEN-FILE", DialogKind.OpenFile, "Open");

    /// <summary>CALL "SP-SAVE-FILE" USING file-name-field [filter] [title]</summary>
    [CobolBuiltin("SP-SAVE-FILE")]
    public static int SP_SAVE_FILE() => FileDialog("SP-SAVE-FILE", DialogKind.SaveFile, "Save As");

    /// <summary>CALL "SP-PICK-FOLDER" USING folder-field [title]</summary>
    [CobolBuiltin("SP-PICK-FOLDER")]
    public static int SP_PICK_FOLDER()
    {
        var f = Arg(0);
        if (f == null || IsNumericItem(f)) return BadCall("SP-PICK-FOLDER", "the first argument must be a PIC X field for the folder");
        var r = new DialogRequest
        {
            Kind = DialogKind.PickFolder, Title = ArgText(1) ?? "Choose a folder",
            Answer = Latin1(f.Span).Trim(), MaxLength = (int)f.size,
        };
        int rc = Show(r);
        return rc != DialogAnswer.Ok ? rc : PutText(f, r.Answer);
    }

    /// <summary>CALL "SP-PICK-LIST" USING first-entry count choice [title]</summary>
    [CobolBuiltin("SP-PICK-LIST")]
    public static int SP_PICK_LIST()
    {
        const string who = "SP-PICK-LIST";
        var first = Arg(0);
        var countF = Arg(1);
        var choiceF = Arg(2);
        if (first == null) return BadCall(who, "the first argument, the table's first entry such as CITY (1), is missing");
        if (countF == null || !IsNumericItem(countF)) return BadCall(who, "the second argument must be the number of entries (a numeric field or literal)");
        if (choiceF == null || !IsNumeric(choiceF.Type)) return BadCall(who, "the third argument must be a numeric field for the choice");
        int count = cob_get_int(countF);
        long size = first.size;
        if (count < 1) return BadCall(who, "the number of entries is less than 1");
        var arr = first.data.Arr;
        if (arr == null || first.data.Off + size * count > arr.Length)
            return BadCall(who, $"{count} entries of {size} characters go past the end of the table; pass its first entry, such as CITY (1)");
        var items = new List<string>(count);
        for (int i = 0; i < count; i++)
            items.Add(Latin1((first.data + i * size).Span(size)).TrimEnd());
        int choice = cob_get_int(choiceF);
        var r = new DialogRequest
        {
            Kind = DialogKind.PickList, Title = ArgText(3) ?? "Choose one", Items = items,
            Choice = choice >= 1 && choice <= count ? choice : 1,
        };
        int rc = Show(r);
        if (rc == DialogAnswer.Ok) cob_set_int(choiceF, r.Choice);
        return rc;
    }

    static int FileDialog(string who, DialogKind kind, string defaultTitle)
    {
        var f = Arg(0);
        if (f == null || IsNumericItem(f)) return BadCall(who, "the first argument must be a PIC X field for the file name");
        var r = new DialogRequest
        {
            Kind = kind, Title = ArgText(2) ?? defaultTitle, Filter = ArgText(1) ?? "",
            Answer = Latin1(f.Span).Trim(), MaxLength = (int)f.size,
        };
        int rc = Show(r);
        return rc != DialogAnswer.Ok ? rc : PutText(f, r.Answer);
    }

    // ------------------------------------------------------------ arguments

    static CobField Arg(int i)
    {
        var m = Global.cob_current_module ?? (ModuleStack.Count > 0 ? ModuleStack.Peek() : null);
        var ps = m?.cob_procedure_params;
        if (ps == null || i >= ps.Length || i >= Global.cob_call_params) return null;
        var f = ps[i];
        return f == null || f.data.IsNull ? null : f;
    }

    /// <summary>An argument as text, trailing spaces trimmed; null if it wasn't passed.</summary>
    static string ArgText(int i)
    {
        var f = Arg(i);
        if (f == null) return null;
        return IsNumericItem(f) ? ScreenTextOf(f).Trim() : Latin1(f.Span).TrimEnd();
    }

    static string ScreenTextOf(CobField f) => IsNumeric(f.Type) ? Num.Pretty(f) : Latin1(f.Span);

    /// <summary>Text into a PIC X field, space-padded; TooLong (field holds the start) if it doesn't fit.</summary>
    static int PutText(CobField f, string s)
    {
        var d = f.Span;
        for (int i = 0; i < d.Length; i++) d[i] = i < s.Length ? (byte)Math.Min((int)s[i], 255) : (byte)' ';
        return s.Length > d.Length ? DialogAnswer.TooLong : DialogAnswer.Ok;
    }

    static int BadCall(string who, string what)
    {
        Out.Flush();
        Err.Write(Latin1Bytes($"libcob: warning: CALL \"{who}\": {what}\n"));
        Err.Flush();
        return DialogAnswer.BadCall;
    }

    // ------------------------------------------------------------ showing a dialog

    static int Show(DialogRequest r)
    {
        if (ScreenRenderer is IDialogRenderer real) return real.ShowDialog(r);
        if (!ScreenActive && ScreenRenderer is ConsoleRenderer && Console.IsOutputRedirected) return PlainDialog(r);
        return TextDialog(r);
    }

    // The words of the buttons: letter, word, result
    static (char key, string word, int rc)[] ButtonSet(string buttons) => buttons switch
    {
        "OK-CANCEL" => new[] { ('O', "OK", DialogAnswer.Ok), ('C', "Cancel", DialogAnswer.Cancelled) },
        "YES-NO" => new[] { ('Y', "Yes", DialogAnswer.Ok), ('N', "No", DialogAnswer.No) },
        "YES-NO-CANCEL" => new[] { ('Y', "Yes", DialogAnswer.Ok), ('N', "No", DialogAnswer.No), ('C', "Cancel", DialogAnswer.Cancelled) },
        _ => new[] { ('O', "OK", DialogAnswer.Ok) },
    };

    /// <summary>Esc: Cancel if there is one, else No, else OK (as a Windows message box closes).</summary>
    static int EscapeResult(string buttons) =>
        buttons.Contains("CANCEL") ? DialogAnswer.Cancelled : buttons == "YES-NO" ? DialogAnswer.No : DialogAnswer.Ok;

    static List<string> Wrap(string text, int width)
    {
        var lines = new List<string>();
        foreach (var para in (text ?? "").Replace("\r", "").Split('\n'))
        {
            var words = para.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var line = "";
            foreach (var w0 in words)
            {
                var w = w0;
                while (w.Length > width) { if (line.Length > 0) { lines.Add(line); line = ""; } lines.Add(w[..width]); w = w[width..]; }
                if (line.Length == 0) line = w;
                else if (line.Length + 1 + w.Length <= width) line += " " + w;
                else { lines.Add(line); line = w; }
            }
            lines.Add(line);
        }
        return lines;
    }

    // ---- the text version: a box on the screen grid, answered by an ACCEPT

    const byte BoxFg = 0, BoxBg = 7, FieldFg = 15, FieldBg = 1;

    sealed class Box
    {
        public int Top, Left, Width, Height;
        public int Row(int i) => Top + 1 + i;     // inside rows, 0-based
        public int Col => Left + 2;
        public int Inner => Width - 4;
    }

    static Box DrawBox(string title, int innerRows, int innerWidth)
    {
        var g = Grid;
        int width = Math.Min(g.Columns - 2, Math.Max(innerWidth + 4, Math.Max(title.Length + 8, 30)));
        int height = Math.Min(g.Rows - 1, innerRows + 2);
        var b = new Box { Width = width, Height = height, Left = (g.Columns - width) / 2, Top = Math.Max(0, (g.Rows - height) / 2) };
        for (int r = 0; r < height; r++)
        {
            string line = r == 0 || r == height - 1
                ? "+" + new string('-', width - 2) + "+"
                : "|" + new string(' ', width - 2) + "|";
            g.Put(b.Top + r, b.Left, line, BoxFg, BoxBg);
        }
        if (title.Length > 0) g.Put(b.Top, b.Left + 2, " " + title + " ", BoxFg, BoxBg);
        return b;
    }

    static int TextDialog(DialogRequest r)
    {
        var g = Grid;
        var saved = g.Clone();
        try
        {
            return r.Kind switch
            {
                DialogKind.Message => TextMessage(r),
                DialogKind.Input => TextInput(r, r.Text, null),
                DialogKind.PickList => TextPickList(r),
                DialogKind.OpenFile or DialogKind.SaveFile or DialogKind.PickFolder => TextFile(r),
                _ => TextControl(r),
            };
        }
        finally
        {
            Array.Copy(saved.Cells, g.Cells, g.Cells.Length);
            ScreenRenderer.Present(g);
        }
    }

    static int TextMessage(DialogRequest r)
    {
        var set = ButtonSet(r.Buttons);
        string iconWord = r.Icon switch { "WARNING" => "Warning: ", "ERROR" => "Error: ", _ => "" };
        var lines = Wrap(iconWord + r.Text, 60);
        string choices = string.Join("  ", set.Select(b => $"[{b.key}]{b.word[1..]}"));
        int inner = Math.Max(lines.Max(l => l.Length), choices.Length + 10);
        var b = DrawBox(r.Title, lines.Count + 2, inner);
        for (int i = 0; i < lines.Count && i < b.Height - 4; i++) Grid.Put(b.Row(i), b.Col, lines[i], BoxFg, BoxBg);
        int row = b.Row(Math.Min(lines.Count, b.Height - 4) + 1);
        Grid.Put(row, b.Col, choices, BoxFg, BoxBg);
        var inp = new ScreenInput
        {
            Row = row, Col = b.Col + choices.Length + 2, Length = 1, Text = set[0].key.ToString(),
            Fg = FieldFg, Bg = FieldBg, Upper = true, Description = "your answer",
        };
        string keys = string.Join(" or ", set.Select(x => x.key.ToString()));
        int key = ScreenRenderer.Accept(new AcceptRequest
        {
            Grid = Grid, Inputs = new[] { inp }, Focus = 0,
            Check = (i, t) => set.Any(x => char.ToUpperInvariant(t.Trim().FirstOrDefault()) == x.key)
                ? (char.ToUpperInvariant(t.Trim()[0]).ToString(), null)
                : (null, $"Type {keys}, then press Enter."),
        });
        if (key == CobKey.Escape) return EscapeResult(r.Buttons);
        char c = char.ToUpperInvariant((inp.Text ?? "").Trim().FirstOrDefault());
        foreach (var x in set) if (x.key == c) return x.rc;
        return set[0].rc;
    }

    /// <summary>A prompt and one input field (SP-INPUT, and the file name of the file dialogs).</summary>
    static int TextInput(DialogRequest r, string prompt, List<string> extraLines,
                         Func<string, (string, string)> check = null)
    {
        int fieldLen = Math.Min(r.MaxLength > 0 ? r.MaxLength : 40, Grid.Columns - 8);
        var lines = Wrap(prompt, Math.Max(fieldLen, 40));
        var extra = extraLines ?? new List<string>();
        int inner = Math.Max(fieldLen, Math.Max(lines.Max(l => l.Length), extra.Count > 0 ? extra.Max(l => l.Length) : 0));
        var b = DrawBox(r.Title, lines.Count + extra.Count + 3, inner);
        int y = 0;
        foreach (var l in lines) Grid.Put(b.Row(y++), b.Col, l, BoxFg, BoxBg);
        foreach (var l in extra) Grid.Put(b.Row(y++), b.Col, l.Length > b.Inner ? l[..b.Inner] : l, BoxFg, BoxBg);
        y++;
        int len = Math.Min(fieldLen, b.Inner);
        var start = r.Answer ?? "";
        var inp = new ScreenInput
        {
            Row = b.Row(y), Col = b.Col, Length = len,
            Text = (start.Length > len ? start[..len] : start).PadRight(len),
            Fg = FieldFg, Bg = FieldBg, Numeric = r.Numeric, Description = "your answer",
        };
        Grid.Put(b.Row(y + 1), b.Col, "Enter = OK   Esc = Cancel", BoxFg, BoxBg);
        var checker = check ?? r.Check;
        int key = ScreenRenderer.Accept(new AcceptRequest
        {
            Grid = Grid, Inputs = new[] { inp }, Focus = 0,
            Check = (i, t) => checker == null ? (t, null) : Fit(checker(t), len),
        });
        if (key == CobKey.Escape) return DialogAnswer.Cancelled;
        r.Answer = r.Numeric ? inp.Text.Trim() : inp.Text.TrimEnd();
        return DialogAnswer.Ok;
    }

    static (string, string) Fit((string text, string error) v, int len) =>
        v.error != null ? (null, v.error) : (v.text.PadRight(len)[..len], null);

    static int TextFile(DialogRequest r)
    {
        var under = Grid.Clone();
        while (true)
        {
            Array.Copy(under.Cells, Grid.Cells, Grid.Cells.Length);
            string start = r.Answer ?? "";
            string dir = Directory.Exists(start) ? start
                : Path.GetDirectoryName(Path.GetFullPath(start.Length > 0 ? start : "x")) ?? Directory.GetCurrentDirectory();
            var listing = new List<string>();
            try
            {
                listing.Add(string.Equals(Path.GetFullPath(dir).TrimEnd('\\'), Directory.GetCurrentDirectory().TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)
                    ? "In the current folder:" : "In " + dir + ":");
                var names = r.Kind == DialogKind.PickFolder
                    ? Directory.GetDirectories(dir).Select(p => Path.GetFileName(p) + "\\")
                    : Directory.GetDirectories(dir).Select(p => Path.GetFileName(p) + "\\")
                        .Concat(MatchingFiles(dir, r.Filter).Select(Path.GetFileName));
                var shown = names.Take(10).ToList();
                listing.AddRange(shown.Select(n => "  " + n));
                if (names.Skip(10).Any()) listing.Add("  ...");
            }
            catch (Exception) { listing.Clear(); }
            string prompt = r.Kind switch
            {
                DialogKind.PickFolder => "Type the folder:",
                DialogKind.SaveFile => "Save as (type the file name):",
                _ => "Type the name of the file to open:",
            };
            var req = new DialogRequest { Title = r.Title, Answer = r.Answer, MaxLength = Math.Max(r.MaxLength, 40) };
            int rc = TextInput(req, prompt, listing, t =>
            {
                var name = t.Trim();
                if (name.Length == 0) return (null, "Type a name, or press Esc to cancel.");
                string full;
                try { full = Path.GetFullPath(name); } catch (Exception) { return (null, $"\"{name}\" isn't a usable name."); }
                if (r.Kind == DialogKind.OpenFile && !File.Exists(full)) return (null, $"There's no file named {name}.");
                if (r.Kind == DialogKind.PickFolder && !Directory.Exists(full)) return (null, $"There's no folder named {name}.");
                return (t, null);
            });
            if (rc != DialogAnswer.Ok) return rc;
            var chosen = Path.GetFullPath(req.Answer.Trim());
            if (r.Kind == DialogKind.SaveFile && File.Exists(chosen))
            {
                int ok = TextMessage(new DialogRequest
                {
                    Title = r.Title, Text = $"{Path.GetFileName(chosen)} already exists. Replace it?",
                    Buttons = "YES-NO", Icon = "WARNING",
                });
                if (ok != DialogAnswer.Ok) { r.Answer = req.Answer.Trim(); continue; }
            }
            r.Answer = chosen;
            return DialogAnswer.Ok;
        }
    }

    /// <summary>Files in dir that match the filter's first pattern list ("Text|*.txt;*.log|...").</summary>
    static IEnumerable<string> MatchingFiles(string dir, string filter)
    {
        var parts = (filter ?? "").Split('|');
        var patterns = parts.Length >= 2 ? parts[1].Split(';', StringSplitOptions.RemoveEmptyEntries) : new[] { "*" };
        return patterns.SelectMany(p => Directory.GetFiles(dir, p.Trim())).Distinct().OrderBy(f => f, StringComparer.OrdinalIgnoreCase);
    }

    static int TextPickList(DialogRequest r)
    {
        var items = r.Items;
        int pageSize = Math.Min(14, Grid.Rows - 9);
        int page = (r.Choice - 1) / pageSize;
        int pages = (items.Count + pageSize - 1) / pageSize;
        int digits = items.Count.ToString().Length;
        var under = Grid.Clone();
        while (true)
        {
            Array.Copy(under.Cells, Grid.Cells, Grid.Cells.Length);
            var lines = new List<string>();
            for (int i = page * pageSize; i < Math.Min(items.Count, (page + 1) * pageSize); i++)
                lines.Add($"{(i + 1).ToString().PadLeft(digits)}. {items[i]}");
            string help = pages > 1 ? $"Page {page + 1} of {pages}: PgUp / PgDn for more" : "";
            int inner = Math.Max(lines.Max(l => l.Length), Math.Max(help.Length, 30));
            var b = DrawBox(r.Title, lines.Count + (help.Length > 0 ? 1 : 0) + 3, Math.Min(inner, Grid.Columns - 6));
            int y = 0;
            foreach (var l in lines) Grid.Put(b.Row(y++), b.Col, l.Length > b.Inner ? l[..b.Inner] : l, BoxFg, BoxBg);
            if (help.Length > 0) Grid.Put(b.Row(y++), b.Col, help, BoxFg, BoxBg);
            y++;
            const string label = "Number: ";
            Grid.Put(b.Row(y), b.Col, label, BoxFg, BoxBg);
            var inp = new ScreenInput
            {
                Row = b.Row(y), Col = b.Col + label.Length, Length = digits,
                Text = r.Choice.ToString().PadLeft(digits), Fg = FieldFg, Bg = FieldBg, Numeric = true,
                Description = "the number",
            };
            int key = ScreenRenderer.Accept(new AcceptRequest
            {
                Grid = Grid, Inputs = new[] { inp }, Focus = 0, FunctionKeys = pages > 1,
                Check = (i, t) => int.TryParse(t.Trim(), out int n) && n >= 1 && n <= items.Count
                    ? (n.ToString().PadLeft(digits), null)
                    : (null, $"Type a number from 1 to {items.Count}."),
            });
            if (key == CobKey.Escape) return DialogAnswer.Cancelled;
            if (key == CobKey.PageDown && page < pages - 1) { page++; continue; }
            if (key == CobKey.PageUp && page > 0) { page--; continue; }
            if (key == CobKey.PageDown || key == CobKey.PageUp) continue;
            if (int.TryParse(inp.Text.Trim(), out int pick) && pick >= 1 && pick <= items.Count)
            {
                r.Choice = pick;
                return DialogAnswer.Ok;
            }
        }
    }

    // ---- no screen at all: print the question, read the answer from standard input

    static int PlainDialog(DialogRequest r)
    {
        void Line(string s) { Out.Write(Latin1Bytes(s)); Out.Write(NewLine); }
        string ReadLine() { Out.Flush(); return Console.In.ReadLine(); }
        if (r.Kind is not (DialogKind.Message or DialogKind.Input or DialogKind.OpenFile or DialogKind.SaveFile
            or DialogKind.PickFolder or DialogKind.PickList))
            return PlainControl(r);
        if (r.Title?.Length > 0) Line($"[{r.Title}]");
        switch (r.Kind)
        {
            case DialogKind.Message:
            {
                var set = ButtonSet(r.Buttons);
                Line(r.Text);
                if (set.Length == 1) { Line("(press Enter)"); ReadLine(); return DialogAnswer.Ok; }
                Line(string.Join("  ", set.Select(b => $"[{b.key}]{b.word[1..]}")) + "?");
                var a = ReadLine();
                if (a == null) return EscapeResult(r.Buttons);
                char c = char.ToUpperInvariant(a.Trim().FirstOrDefault());
                foreach (var x in set) if (x.key == c) return x.rc;
                return set[0].rc;
            }
            case DialogKind.PickList:
            {
                for (int i = 0; i < r.Items.Count; i++) Line($"{i + 1}. {r.Items[i]}");
                Line("Number?");
                var a = ReadLine();
                if (a == null || !int.TryParse(a.Trim(), out int n) || n < 1 || n > r.Items.Count) return DialogAnswer.Cancelled;
                r.Choice = n;
                return DialogAnswer.Ok;
            }
            default:
            {
                Line(r.Kind switch
                {
                    DialogKind.Input => r.Text,
                    DialogKind.PickFolder => "Folder?",
                    DialogKind.SaveFile => "Save as?",
                    _ => "File to open?",
                });
                var a = ReadLine();
                if (a == null) return DialogAnswer.Cancelled;
                if (r.Kind == DialogKind.Input)
                {
                    if (r.Check != null) { var (t, err) = r.Check(a); if (err != null) { Line(err); return DialogAnswer.Cancelled; } }
                    r.Answer = a;
                }
                else r.Answer = a.Trim().Length == 0 ? "" : Path.GetFullPath(a.Trim());
                return DialogAnswer.Ok;
            }
        }
    }
}
