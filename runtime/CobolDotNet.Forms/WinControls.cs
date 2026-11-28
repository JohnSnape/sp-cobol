// The Windows versions of the controls by CALL (CONTROLS.md): pickers, picture, text and
// table editing, printing. Shown by FormsRenderer on the window's UI thread; the runtime
// (Screen/Controls*.cs) reads the CALL's arguments and writes the answers back.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using CobolDotNet.Runtime;
using DlgResult = CobolDotNet.Runtime.DialogAnswer;
using WinResult = System.Windows.Forms.DialogResult;

namespace CobolDotNet.Forms;

static class WinControls
{
    public static int Show(IWin32Window owner, DialogRequest r) => r.Kind switch
    {
        DialogKind.PickMany => PickMany(owner, r),
        DialogKind.PickDate => PickDate(owner, r),
        DialogKind.PickNumber => PickNumber(owner, r),
        DialogKind.PickColor => PickColor(owner, r),
        DialogKind.PickFont => PickFont(owner, r),
        DialogKind.ShowPicture => ShowPicture(owner, r),
        DialogKind.EditText => EditText(owner, r),
        DialogKind.EditTable => EditTable(owner, r),
        DialogKind.PrintFile => Print(owner, r, preview: false),
        DialogKind.PrintPreview => Print(owner, r, preview: true),
        DialogKind.PageSetup => PageSetup(owner),
        _ => DlgResult.Cancelled,
    };

    static string Title(DialogRequest r) => WinDialogs.Title(r);
    static Font Mono => new("Consolas", 10f);

    static int PickMany(IWin32Window owner, DialogRequest r)
    {
        using var f = WinDialogs.SmallForm(Title(r), out var body, out _);
        var list = new CheckedListBox { Width = 360, Height = 260, CheckOnClick = true, IntegralHeight = true };
        for (int i = 0; i < r.Items.Count; i++) list.Items.Add(r.Items[i], r.Flags[i]);
        WinDialogs.AddLast(body, list);
        if (f.ShowDialog(owner) != WinResult.OK) return DlgResult.Cancelled;
        for (int i = 0; i < r.Flags.Length; i++) r.Flags[i] = list.GetItemChecked(i);
        return DlgResult.Ok;
    }

    static int PickDate(IWin32Window owner, DialogRequest r)
    {
        using var f = WinDialogs.SmallForm(Title(r), out var body, out _);
        var cal = new MonthCalendar { MaxSelectionCount = 1, SelectionStart = r.Date, SelectionEnd = r.Date };
        WinDialogs.AddLast(body, cal);
        if (f.ShowDialog(owner) != WinResult.OK) return DlgResult.Cancelled;
        r.Date = cal.SelectionStart.Date;
        return DlgResult.Ok;
    }

    static int PickNumber(IWin32Window owner, DialogRequest r)
    {
        using var f = WinDialogs.SmallForm(Title(r), out var body, out _);
        WinDialogs.AddLast(body, new Label { Text = r.Text, AutoSize = true, MaximumSize = new Size(480, 0) });
        var n = new NumericUpDown
        {
            Width = 160, DecimalPlaces = r.Decimals, Minimum = r.Minimum, Maximum = r.Maximum,
            Increment = r.Decimals > 0 ? (decimal)Math.Pow(10, -r.Decimals) : 1,
        };
        n.Value = Math.Clamp(r.Number, r.Minimum, r.Maximum);
        WinDialogs.AddLast(body, n);
        if (r.Maximum - r.Minimum <= 1000 && r.Decimals == 0)
        {
            // a short range also gets a slider (TrackBar), kept in step with the box
            var t = new TrackBar
            {
                Width = 360, Minimum = (int)r.Minimum, Maximum = (int)r.Maximum, Value = (int)n.Value,
                TickFrequency = Math.Max(1, (int)(r.Maximum - r.Minimum) / 10),
            };
            t.ValueChanged += (s, e) => n.Value = t.Value;
            n.ValueChanged += (s, e) => { if ((int)n.Value != t.Value) t.Value = (int)n.Value; };
            WinDialogs.AddLast(body, t);
        }
        if (f.ShowDialog(owner) != WinResult.OK) return DlgResult.Cancelled;
        r.Number = n.Value;
        return DlgResult.Ok;
    }

    static int PickColor(IWin32Window owner, DialogRequest r)
    {
        using var d = new ColorDialog { Color = Color.FromArgb(Clamp(r.Red), Clamp(r.Green), Clamp(r.Blue)), FullOpen = true, AnyColor = true };
        if (d.ShowDialog(owner) != WinResult.OK) return DlgResult.Cancelled;
        (r.Red, r.Green, r.Blue) = (d.Color.R, d.Color.G, d.Color.B);
        return DlgResult.Ok;
    }

