// MSBuild task: a COBOL copybook for every form laid out in Visual Studio's designer.
//
// For Form1.Designer.cs it writes FORM1.cpy: the form as an 01 group, each control as a 05
// group named like the control, each property as an item CONTROL-PROPERTY (FIRSTNAME-TEXT,
// which a program may also write FirstName.Text). The runtime binds them by name
// (CobolDotNet.Forms FormsBinding); see FORMS.md. Regenerated on every build, so the
// copybook always matches the form.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;

public class CobolForms : Task
{
    [Required] public ITaskItem[] DesignerFiles { get; set; }
    [Required] public string OutputDir { get; set; }
    public string ReservedWords { get; set; }       // file: cobc --list-reserved
    public string SourceFormat { get; set; }

    [Output] public ITaskItem[] Copybooks { get; set; }

    static readonly Regex ClassRx = new Regex(@"partial\s+class\s+(?<name>\w+)");
    static readonly Regex FieldRx = new Regex(@"^\s*(?:private|internal|public|protected)?\s*(?:readonly\s+)?(?<type>[A-Za-z_][\w.]*)\s+(?<name>[A-Za-z_]\w*)\s*;\s*$", RegexOptions.Multiline);

    // what each kind of control offers COBOL (PIC for each property); the rest of a
    // control's properties work too, when a program adds the item itself
    static readonly (string prop, string pic)[] Placement =
    {
        ("ENABLED", "X"), ("VISIBLE", "X"), ("LEFT", "S9(5)"), ("TOP", "S9(5)"), ("WIDTH", "S9(5)"), ("HEIGHT", "S9(5)"),
        ("FORECOLOR", "X(20)"), ("BACKCOLOR", "X(20)"),
    };

    static (string prop, string pic)[] PropsFor(string type) => Short(type) switch
    {
        "TextBox" or "MaskedTextBox" => Join(("TEXT", "X(256)"), ("READONLY", "X")),
        "RichTextBox" => Join(("TEXT", "X(4000)"), ("READONLY", "X")),
        "Label" or "Button" or "LinkLabel" or "GroupBox" => Join(("TEXT", "X(100)")),
        "CheckBox" or "RadioButton" => Join(("TEXT", "X(100)"), ("CHECKED", "X")),
        "ListBox" or "CheckedListBox" => Join(("ITEMS", "X(60) OCCURS 100"), ("ITEMCOUNT", "9(4)"), ("SELECTEDINDEX", "S9(4)")),
        "ComboBox" => Join(("TEXT", "X(100)"), ("ITEMS", "X(60) OCCURS 100"), ("ITEMCOUNT", "9(4)"), ("SELECTEDINDEX", "S9(4)")),
        "NumericUpDown" => Join(("VALUE", "S9(9)V9(4)"), ("MINIMUM", "S9(9)V9(4)"), ("MAXIMUM", "S9(9)V9(4)")),
        "TrackBar" or "ProgressBar" => Join(("VALUE", "S9(9)"), ("MINIMUM", "S9(9)"), ("MAXIMUM", "S9(9)")),
        "DateTimePicker" => Join(("VALUE", "9(8)")),
        "MonthCalendar" => Join(("SELECTIONSTART", "9(8)")),
        "PictureBox" => Join(("IMAGELOCATION", "X(256)")),
        "TabControl" => Join(("SELECTEDINDEX", "S9(4)")),
        "Panel" or "TabPage" or "FlowLayoutPanel" or "TableLayoutPanel" or "SplitContainer" => Join(),
        "ToolStripMenuItem" => new[] { ("TEXT", "X(100)"), ("ENABLED", "X"), ("VISIBLE", "X"), ("CHECKED", "X") },
        "ToolStripButton" or "ToolStripLabel" or "ToolStripStatusLabel" => new[] { ("TEXT", "X(100)"), ("ENABLED", "X"), ("VISIBLE", "X") },
        "MenuStrip" or "StatusStrip" or "ToolStrip" => new[] { ("VISIBLE", "X") },
        "DataGridView" or "ListView" or "TreeView" or "SplitContainer" or "PropertyGrid" or "WebBrowser" => Join(),
        _ => null,
    };

    static (string, string)[] Join(params (string, string)[] own) => own.Concat(Placement).ToArray();

    static string Short(string type)
    {
        var t = type.Substring(type.LastIndexOf('.') + 1);
        return t.StartsWith("Sp") && t.Length > 2 && char.IsUpper(t[2]) ? t.Substring(2) : t;   // SpTextBox -> TextBox
    }

    // designer fields that are not controls COBOL can drive
    static readonly HashSet<string> NotControls = new(StringComparer.Ordinal)
    {
        "IContainer", "Container", "ComponentResourceManager",
    };

