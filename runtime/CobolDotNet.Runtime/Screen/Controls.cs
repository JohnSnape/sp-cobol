// More Windows Forms controls by CALL (design: CONTROLS.md), on the same pattern as
// Dialogs.cs: the runtime reads the arguments, a renderer with IDialogRenderer shows the
// real control, anything else gets a text version on the 80x25 screen.
//   SP-PICK-DATE SP-PICK-NUMBER SP-PICK-MANY SP-PICK-COLOR SP-PICK-FONT
//   SP-NOTIFY SP-OPEN-DOCUMENT SP-SHOW-PICTURE, and GnuCOBOL's C$SLEEP / CBL_GC_NANOSLEEP

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using static CobolDotNet.Runtime.CobConst;

namespace CobolDotNet.Runtime;

public static partial class Cob
{
    // ------------------------------------------------------------ GnuCOBOL's waits

    /// <summary>CALL "C$SLEEP" USING seconds (libcob cob_sys_sleep).</summary>
    public static int cob_sys_sleep(CobPtr data)
    {
        var f = Arg(0);
        if (f == null) return 0;
        int n = cob_get_int(f);
        if (n > 0 && n < 3600 * 24 * 7) Thread.Sleep(n * 1000);
        return 0;
    }

    /// <summary>CALL "CBL_GC_NANOSLEEP" USING nanoseconds (libcob cob_sys_oc_nanosleep).</summary>
    public static int cob_sys_oc_nanosleep(CobPtr data)
    {
        var f = Arg(0);
        if (f == null) return 0;
        long ns = cob_get_llint(f);
        if (ns > 0) Thread.Sleep(TimeSpan.FromTicks(Math.Max(1, ns / 100)));
        return 0;
    }

    // ------------------------------------------------------------ pickers

