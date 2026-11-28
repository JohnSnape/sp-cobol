// More controls by CALL (design: CONTROLS.md), continued:
//   SP-PROGRESS / SP-PROGRESS-STEP / SP-PROGRESS-END   (ProgressBar)
//   SP-EDIT-TEXT                                       (multi-line TextBox / RichTextBox)
//   SP-EDIT-TABLE / SP-VIEW-TABLE                      (DataGridView / ListView)
//   SP-PRINT-FILE / SP-PRINT-PREVIEW / SP-PAGE-SETUP   (printing)

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using static CobolDotNet.Runtime.CobConst;

namespace CobolDotNet.Runtime;

public static partial class Cob
{
    // ------------------------------------------------------------ progress

    static bool progressOpen;
    static string progressTitle = "", progressText = "";
    static long progressMax;
    static ScreenGrid progressUnder;
    static int progressLastPercent = -1;

    /// <summary>CALL "SP-PROGRESS" USING text current maximum [title]</summary>
    [CobolBuiltin("SP-PROGRESS")]
    public static int SP_PROGRESS()
    {
        const string who = "SP-PROGRESS";
        var text = ArgText(0);
        CobField cur = Arg(1), max = Arg(2);
        if (text == null) return BadCall(who, "the first argument, the text to show, is missing");
        if (cur == null || max == null || !IsNumericItem(cur) || !IsNumericItem(max))
            return BadCall(who, "the second and third arguments must be numbers: how far, and how far is done");
        if (progressOpen) ProgressClose();
        progressOpen = true;
        progressTitle = ArgText(3) ?? "";
        progressText = text;
        progressMax = Math.Max(1, cob_get_llint(max));
        progressLastPercent = -1;
        long now = cob_get_llint(cur);
        if (ScreenRenderer is IProgressRenderer p) { p.ProgressStart(progressTitle, text, now, progressMax); return DialogAnswer.Ok; }
        if (!ScreenActive && !PlainIoOnScreen) { PlainProgress(now); return DialogAnswer.Ok; }
        progressUnder = Grid.Clone();
        DrawProgress(now);
        return DialogAnswer.Ok;
    }

    /// <summary>CALL "SP-PROGRESS-STEP" USING current [text]: 2 once the user pressed Cancel.</summary>
    [CobolBuiltin("SP-PROGRESS-STEP")]
    public static int SP_PROGRESS_STEP()
    {
        var cur = Arg(0);
        if (!progressOpen) return BadCall("SP-PROGRESS-STEP", "there is no progress box: CALL \"SP-PROGRESS\" first");
        if (cur == null || !IsNumericItem(cur)) return BadCall("SP-PROGRESS-STEP", "the first argument must be a number: how far");
        var text = ArgText(1);
        if (!string.IsNullOrEmpty(text)) progressText = text;
        long now = cob_get_llint(cur);
        if (ScreenRenderer is IProgressRenderer p)
            return p.ProgressStep(progressText, now, progressMax) ? DialogAnswer.Ok : DialogAnswer.Cancelled;
        if (progressUnder == null) { PlainProgress(now); return DialogAnswer.Ok; }
        DrawProgress(now);
        return DialogAnswer.Ok;
    }

    /// <summary>CALL "SP-PROGRESS-END": closes the progress box.</summary>
    [CobolBuiltin("SP-PROGRESS-END")]
    public static int SP_PROGRESS_END()
    {
        if (progressOpen) ProgressClose();
        return DialogAnswer.Ok;
    }

    static void ProgressClose()
    {
        progressOpen = false;
        if (ScreenRenderer is IProgressRenderer p) { p.ProgressEnd(); return; }
        if (progressUnder != null)
        {
            Array.Copy(progressUnder.Cells, Grid.Cells, Grid.Cells.Length);
            ScreenRenderer.Present(Grid);
            progressUnder = null;
        }
    }

    static int Percent(long now) => (int)Math.Clamp(now * 100 / progressMax, 0, 100);

    static void DrawProgress(long now)
    {
        Array.Copy(progressUnder.Cells, Grid.Cells, Grid.Cells.Length);
        const int barWidth = 50;
        var b = DrawBox(progressTitle, 3, barWidth + 7);
        string t = progressText.Length > b.Inner ? progressText[..b.Inner] : progressText;
        Grid.Put(b.Row(0), b.Col, t, BoxFg, BoxBg);
        int pc = Percent(now);
        int filled = pc * barWidth / 100;
        Grid.Put(b.Row(2), b.Col, "[" + new string('#', filled) + new string('.', barWidth - filled) + $"] {pc,3}%", BoxFg, BoxBg);
        ScreenRenderer.Present(Grid);
    }