    static int Clamp(int v) => Math.Clamp(v, 0, 255);

    static int PickFont(IWin32Window owner, DialogRequest r)
    {
        Font start;
        try { start = new Font(r.FontName, (float)r.FontSize); } catch (Exception) { start = Mono; }
        using var d = new FontDialog { Font = start, ShowEffects = false };
        if (d.ShowDialog(owner) != WinResult.OK) return DlgResult.Cancelled;
        r.FontName = d.Font.Name;
        r.FontSize = (decimal)Math.Round(d.Font.SizeInPoints, 1);
        return DlgResult.Ok;
    }

    static int ShowPicture(IWin32Window owner, DialogRequest r)
    {
        Image img;
        try
        {
            // loaded from a copy in memory, so the program can still change or delete the file
            img = Image.FromStream(new MemoryStream(File.ReadAllBytes(r.File)));
        }
        catch (Exception)
        {
            MessageBox.Show(owner, Path.GetFileName(r.File) + " is not a picture Windows can show.", Title(r),
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return DlgResult.Cancelled;
        }
        using var f = WinDialogs.SmallForm(Title(r), out var body, out _);
        double scale = Math.Min(1.0, Math.Min(800.0 / img.Width, 600.0 / img.Height));
        var box = new PictureBox
        {
            Image = img, SizeMode = PictureBoxSizeMode.Zoom,
            Size = new Size(Math.Max(1, (int)(img.Width * scale)), Math.Max(1, (int)(img.Height * scale))),
        };
        WinDialogs.AddLast(body, box);
        f.ShowDialog(owner);
        img.Dispose();
        return DlgResult.Ok;
    }

    static int EditText(IWin32Window owner, DialogRequest r)
    {
        using var f = WinDialogs.SmallForm(Title(r), out var body, out _);
        var box = new TextBox
        {
            Multiline = true, ScrollBars = ScrollBars.Both, WordWrap = false, AcceptsReturn = true, Font = Mono,
            ReadOnly = r.ReadOnly, Text = string.Join("\r\n", TrimEnd(r.Lines)),
        };
        int cw = TextRenderer.MeasureText("M", Mono).Width;
        box.Size = new Size(Math.Min(900, cw * (r.LineLength + 3)),
            Math.Min(600, (Mono.Height + 2) * Math.Max(6, Math.Min(r.Lines.Count, 30)) + 8));
        WinDialogs.AddLast(body, box);
        if (!r.ReadOnly)
            f.FormClosing += (s, e) =>
            {
                if (f.DialogResult != WinResult.OK) return;
                var lines = box.Lines;
                string problem = null;
                int longest = Array.FindIndex(lines, l => l.Length > r.LineLength);
                if (longest >= 0) problem = $"Line {longest + 1} is longer than {r.LineLength} characters.";
                else if (lines.Length > r.Lines.Count && lines.Skip(r.Lines.Count).Any(l => l.Trim().Length > 0))
                    problem = $"There is room for {r.Lines.Count} lines.";
                if (problem != null)
                {
                    MessageBox.Show(f, problem, Title(r), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    e.Cancel = true;
                }
            };
        var result = f.ShowDialog(owner);
        if (r.ReadOnly) return DlgResult.Ok;
        if (result != WinResult.OK) return DlgResult.Cancelled;
        r.Lines = box.Lines.ToList();
        return DlgResult.Ok;
    }

    static IEnumerable<string> TrimEnd(List<string> lines)
    {
        int last = lines.Count - 1;
        while (last >= 0 && lines[last].Trim().Length == 0) last--;
        return lines.Take(last + 1);
    }

    static int EditTable(IWin32Window owner, DialogRequest r)
    {
        var t = r.Table;
        using var f = WinDialogs.SmallForm(Title(r), out var body, out _);
        var grid = new DataGridView
        {
            AllowUserToAddRows = false, AllowUserToDeleteRows = false, ReadOnly = r.ReadOnly,
            RowHeadersWidth = 50, SelectionMode = DataGridViewSelectionMode.CellSelect, Font = Mono,
        };
        grid.ColumnHeadersDefaultCellStyle.Font = SystemFonts.MessageBoxFont;
        int cw = TextRenderer.MeasureText("M", Mono).Width;
        foreach (var c in t.Columns)
        {
            var col = new DataGridViewTextBoxColumn
            {
                HeaderText = c.Name, SortMode = DataGridViewColumnSortMode.NotSortable,
                Width = Math.Max(cw * (c.Width + 2), TextRenderer.MeasureText(c.Name, SystemFonts.MessageBoxFont).Width + 16),
                MaxInputLength = c.Numeric ? 40 : Math.Max(1, c.Width),
            };
            if (c.Numeric) col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            grid.Columns.Add(col);
        }
        for (int i = 0; i < t.Rows.Count; i++)
        {
            int k = grid.Rows.Add(t.Rows[i].Cast<object>().ToArray());
            grid.Rows[k].HeaderCell.Value = (i + 1).ToString();
        }
        grid.CellValidating += (s, e) =>
        {
            var c = t.Columns[e.ColumnIndex];
            if (r.ReadOnly || c.Check == null) return;
            var (_, err) = c.Check(e.FormattedValue?.ToString() ?? "");
            grid.Rows[e.RowIndex].ErrorText = err ?? "";
            if (err != null) e.Cancel = true;
        };
        grid.CellValidated += (s, e) =>
        {
            var c = t.Columns[e.ColumnIndex];
            if (r.ReadOnly || c.Check == null) return;
            var (ok, err) = c.Check(grid[e.ColumnIndex, e.RowIndex].Value?.ToString() ?? "");
            if (err == null && (grid[e.ColumnIndex, e.RowIndex].Value?.ToString() ?? "") != ok)
                grid[e.ColumnIndex, e.RowIndex].Value = ok;
        };
        int width = grid.RowHeadersWidth + grid.Columns.Cast<DataGridViewColumn>().Sum(c => c.Width) + 24;
        grid.Size = new Size(Math.Min(1000, width),
            Math.Min(560, grid.ColumnHeadersHeight + grid.RowTemplate.Height * Math.Min(Math.Max(t.Rows.Count, 3), 20) + 24));
        WinDialogs.AddLast(body, grid);
        var result = f.ShowDialog(owner);
        if (r.ReadOnly) return DlgResult.Ok;
        if (result != WinResult.OK) return DlgResult.Cancelled;
        grid.EndEdit();
        for (int i = 0; i < t.Rows.Count; i++)
            for (int j = 0; j < t.Columns.Count; j++)
                t.Rows[i][j] = grid[j, i].Value?.ToString() ?? "";
        return DlgResult.Ok;
    }

    // ---- printing: a text file in a fixed-width font; a form feed starts a new page

    static PageSettings pageSettings;

    static PageSettings Settings(PrintDocument doc) => pageSettings ??= (PageSettings)doc.DefaultPageSettings.Clone();

    static int PageSetup(IWin32Window owner)
    {
        using var doc = new PrintDocument();
        using var d = new PageSetupDialog { PageSettings = (PageSettings)Settings(doc).Clone(), EnableMetric = true };
        if (d.ShowDialog(owner) != WinResult.OK) return DlgResult.Cancelled;
        pageSettings = d.PageSettings;
        return DlgResult.Ok;
    }

    internal static PrintDocument Document(string file)
    {
        var lines = File.ReadAllText(file).Replace("\r\n", "\n").Split('\n').ToList();
        if (lines.Count > 0 && lines[^1].Length == 0) lines.RemoveAt(lines.Count - 1);
        var doc = new PrintDocument { DocumentName = Path.GetFileName(file) };
        doc.DefaultPageSettings = (PageSettings)Settings(doc).Clone();
        int next = 0;
        var pending = new List<string>(lines);
        doc.BeginPrint += (s, e) => { next = 0; pending = new List<string>(lines); };
        doc.PrintPage += (s, e) =>
        {
            using var font = new Font("Consolas", 10f);
            float y = e.MarginBounds.Top, lh = font.GetHeight(e.Graphics);
            bool first = true;
            while (next < pending.Count)
            {
                var line = pending[next];
                int ff = line.IndexOf('\f');
                if (ff >= 0)
                {
                    if (!first) break;                       // the form feed starts the next page
                    pending[next] = line = line.Remove(ff, 1);
                }
                if (y + lh > e.MarginBounds.Bottom) break;
                e.Graphics.DrawString(line, font, Brushes.Black, e.MarginBounds.Left, y);
                next++;
                y += lh;
                first = false;
            }
            e.HasMorePages = next < pending.Count;
        };
        return doc;
    }

    static int Print(IWin32Window owner, DialogRequest r, bool preview)
    {
        using var doc = Document(r.File);
        if (preview)
        {
            using var p = new PrintPreviewDialog { Document = doc, Text = Title(r), Width = 900, Height = 700 };
            p.ShowDialog(owner);
            return DlgResult.Ok;
        }
        using var pd = new PrintDialog { Document = doc, UseEXDialog = true, AllowSomePages = false };
        if (pd.ShowDialog(owner) != WinResult.OK) return DlgResult.Cancelled;
        try { doc.Print(); }
        catch (Exception ex)
        {
            MessageBox.Show(owner, "Printing failed: " + ex.Message, Title(r), MessageBoxButtons.OK, MessageBoxIcon.Error);
            return DlgResult.Cancelled;
        }
        return DlgResult.Ok;
    }
}