    /// <summary>CALL "SP-PICK-DATE" USING date-field [title]   (YYYYMMDD)</summary>
    [CobolBuiltin("SP-PICK-DATE")]
    public static int SP_PICK_DATE()
    {
        var f = Arg(0);
        if (f == null || f.size < 8) return BadCall("SP-PICK-DATE", "the first argument must be a PIC 9(8) field for the date, YYYYMMDD");
        string now = IsNumericItem(f) ? ScreenTextOf(f).Trim().TrimStart('+') : Latin1(f.Span).Trim();
        var date = DateTime.TryParseExact(now.PadLeft(8, '0'), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? d : DateTime.Today;
        var r = new DialogRequest { Kind = DialogKind.PickDate, Title = ArgText(1) ?? "Choose a date", Date = date };
        int rc = Show(r);
        if (rc != DialogAnswer.Ok) return rc;
        string ymd = r.Date.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        if (IsNumericItem(f)) StoreTyped(f, ymd); else PutText(f, ymd);
        return DialogAnswer.Ok;
    }

    /// <summary>CALL "SP-PICK-NUMBER" USING prompt number-field minimum maximum [title]</summary>
    [CobolBuiltin("SP-PICK-NUMBER")]
    public static int SP_PICK_NUMBER()
    {
        const string who = "SP-PICK-NUMBER";
        var prompt = ArgText(0);
        var f = Arg(1);
        var lo = Arg(2);
        var hi = Arg(3);
        if (prompt == null) return BadCall(who, "the first argument, the prompt, is missing");
        if (f == null || !IsNumeric(f.Type)) return BadCall(who, "the second argument must be a numeric field for the number");
        if (lo == null || hi == null || !IsNumericItem(lo) || !IsNumericItem(hi))
            return BadCall(who, "the third and fourth arguments must be the smallest and largest number allowed");
        decimal Dec(CobField x) { var (v, s) = Num.Get(x); return (decimal)v / (decimal)Math.Pow(10, s); }
        decimal min = Dec(lo), max = Dec(hi), cur = Dec(f);
        if (min > max) return BadCall(who, "the smallest number allowed is bigger than the largest");
        var r = new DialogRequest
        {
            Kind = DialogKind.PickNumber, Text = prompt, Title = ArgText(4) ?? "",
            Minimum = min, Maximum = max, Number = Math.Clamp(cur, min, max), Decimals = Math.Max(0, f.attr.scale),
        };
        r.Check = t =>
        {
            var (_, err) = CheckNumber(f, t);
            if (err != null) return (null, err);
            if (!decimal.TryParse(t.Trim().Replace(DecimalPoint, '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var n)
                || n < min || n > max)
                return (null, $"Type a number from {Show(min)} to {Show(max)}.");
            return (t.Trim(), null);   // the number as typed (the field's own form is stored digits)
        };
        int rc = Show(r);
        if (rc != DialogAnswer.Ok) return rc;
        StoreTyped(f, Show(Math.Clamp(r.Number, min, max)));
        return DialogAnswer.Ok;
    }

    static string Show(decimal d) => d.ToString(CultureInfo.InvariantCulture).Replace('.', DecimalPoint);

    /// <summary>CALL "SP-PICK-MANY" USING first-entry count first-flag [title]</summary>
    [CobolBuiltin("SP-PICK-MANY")]
    public static int SP_PICK_MANY()
    {
        const string who = "SP-PICK-MANY";
        var (items, err) = TableEntries(who, Arg(0), Arg(1));
        if (err != 0) return err;
        var flag = Arg(2);
        if (flag == null || IsNumericItem(flag)) return BadCall(who, "the third argument must be the first of a table of PIC X flags, such as PICKED (1)");
        if (!Fits(flag, items.Count)) return BadCall(who, $"{items.Count} flags of {flag.size} character(s) go past the end of the flags table");
        var flags = new bool[items.Count];
        for (int i = 0; i < flags.Length; i++) flags[i] = char.ToUpperInvariant((char)(flag.data + i * flag.size).U8) == 'Y';
        var r = new DialogRequest { Kind = DialogKind.PickMany, Title = ArgText(3) ?? "Choose", Items = items, Flags = flags };
        int rc = Show(r);
        if (rc != DialogAnswer.Ok) return rc;
        for (int i = 0; i < flags.Length; i++)
        {
            var e = flag.data + i * flag.size;
            e.Span(flag.size).Fill((byte)' ');
            e.U8 = r.Flags[i] ? (byte)'Y' : (byte)'N';
        }
        return DialogAnswer.Ok;
    }

    // the COBOL colors 0-7 (FOREGROUND-COLOR) as red, green, blue
    static readonly (int r, int g, int b)[] CobolColors =
    {
        (0, 0, 0), (0, 0, 170), (0, 170, 0), (0, 170, 170), (170, 0, 0), (170, 0, 170), (170, 85, 0), (170, 170, 170),
    };
    static readonly string[] CobolColorNames = { "Black", "Blue", "Green", "Cyan", "Red", "Magenta", "Brown", "White" };
    static string ColorEntry(int i) => $"{CobolColorNames[i]} (COBOL color {i})";

    static int NearestCobolColor(int r, int g, int b) =>
        Enumerable.Range(0, 8).OrderBy(i =>
            Math.Pow(CobolColors[i].r - r, 2) + Math.Pow(CobolColors[i].g - g, 2) + Math.Pow(CobolColors[i].b - b, 2)).First();

    /// <summary>CALL "SP-PICK-COLOR" USING color-number [red green blue] [title]</summary>
    [CobolBuiltin("SP-PICK-COLOR")]
    public static int SP_PICK_COLOR()
    {
        var c = Arg(0);
        if (c == null || !IsNumeric(c.Type)) return BadCall("SP-PICK-COLOR", "the first argument must be a numeric field for the color number 0-7");
        CobField rf = Arg(1), gf = Arg(2), bf = Arg(3);
        bool rgb = rf != null && gf != null && bf != null && IsNumeric(rf.Type) && IsNumeric(gf.Type) && IsNumeric(bf.Type);
        int n = Math.Clamp(cob_get_int(c), 0, 7);
        var r = new DialogRequest
        {
            Kind = DialogKind.PickColor, Title = ArgText(rgb ? 4 : 1) ?? "Choose a color",
            Red = rgb ? cob_get_int(rf) : CobolColors[n].r, Green = rgb ? cob_get_int(gf) : CobolColors[n].g,
            Blue = rgb ? cob_get_int(bf) : CobolColors[n].b, Choice = n + 1,
        };
        int rc = Show(r);
        if (rc != DialogAnswer.Ok) return rc;
        cob_set_int(c, NearestCobolColor(r.Red, r.Green, r.Blue));
        if (rgb) { cob_set_int(rf, r.Red); cob_set_int(gf, r.Green); cob_set_int(bf, r.Blue); }
        return DialogAnswer.Ok;
    }

    /// <summary>CALL "SP-PICK-FONT" USING name-field size-field [title]</summary>
    [CobolBuiltin("SP-PICK-FONT")]
    public static int SP_PICK_FONT()
    {
        var name = Arg(0);
        var size = Arg(1);
        if (name == null || IsNumericItem(name)) return BadCall("SP-PICK-FONT", "the first argument must be a PIC X field for the font name");
        if (size == null || !IsNumeric(size.Type)) return BadCall("SP-PICK-FONT", "the second argument must be a numeric field for the size in points");
        var (v, s) = Num.Get(size);
        var r = new DialogRequest
        {
            Kind = DialogKind.PickFont, Title = ArgText(2) ?? "Choose a font",
            FontName = Latin1(name.Span).Trim(), FontSize = (decimal)v / (decimal)Math.Pow(10, s),
        };
        if (r.FontName.Length == 0) r.FontName = "Consolas";
        if (r.FontSize <= 0) r.FontSize = 10;
        int rc = Show(r);
        if (rc != DialogAnswer.Ok) return rc;
        StoreTyped(size, Show(Math.Round(r.FontSize, Math.Max(0, size.attr.scale))));
        return PutText(name, r.FontName);
    }

    // ------------------------------------------------------------ notify, documents, pictures

    /// <summary>CALL "SP-NOTIFY" USING text [title]: shows it and goes straight on.</summary>
    [CobolBuiltin("SP-NOTIFY")]
    public static int SP_NOTIFY()
    {
        var text = ArgText(0);
        if (text == null) return BadCall("SP-NOTIFY", "the first argument, the text, is missing");
        string title = ArgText(1) ?? "";
        if (ScreenRenderer is IProgressRenderer p) { p.Notify(title, text); return DialogAnswer.Ok; }
        if (!ScreenActive && !PlainIoOnScreen)
        {
            Out.Write(Latin1Bytes((title.Length > 0 ? $"[{title}] " : "") + text));
            Out.Write(NewLine);
            Out.Flush();
            return DialogAnswer.Ok;
        }
        var g = Grid;
        string line = (title.Length > 0 ? title + ": " : "") + text;
        g.EraseLine(g.Rows - 1, 0, BoxFg, BoxBg);
        g.Put(g.Rows - 1, 0, line.Length > g.Columns ? line[..g.Columns] : line, BoxFg, BoxBg);
        ScreenRenderer.Present(g);
        return DialogAnswer.Ok;
    }

    /// <summary>CALL "SP-OPEN-DOCUMENT" USING file-or-address: opens it with its usual program.</summary>
    [CobolBuiltin("SP-OPEN-DOCUMENT")]
    public static int SP_OPEN_DOCUMENT()
    {
        var target = ArgText(0);
        if (string.IsNullOrWhiteSpace(target)) return BadCall("SP-OPEN-DOCUMENT", "the first argument, the file or web address to open, is missing");
        target = target.Trim();
        bool web = target.Contains("://") || target.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase);
        if (!web && !File.Exists(target) && !Directory.Exists(target))
        {
            Show(new DialogRequest { Kind = DialogKind.Message, Text = $"There's no file named {target}.", Title = "Open", Icon = "WARNING" });
            return DialogAnswer.Cancelled;
        }
        if (ScreenRenderer is ScriptRenderer s) { s.Log($"[open document] {target}"); return DialogAnswer.Ok; }   // tests open nothing
        try
        {
            Process.Start(new ProcessStartInfo(web ? target : Path.GetFullPath(target)) { UseShellExecute = true });
            return DialogAnswer.Ok;
        }
        catch (Exception)
        {
            Show(new DialogRequest { Kind = DialogKind.Message, Text = $"Windows has no program set up to open {target}.", Title = "Open", Icon = "WARNING" });
            return DialogAnswer.Cancelled;
        }
    }

    /// <summary>CALL "SP-SHOW-PICTURE" USING file [title]</summary>
    [CobolBuiltin("SP-SHOW-PICTURE")]
    public static int SP_SHOW_PICTURE()
    {
        var file = ArgText(0);
        if (string.IsNullOrWhiteSpace(file)) return BadCall("SP-SHOW-PICTURE", "the first argument, the picture's file name, is missing");
        file = file.Trim();
        if (!File.Exists(file))
        {
            Show(new DialogRequest { Kind = DialogKind.Message, Text = $"There's no picture named {file}.", Title = "Picture", Icon = "WARNING" });
            return DialogAnswer.Cancelled;
        }
        var r = new DialogRequest { Kind = DialogKind.ShowPicture, Title = ArgText(1) ?? Path.GetFileName(file), File = Path.GetFullPath(file) };
        if (ScreenRenderer is IDialogRenderer real) return real.ShowDialog(r);
        var size = PictureSize(file);
        string what = size is (int w, int h) ? $"{w} x {h} pixels" : "not a picture this screen can describe";
        return Show(new DialogRequest
        {
            Kind = DialogKind.Message, Title = r.Title, Icon = "INFO",
            Text = $"Picture {Path.GetFileName(file)}: {what}. The Windows version of this program shows it.",
        });
    }

    /// <summary>Width and height from a PNG, GIF, BMP or JPEG header (no image library needed).</summary>
    static (int, int)? PictureSize(string file)
    {
        try
        {
            using var s = File.OpenRead(file);
            var h = new byte[32];
            int n = s.Read(h, 0, h.Length);
            if (n >= 24 && h[0] == 0x89 && h[1] == 'P' && h[2] == 'N' && h[3] == 'G')
                return ((h[16] << 24) | (h[17] << 16) | (h[18] << 8) | h[19], (h[20] << 24) | (h[21] << 16) | (h[22] << 8) | h[23]);
            if (n >= 10 && h[0] == 'G' && h[1] == 'I' && h[2] == 'F') return (h[6] | (h[7] << 8), h[8] | (h[9] << 8));
            if (n >= 26 && h[0] == 'B' && h[1] == 'M') return (BitConverter.ToInt32(h, 18), Math.Abs(BitConverter.ToInt32(h, 22)));
            if (n >= 4 && h[0] == 0xFF && h[1] == 0xD8)
            {
                s.Position = 2;
                while (s.Position < s.Length)
                {
                    if (s.ReadByte() != 0xFF) return null;
                    int marker = s.ReadByte();
                    int len = (s.ReadByte() << 8) | s.ReadByte();
                    if (marker is >= 0xC0 and <= 0xCF and not 0xC4 and not 0xC8 and not 0xCC)
                    {
                        s.ReadByte();
                        int height = (s.ReadByte() << 8) | s.ReadByte();
                        int width = (s.ReadByte() << 8) | s.ReadByte();
                        return (width, height);
                    }
                    s.Position += len - 2;
                }
            }
        }
        catch (Exception) { }
        return null;
    }

    // ------------------------------------------------------------ shared helpers

    /// <summary>The entries of a table passed as its first entry plus a count.</summary>
    static (List<string> items, int error) TableEntries(string who, CobField first, CobField countF)
    {
        if (first == null) return (null, BadCall(who, "the first argument, the table's first entry such as CITY (1), is missing"));
        if (countF == null || !IsNumericItem(countF)) return (null, BadCall(who, "the second argument must be the number of entries"));
        int count = cob_get_int(countF);
        if (count < 1) return (null, BadCall(who, "the number of entries is less than 1"));
        if (!Fits(first, count))
            return (null, BadCall(who, $"{count} entries of {first.size} characters go past the end of the table; pass its first entry, such as CITY (1)"));
        var items = new List<string>(count);
        for (int i = 0; i < count; i++) items.Add(Latin1((first.data + i * first.size).Span(first.size)).TrimEnd());
        return (items, 0);
    }

    static bool Fits(CobField first, int count) =>
        first.data.Arr != null && first.data.Off + first.size * count <= first.data.Arr.Length;

    // ------------------------------------------------------------ text versions

    /// <summary>The text versions of the controls in this file (Dialogs.cs TextDialog calls it).</summary>
    static int TextControl(DialogRequest r) => r.Kind switch
    {
        DialogKind.PickDate => TextPickDate(r),
        DialogKind.PickNumber => TextPickNumber(r),
        DialogKind.PickMany => TextPickMany(r),
        DialogKind.PickColor => TextPickColor(r),
        DialogKind.PickFont => TextPickFont(r),
        DialogKind.EditText => TextEditText(r),
        DialogKind.EditTable => TextEditTable(r),
        DialogKind.PrintFile or DialogKind.PrintPreview or DialogKind.PageSetup => TextPrint(r),
        _ => DialogAnswer.Cancelled,
    };

    static int TextPickDate(DialogRequest r)
    {
        var d = r.Date;
        var month = new List<string> { d.ToString("MMMM yyyy", CultureInfo.InvariantCulture), " Mo Tu We Th Fr Sa Su" };
        var first = new DateTime(d.Year, d.Month, 1);
        int pad = ((int)first.DayOfWeek + 6) % 7;
        var line = new string(' ', pad * 3);
        for (int day = 1; day <= DateTime.DaysInMonth(d.Year, d.Month); day++)
        {
            line += day == d.Day ? $"*{day,2}" : $" {day,2}";
            if ((pad + day) % 7 == 0) { month.Add(line.TrimEnd()); line = ""; }
        }
        if (line.Length > 0) month.Add(line.TrimEnd());
        month.Add("");
        month.Add("* = the date in the field. Type the date as YYYYMMDD:");
        var req = new DialogRequest { Title = r.Title, Answer = d.ToString("yyyyMMdd", CultureInfo.InvariantCulture), MaxLength = 8 };
        int rc = TextInput(req, "", month, t =>
            DateTime.TryParseExact(t.Trim(), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)
                ? (t.Trim(), null) : (null, "That isn't a date. Type it as YYYYMMDD, for example 20261128."));
        if (rc != DialogAnswer.Ok) return rc;
        r.Date = DateTime.ParseExact(req.Answer.Trim(), "yyyyMMdd", CultureInfo.InvariantCulture);
        return DialogAnswer.Ok;
    }

    static int TextPickNumber(DialogRequest r)
    {
        var req = new DialogRequest { Title = r.Title, Answer = Show(r.Number), MaxLength = 24, Numeric = true, Check = r.Check };
        int rc = TextInput(req, $"{r.Text} ({Show(r.Minimum)} to {Show(r.Maximum)})", null);
        if (rc != DialogAnswer.Ok) return rc;
        r.Number = decimal.Parse(req.Answer.Trim().Replace(DecimalPoint, '.'), NumberStyles.Number, CultureInfo.InvariantCulture);
        return DialogAnswer.Ok;
    }

    static int TextPickColor(DialogRequest r)
    {
        var pick = new DialogRequest
        {
            Kind = DialogKind.PickList, Title = r.Title, Items = Enumerable.Range(0, 8).Select(ColorEntry).ToList(),
            Choice = NearestCobolColor(r.Red, r.Green, r.Blue) + 1,
        };
        int rc = TextPickList(pick);
        if (rc != DialogAnswer.Ok) return rc;
        (r.Red, r.Green, r.Blue) = CobolColors[pick.Choice - 1];
        return DialogAnswer.Ok;
    }

    static int TextPickFont(DialogRequest r)
    {
        var name = new DialogRequest { Title = r.Title, Answer = r.FontName, MaxLength = 40 };
        int rc = TextInput(name, "Font name:", null);
        if (rc != DialogAnswer.Ok) return rc;
        var size = new DialogRequest { Title = r.Title, Answer = Show(r.FontSize), MaxLength = 6, Numeric = true };
        rc = TextInput(size, "Size in points:", null, t =>
            decimal.TryParse(t.Trim().Replace(DecimalPoint, '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var n) && n > 0 && n < 1000
                ? (t.Trim(), null) : (null, "Type a size such as 10 or 12.5."));
        if (rc != DialogAnswer.Ok) return rc;
        r.FontName = name.Answer.Trim();
        r.FontSize = decimal.Parse(size.Answer.Trim().Replace(DecimalPoint, '.'), NumberStyles.Number, CultureInfo.InvariantCulture);
        return DialogAnswer.Ok;
    }

    static int TextPickMany(DialogRequest r)
    {
        var items = r.Items;
        var flags = (bool[])r.Flags.Clone();
        int pageSize = Math.Min(14, Grid.Rows - 8);
        int pages = (items.Count + pageSize - 1) / pageSize, page = 0;
        var under = Grid.Clone();
        while (true)
        {
            Array.Copy(under.Cells, Grid.Cells, Grid.Cells.Length);
            int from = page * pageSize, to = Math.Min(items.Count, from + pageSize);
            string help = "Y = chosen, N = not." + (pages > 1 ? $"  Page {page + 1} of {pages}: PgUp / PgDn" : "");
            int inner = Math.Max(items.Skip(from).Take(to - from).Max(s => s.Length) + 4, help.Length);
            var b = DrawBox(r.Title, (to - from) + 3, Math.Min(inner, Grid.Columns - 6));
            var inputs = new List<ScreenInput>();
            for (int i = from; i < to; i++)
            {
                int row = b.Row(i - from);
                var text = items[i];
                Grid.Put(row, b.Col + 4, text.Length > b.Inner - 4 ? text[..(b.Inner - 4)] : text, BoxFg, BoxBg);
                inputs.Add(new ScreenInput
                {
                    Row = row, Col = b.Col + 1, Length = 1, Text = flags[i] ? "Y" : "N",
                    Fg = FieldFg, Bg = FieldBg, Upper = true, Description = items[i],
                });
            }
            Grid.Put(b.Row(to - from + 1), b.Col, help, BoxFg, BoxBg);
            int key = ScreenRenderer.Accept(new AcceptRequest
            {
                Grid = Grid, Inputs = inputs, Focus = 0, FunctionKeys = pages > 1,
                Check = (i, t) => t.Trim().ToUpperInvariant() is "Y" or "N" ? (t.Trim().ToUpperInvariant(), null) : (null, "Type Y or N."),
            });
            if (key == CobKey.Escape) return DialogAnswer.Cancelled;
            for (int i = from; i < to; i++) flags[i] = inputs[i - from].Text.Trim().ToUpperInvariant() == "Y";
            if (key == CobKey.PageDown) { if (page < pages - 1) page++; continue; }
            if (key == CobKey.PageUp) { if (page > 0) page--; continue; }
            if (key == CobKey.Enter) { r.Flags = flags; return DialogAnswer.Ok; }
        }
    }
}