    // "namespace X;" and the like look like field declarations to the pattern above
    static readonly HashSet<string> Keywords = new(StringComparer.Ordinal)
    {
        "namespace", "using", "return", "goto", "throw", "break", "continue", "var", "await", "yield",
    };

    public override bool Execute()
    {
        Directory.CreateDirectory(OutputDir);
        var reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrEmpty(ReservedWords) && File.Exists(ReservedWords))
            foreach (var line in File.ReadAllLines(ReservedWords))
            {
                var w = line.Trim().Split(' ', '\t')[0];
                if (w.Length > 0 && char.IsLetter(w[0])) reserved.Add(w);
            }
        var made = new List<ITaskItem>();
        foreach (var item in DesignerFiles)
        {
            var path = item.GetMetadata("FullPath");
            var text = File.ReadAllText(path);
            var cls = ClassRx.Match(text);
            if (!cls.Success) continue;
            string form = Cobol(cls.Groups["name"].Value);
            var controls = new List<(string name, string type, (string, string)[] props)>();
            foreach (Match m in FieldRx.Matches(text))
            {
                string type = m.Groups["type"].Value, name = m.Groups["name"].Value;
                if (NotControls.Contains(Short(type)) || name == "components" || Keywords.Contains(type)) continue;
                var props = PropsFor(type);
                if (props == null)
                {
                    int line = text.Substring(0, m.Index).Count(c => c == '\n') + 1;
                    Log.LogWarning("COBOL", "COB2002", null, path, line, 0, 0, 0,
                        "'{0}' is a {1}, which a COBOL program can't use from its copybook; it stays on the form, but {2}.cpy has no items for it.",
                        name, Short(type), form);
                    continue;
                }
                controls.Add((name, type, props));
            }
            string cpy = Path.Combine(OutputDir, form + ".cpy");
            string body = Copybook(form, cls.Groups["name"].Value, Path.GetFileName(path), controls, reserved);
            if (!File.Exists(cpy) || File.ReadAllText(cpy) != body) File.WriteAllText(cpy, body);
            made.Add(new TaskItem(cpy));
        }
        Copybooks = made.ToArray();
        return !Log.HasLoggedErrors;
    }

    static string Cobol(string netName) => netName.Replace('_', '-').ToUpperInvariant();

    string Copybook(string form, string netForm, string from, List<(string name, string type, (string, string)[] props)> controls, HashSet<string> reserved)
    {
        bool free = string.Equals(SourceFormat, "free", StringComparison.OrdinalIgnoreCase);
        var lines = new List<string>
        {
            "*> " + form + ": the form " + netForm + " as COBOL data, written from " + from,
            "*> by the build (don't edit: it is written again every build).",
            "*> A control's property is CONTROL-PROPERTY, or Control.Property in the",
            "*> PROCEDURE DIVISION: MOVE \"N\" TO SaveButton.Enabled",
            "01  " + form + ".",
            "    05  " + form + "-TEXT PIC X(100).",
            "    05  " + form + "-WIDTH PIC S9(5).",
            "    05  " + form + "-HEIGHT PIC S9(5).",
            "    05  " + form + "-EVENT PIC X(16).",
            "    05  " + form + "-SENDER PIC X(31).",
        };
        foreach (var (name, type, props) in controls)
        {
            string c = Cobol(name);
            string group = reserved.Contains(c) ? c + "-CTL" : c;     // FormsBinding drops -CTL again
            lines.Add("*> " + name + ": " + Short(type));
            lines.Add("    05  " + group + ".");
            foreach (var (prop, pic) in props)
                lines.Add("        10  " + c + "-" + prop + " PIC " + pic + ".");
        }
        var sb = new StringBuilder();
        int seq = 10;
        foreach (var l in lines)
        {
            if (free) { sb.Append(l).Append("\r\n"); continue; }
            // fixed format: sequence numbers, comments as '*' in column 7, code from column 8;
            // a line that would pass column 72 puts its PIC on the next line
            string num = seq.ToString("D6");
            seq += 10;
            if (l.StartsWith("*>")) { sb.Append(num).Append('*').Append(l.Substring(2)).Append("\r\n"); continue; }
            string code = " " + l;
            if (code.Length + 6 > 72 && code.Contains(" PIC "))
            {
                int at = code.IndexOf(" PIC ", StringComparison.Ordinal);
                sb.Append(num).Append(code.Substring(0, at)).Append("\r\n");
                num = seq.ToString("D6"); seq += 10;
                sb.Append(num).Append("            ").Append(code.Substring(at + 1)).Append("\r\n");
                continue;
            }
            sb.Append(num).Append(code).Append("\r\n");
        }
        return sb.ToString();
    }
}