    // no screen: a line at the start, then one per 25%
    static void PlainProgress(long now)
    {
        int pc = Percent(now);
        if (progressLastPercent >= 0 && pc / 25 == progressLastPercent / 25) return;
        progressLastPercent = pc;
        Out.Write(Latin1Bytes($"{(progressTitle.Length > 0 ? "[" + progressTitle + "] " : "")}{progressText} {pc}%"));
        Out.Write(NewLine);
        Out.Flush();
    }

    // ------------------------------------------------------------ several lines of text

    /// <summary>CALL "SP-EDIT-TEXT" USING first-line count [title] [read-only]</summary>
    [CobolBuiltin("SP-EDIT-TEXT")]
    public static int SP_EDIT_TEXT()
    {
        const string who = "SP-EDIT-TEXT";
        var first = Arg(0);
        if (first != null && IsNumericItem(first)) return BadCall(who, "the first argument must be the first line of a PIC X table, such as NOTE-LINE (1)");
        var (lines, err) = TableEntries(who, first, Arg(1));
        if (err != 0) return err;
        var r = new DialogRequest
        {
            Kind = DialogKind.EditText, Title = ArgText(2) ?? "", Lines = lines, LineLength = (int)first.size,
            ReadOnly = (ArgText(3) ?? "").Trim().ToUpperInvariant().StartsWith('Y'),
        };
        int rc = Show(r);
        if (rc != DialogAnswer.Ok || r.ReadOnly) return rc;
        bool tooLong = false;
        for (int i = 0; i < lines.Count; i++)
        {
            string s = i < r.Lines.Count ? r.Lines[i] : "";
            tooLong |= PutText(new CobField(first.size, first.data + i * first.size, first.attr), s) == DialogAnswer.TooLong;
        }
        tooLong |= r.Lines.Skip(lines.Count).Any(l => l.Trim().Length > 0);   // more lines than the table holds
        return tooLong ? DialogAnswer.TooLong : DialogAnswer.Ok;
    }

    static int TextEditText(DialogRequest r)
    {
        int len = Math.Min(r.LineLength, Grid.Columns - 6);
        int pageSize = Math.Min(15, Grid.Rows - 7);
        int pages = (r.Lines.Count + pageSize - 1) / pageSize, page = 0;
        var text = r.Lines.Select(l => l.Length > len ? l[..len] : l).ToList();
        var under = Grid.Clone();
        while (true)
        {
            Array.Copy(under.Cells, Grid.Cells, Grid.Cells.Length);
            int from = page * pageSize, to = Math.Min(text.Count, from + pageSize);
            string help = (r.ReadOnly ? "Enter or Esc = close" : "Enter = OK   Esc = Cancel")
                          + (pages > 1 ? $"   Page {page + 1}/{pages}: PgUp PgDn" : "");
            var b = DrawBox(r.Title, (to - from) + 2, Math.Max(len, help.Length));
            var inputs = new List<ScreenInput>();
            for (int i = from; i < to; i++)
            {
                if (r.ReadOnly) Grid.Put(b.Row(i - from), b.Col, text[i], BoxFg, BoxBg);
                else inputs.Add(new ScreenInput
                {
                    Row = b.Row(i - from), Col = b.Col, Length = len, Text = text[i].PadRight(len),
                    Fg = FieldFg, Bg = FieldBg, Description = $"line {i + 1}",
                });
            }
            Grid.Put(b.Row(to - from + 1), b.Col, help, BoxFg, BoxBg);
            if (r.ReadOnly)   // a one-character field to take the keys, after the help
                inputs.Add(new ScreenInput { Row = b.Row(to - from + 1), Col = b.Col + help.Length + 1, Length = 1, Text = " ", Fg = BoxFg, Bg = BoxBg });
            int key = ScreenRenderer.Accept(new AcceptRequest { Grid = Grid, Inputs = inputs, Focus = 0, FunctionKeys = pages > 1 });
            if (!r.ReadOnly) for (int i = from; i < to; i++) text[i] = inputs[i - from].Text.TrimEnd();
            if (key == CobKey.PageDown) { if (page < pages - 1) page++; continue; }
            if (key == CobKey.PageUp) { if (page > 0) page--; continue; }
            if (key == CobKey.Escape) return r.ReadOnly ? DialogAnswer.Ok : DialogAnswer.Cancelled;
            if (key == CobKey.Enter)
            {
                if (!r.ReadOnly) r.Lines = text;
                return DialogAnswer.Ok;
            }
        }
    }

    // ------------------------------------------------------------ tables as a grid

    /// <summary>CALL "SP-EDIT-TABLE" USING first-entry count [title]</summary>
    [CobolBuiltin("SP-EDIT-TABLE")]
    public static int SP_EDIT_TABLE() => TableRoutine("SP-EDIT-TABLE", readOnly: false);

    /// <summary>CALL "SP-VIEW-TABLE" USING first-entry count [title]</summary>
    [CobolBuiltin("SP-VIEW-TABLE")]
    public static int SP_VIEW_TABLE() => TableRoutine("SP-VIEW-TABLE", readOnly: true);

    sealed class Column
    {
        public string Name;
        public long Offset;            // within the entry
        public CobField Proto;         // the item in entry 1 (size, attr)
        public bool Numeric => IsNumericItem(Proto);
        public CobField At(CobField entry1, int row, long entrySize) =>
            new CobField(Proto.size, entry1.data + row * entrySize + Offset, Proto.attr);
    }

    static int TableRoutine(string who, bool readOnly)
    {
        var first = Arg(0);
        var countF = Arg(1);
        var (_, err) = TableEntries(who, first, countF);
        if (err != 0) return err;
        int count = cob_get_int(countF);
        var cols = ColumnsOf(first);
        var data = new TableData();
        foreach (var c in cols)
        {
            var col = c;
            // the item's full width: its size, or for a number its DISPLAY form (sign, point)
            int width = c.Numeric && IsNumeric(c.Proto.Type) ? Num.Pretty(c.Proto).Length : (int)c.Proto.size;
            var tc = new TableColumn { Name = c.Name, Numeric = c.Numeric, Width = Math.Max(width, 1) };
            if (c.Numeric) tc.Check = t => CheckCell(col, t);
            data.Columns.Add(tc);
        }
        for (int i = 0; i < count; i++)
            data.Rows.Add(cols.Select(c => CellText(c, c.At(first, i, first.size))).ToArray());
        var r = new DialogRequest { Kind = DialogKind.EditTable, Title = ArgText(2) ?? "", Table = data, ReadOnly = readOnly };
        int rc = Show(r);
        if (rc != DialogAnswer.Ok || readOnly) return rc;
        bool tooLong = false;
        for (int i = 0; i < count; i++)
            for (int j = 0; j < cols.Count; j++)
            {
                var f = cols[j].At(first, i, first.size);
                var t = data.Rows[i][j];
                if (cols[j].Numeric)
                {
                    var (_, e) = CheckCell(cols[j], t);
                    if (e == null) StoreNumberText(f, t);
                }
                else tooLong |= PutText(f, t) == DialogAnswer.TooLong;
            }
        return tooLong ? DialogAnswer.TooLong : DialogAnswer.Ok;
    }

    /// <summary>A cell as shown: numbers with sign and point, text with trailing spaces trimmed.</summary>
    static string CellText(Column c, CobField f) => c.Numeric ? (IsNumeric(f.Type) ? Num.Pretty(f) : Latin1(f.Span)).Trim() : Latin1(f.Span).TrimEnd();

    static (string, string) CheckCell(Column c, string t)
    {
        var (_, err) = CheckNumber(c.Proto, t.Trim().Length == 0 ? "0" : t);
        if (err != null) return (null, err);
        var tmp = new CobField(c.Proto.size, new CobPtr(c.Proto.size), c.Proto.attr);
        StoreNumberText(tmp, t);
        return (CellText(c, tmp), null);
    }

    static void StoreNumberText(CobField f, string t)
    {
        var s = t.Trim().Length == 0 ? "0" : t.Trim();
        var src = new CobField(s.Length, CobPtr.FromLatin1(s), new CobFieldAttr(TYPE_ALPHANUMERIC, 0, 0, 0, null));
        cob_move(src, f);
    }

    /// <summary>
    /// The entry's elementary items, from the data description the compiler writes for the
    /// debugger (the program class's CobVar properties): find the item whose storage is this
    /// entry, then take its subordinate items. Without one, the whole entry is one column.
    /// </summary>
    static List<Column> ColumnsOf(CobField entry)
    {
        var v = FindCobVar(entry);
        var cols = new List<Column>();
        if (v != null)
        {
            void Walk(CobVar x)
            {
                foreach (var c in x.children)
                {
                    if (c.occurs > 1) continue;                    // a table inside the entry: not a column
                    if (c.children.Length > 0) { Walk(c); continue; }
                    if (c.fld == null) continue;
                    cols.Add(new Column
                    {
                        Name = c.Name, Offset = c.fld.data.Off - v.fld.data.Off,
                        Proto = new CobField(c.fld.size, entry.data + (c.fld.data.Off - v.fld.data.Off), c.fld.attr),
                    });
                }
            }
            Walk(v);
        }
        if (cols.Count == 0)
            cols.Add(new Column { Name = v?.Name ?? "ENTRY", Offset = 0, Proto = new CobField(entry.size, entry.data, entry.attr) });
        return cols;
    }

    static CobVar FindCobVar(CobField entry)
    {
        var m = Global.cob_current_module ?? (ModuleStack.Count > 0 ? ModuleStack.Peek() : null);
        if (m?.module_name == null) return null;
        var prog = FindProgram(m.module_name);
        var type = prog?.DeclaringType;
        if (type == null) return null;
        foreach (var p in type.GetProperties(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
        {
            if (p.PropertyType != typeof(CobVar) || p.GetIndexParameters().Length > 0) continue;
            CobVar root;
            try { root = (CobVar)p.GetValue(null); } catch (Exception) { continue; }
            var hit = Match(root, entry);
            if (hit != null) return hit;
        }
        return null;

        static CobVar Match(CobVar x, CobField e)
        {
            if (x?.fld != null && ReferenceEquals(x.fld.data.Arr, e.data.Arr) && x.fld.size == e.size
                && x.fld.data.Off == e.data.Off && x.children.Length > 0)
                return x;
            if (x?.fld != null && x.occurs > 1 && ReferenceEquals(x.fld.data.Arr, e.data.Arr) && x.stride == e.size
                && e.data.Off >= x.fld.data.Off && (e.data.Off - x.fld.data.Off) % x.stride == 0)
                return x[(int)((e.data.Off - x.fld.data.Off) / x.stride) + 1];
            foreach (var c in x?.children ?? Array.Empty<CobVar>())
            {
                var h = Match(c, e);
                if (h != null) return h;
            }
            return null;
        }
    }

    static int TextEditTable(DialogRequest r)
    {
        var t = r.Table;
        int total = t.Columns.Sum(c => Math.Max(c.Width, c.Name.Length) + 1) + 6;
        return total <= Grid.Columns - 2 ? TextGrid(r) : TextRowForm(r);
    }

    /// <summary>The table as a grid of fields, a page of rows at a time.</summary>
    static int TextGrid(DialogRequest r)
    {
        var t = r.Table;
        var widths = t.Columns.Select(c => Math.Max(c.Width, c.Name.Length)).ToArray();
        int pageSize = Math.Min(14, Grid.Rows - 8);
        int pages = (t.Rows.Count + pageSize - 1) / pageSize, page = 0;
        int numW = t.Rows.Count.ToString().Length;
        var rows = t.Rows.Select(x => (string[])x.Clone()).ToList();
        var under = Grid.Clone();
        while (true)
        {
            Array.Copy(under.Cells, Grid.Cells, Grid.Cells.Length);
            int from = page * pageSize, to = Math.Min(rows.Count, from + pageSize);
            string help = (r.ReadOnly ? "Enter or Esc = close" : "Tab, arrows: move   Enter = OK   Esc = Cancel")
                          + (pages > 1 ? $"   {page + 1}/{pages} PgUp PgDn" : "");
            int inner = Math.Max(numW + 1 + widths.Sum(w => w + 1), help.Length);
            var b = DrawBox(r.Title, (to - from) + 4, inner);
            int x = b.Col + numW + 1;
            for (int j = 0; j < widths.Length; j++)
            {
                var head = t.Columns[j].Name;
                Grid.Put(b.Row(0), x, head.Length > widths[j] ? head[..widths[j]] : head, BoxFg, BoxBg);
                x += widths[j] + 1;
            }
            var inputs = new List<ScreenInput>();
            var where = new List<(int row, int col)>();
            for (int i = from; i < to; i++)
            {
                int y = b.Row(i - from + 1);
                Grid.Put(y, b.Col, (i + 1).ToString().PadLeft(numW), BoxFg, BoxBg);
                x = b.Col + numW + 1;
                for (int j = 0; j < widths.Length; j++)
                {
                    var cell = rows[i][j];
                    var c = t.Columns[j];
                    string shown = c.Numeric ? cell.PadLeft(c.Width) : cell.PadRight(c.Width);
                    if (shown.Length > c.Width) shown = shown[..c.Width];
                    if (r.ReadOnly) Grid.Put(y, x, shown, BoxFg, BoxBg);
                    else
                    {
                        inputs.Add(new ScreenInput
                        {
                            Row = y, Col = x, Length = c.Width, Text = shown, Fg = FieldFg, Bg = FieldBg,
                            Numeric = c.Numeric, Description = $"{c.Name} in row {i + 1}",
                        });
                        where.Add((i, j));
                    }
                    x += widths[j] + 1;
                }
            }
            Grid.Put(b.Row(to - from + 2), b.Col, help, BoxFg, BoxBg);
            if (r.ReadOnly)
                inputs.Add(new ScreenInput { Row = b.Row(to - from + 2), Col = b.Col + help.Length + 1, Length = 1, Text = " ", Fg = BoxFg, Bg = BoxBg });
            int key = ScreenRenderer.Accept(new AcceptRequest
            {
                Grid = Grid, Inputs = inputs, Focus = 0, FunctionKeys = pages > 1,
                Check = (inp, text) =>
                {
                    int k = inputs.IndexOf(inp);
                    if (r.ReadOnly || k < 0 || k >= where.Count) return (text, null);
                    var col = t.Columns[where[k].col];
                    if (col.Check == null) return (text, null);
                    var (ok, e) = col.Check(text);
                    return e != null ? (null, e) : (col.Numeric ? ok.PadLeft(col.Width) : ok.PadRight(col.Width), null);
                },
            });
            if (!r.ReadOnly)
                for (int k = 0; k < where.Count; k++)
                {
                    var c = t.Columns[where[k].col];
                    rows[where[k].row][where[k].col] = c.Numeric ? inputs[k].Text.Trim() : inputs[k].Text.TrimEnd();
                }
            if (key == CobKey.PageDown) { if (page < pages - 1) page++; continue; }
            if (key == CobKey.PageUp) { if (page > 0) page--; continue; }
            if (key == CobKey.Escape) return r.ReadOnly ? DialogAnswer.Ok : DialogAnswer.Cancelled;
            if (key == CobKey.Enter)
            {
                if (!r.ReadOnly) for (int i = 0; i < rows.Count; i++) t.Rows[i] = rows[i];
                return DialogAnswer.Ok;
            }
        }
    }

    /// <summary>A table too wide for the screen: one entry at a time, its items one per line.</summary>
    static int TextRowForm(DialogRequest r)
    {
        var t = r.Table;
        int nameW = Math.Min(24, t.Columns.Max(c => c.Name.Length));
        int valueW = Math.Min(Grid.Columns - 10 - nameW, t.Columns.Max(c => c.Width));
        int visible = Math.Min(t.Columns.Count, Grid.Rows - 8);
        var rows = t.Rows.Select(x => (string[])x.Clone()).ToList();
        int row = 0;
        var under = Grid.Clone();
        while (true)
        {
            Array.Copy(under.Cells, Grid.Cells, Grid.Cells.Length);
            string help = $"Entry {row + 1} of {rows.Count}: PgUp PgDn   " + (r.ReadOnly ? "Enter = close" : "Enter = OK  Esc = Cancel");
            var b = DrawBox(r.Title, visible + 2, Math.Max(nameW + 1 + valueW, help.Length));
            var inputs = new List<ScreenInput>();
            for (int j = 0; j < visible; j++)
            {
                var c = t.Columns[j];
                int w = Math.Min(c.Width, valueW);
                string shown = (c.Numeric ? rows[row][j].PadLeft(w) : rows[row][j].PadRight(w));
                if (shown.Length > w) shown = shown[..w];
                Grid.Put(b.Row(j), b.Col, c.Name.Length > nameW ? c.Name[..nameW] : c.Name, BoxFg, BoxBg);
                if (r.ReadOnly) Grid.Put(b.Row(j), b.Col + nameW + 1, shown, BoxFg, BoxBg);
                else inputs.Add(new ScreenInput
                {
                    Row = b.Row(j), Col = b.Col + nameW + 1, Length = w, Text = shown, Fg = FieldFg, Bg = FieldBg,
                    Numeric = c.Numeric, Description = c.Name,
                });
            }
            Grid.Put(b.Row(visible + 1), b.Col, help, BoxFg, BoxBg);
            if (r.ReadOnly)
                inputs.Add(new ScreenInput { Row = b.Row(visible + 1), Col = b.Col + help.Length + 1, Length = 1, Text = " ", Fg = BoxFg, Bg = BoxBg });
            int key = ScreenRenderer.Accept(new AcceptRequest
            {
                Grid = Grid, Inputs = inputs, Focus = 0, FunctionKeys = true,
                Check = (inp, text) =>
                {
                    int j = inputs.IndexOf(inp);
                    if (r.ReadOnly || j < 0 || j >= visible || t.Columns[j].Check == null) return (text, null);
                    var (ok, e) = t.Columns[j].Check(text);
                    return e != null ? (null, e) : (ok.PadLeft(inp.Length)[^inp.Length..], null);
                },
            });
            if (!r.ReadOnly)
                for (int j = 0; j < visible; j++)
                    rows[row][j] = t.Columns[j].Numeric ? inputs[j].Text.Trim() : inputs[j].Text.TrimEnd();
            if (key == CobKey.PageDown) { if (row < rows.Count - 1) row++; continue; }
            if (key == CobKey.PageUp) { if (row > 0) row--; continue; }
            if (key == CobKey.Escape) return r.ReadOnly ? DialogAnswer.Ok : DialogAnswer.Cancelled;
            if (key == CobKey.Enter)
            {
                if (!r.ReadOnly) for (int i = 0; i < rows.Count; i++) t.Rows[i] = rows[i];
                return DialogAnswer.Ok;
            }
        }
    }

    // ------------------------------------------------------------ printing

    /// <summary>CALL "SP-PRINT-FILE" USING file [title]</summary>
    [CobolBuiltin("SP-PRINT-FILE")]
    public static int SP_PRINT_FILE() => PrintRoutine("SP-PRINT-FILE", DialogKind.PrintFile);

    /// <summary>CALL "SP-PRINT-PREVIEW" USING file [title]</summary>
    [CobolBuiltin("SP-PRINT-PREVIEW")]
    public static int SP_PRINT_PREVIEW() => PrintRoutine("SP-PRINT-PREVIEW", DialogKind.PrintPreview);

    /// <summary>CALL "SP-PAGE-SETUP": margins and paper for the next SP-PRINT-FILE.</summary>
    [CobolBuiltin("SP-PAGE-SETUP")]
    public static int SP_PAGE_SETUP() => Show(new DialogRequest { Kind = DialogKind.PageSetup, Title = ArgText(0) ?? "Page Setup" });

    static int PrintRoutine(string who, DialogKind kind)
    {
        var file = ArgText(0);
        if (string.IsNullOrWhiteSpace(file)) return BadCall(who, "the first argument, the file to print, is missing");
        file = file.Trim();
        if (!File.Exists(file))
        {
            Show(new DialogRequest { Kind = DialogKind.Message, Text = $"There's no file named {file}.", Title = "Print", Icon = "WARNING" });
            return DialogAnswer.Cancelled;
        }
        return Show(new DialogRequest { Kind = kind, File = Path.GetFullPath(file), Title = ArgText(1) ?? Path.GetFileName(file) });
    }

    /// <summary>The console has no print dialog: print on the default printer after asking.</summary>
    static int TextPrint(DialogRequest r)
    {
        if (r.Kind != DialogKind.PrintFile)
        {
            TextMessage(new DialogRequest
            {
                Title = r.Title, Icon = "INFO", Buttons = "OK",
                Text = (r.Kind == DialogKind.PrintPreview ? "Print preview" : "Page setup") + " needs the Windows version of this program.",
            });
            return DialogAnswer.Cancelled;
        }
        int yes = TextMessage(new DialogRequest
        {
            Title = r.Title, Icon = "QUESTION", Buttons = "YES-NO",
            Text = $"Print {Path.GetFileName(r.File)} on the default printer?",
        });
        if (yes != DialogAnswer.Ok) return DialogAnswer.Cancelled;
        return PrintWithShell(r.File);
    }

    static int PrintWithShell(string file)
    {
        if (ScreenRenderer is ScriptRenderer s) { s.Log($"[print] {Path.GetFileName(file)}"); return DialogAnswer.Ok; }   // tests print nothing
        try
        {
            using var p = Process.Start(new ProcessStartInfo(file) { UseShellExecute = true, Verb = "print", WindowStyle = ProcessWindowStyle.Hidden });
            return DialogAnswer.Ok;
        }
        catch (Exception)
        {
            return Show(new DialogRequest { Kind = DialogKind.Message, Title = "Print", Icon = "WARNING",
                Text = $"Windows couldn't print {Path.GetFileName(file)}." }) == DialogAnswer.Ok ? DialogAnswer.Cancelled : DialogAnswer.Cancelled;
        }
    }

    // ------------------------------------------------------------ no screen at all

    static int PlainControl(DialogRequest r)
    {
        void Line(string s) { Out.Write(Latin1Bytes(s)); Out.Write(NewLine); }
        string ReadLine() { Out.Flush(); return Console.In.ReadLine(); }
        if (r.Title?.Length > 0) Line($"[{r.Title}]");
        switch (r.Kind)
        {
            case DialogKind.PickDate:
            {
                Line($"Date (YYYYMMDD) [{r.Date:yyyyMMdd}]?");
                var a = ReadLine();
                if (a == null) return DialogAnswer.Cancelled;
                if (a.Trim().Length == 0) return DialogAnswer.Ok;
                if (!DateTime.TryParseExact(a.Trim(), "yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture,
                        System.Globalization.DateTimeStyles.None, out var d)) return DialogAnswer.Cancelled;
                r.Date = d;
                return DialogAnswer.Ok;
            }
            case DialogKind.PickNumber:
            {
                Line($"{r.Text} ({Show(r.Minimum)} to {Show(r.Maximum)}) [{Show(r.Number)}]?");
                var a = ReadLine();
                if (a == null) return DialogAnswer.Cancelled;
                if (a.Trim().Length == 0) return DialogAnswer.Ok;
                if (r.Check(a).error != null) return DialogAnswer.Cancelled;
                r.Number = decimal.Parse(a.Trim().Replace(DecimalPoint, '.'), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture);
                return DialogAnswer.Ok;
            }
            case DialogKind.PickMany:
            {
                for (int i = 0; i < r.Items.Count; i++) Line($"{(r.Flags[i] ? "*" : " ")}{i + 1}. {r.Items[i]}");
                Line("Numbers to choose, for example 1,3?");
                var a = ReadLine();
                if (a == null) return DialogAnswer.Cancelled;
                var f = new bool[r.Items.Count];
                foreach (var part in a.Split(',', ' '))
                    if (int.TryParse(part, out int n) && n >= 1 && n <= f.Length) f[n - 1] = true;
                r.Flags = f;
                return DialogAnswer.Ok;
            }
            case DialogKind.PickColor:
            {
                for (int i = 0; i < 8; i++) Line($"{i} {CobolColorNames[i]}");
                Line("Color number?");
                var a = ReadLine();
                if (a == null || !int.TryParse(a.Trim(), out int n) || n < 0 || n > 7) return DialogAnswer.Cancelled;
                (r.Red, r.Green, r.Blue) = CobolColors[n];
                return DialogAnswer.Ok;
            }
            case DialogKind.PickFont:
            {
                Line($"Font name [{r.FontName}]?");
                var a = ReadLine();
                if (a == null) return DialogAnswer.Cancelled;
                if (a.Trim().Length > 0) r.FontName = a.Trim();
                Line($"Size [{Show(r.FontSize)}]?");
                var b = ReadLine();
                if (b != null && decimal.TryParse(b.Trim(), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var sz) && sz > 0)
                    r.FontSize = sz;
                return DialogAnswer.Ok;
            }
            case DialogKind.PrintFile:
                return PrintWithShell(r.File);
            default:
                Line("This needs a screen: run the program in a console window or its Windows version.");
                return DialogAnswer.Cancelled;
        }
    }
}
