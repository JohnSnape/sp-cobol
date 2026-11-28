// The Windows versions of the SP COBOL dialog routines (CALL "SP-MESSAGE" ...), shown by
// FormsRenderer on the window's UI thread. The runtime's Screen/Dialogs.cs reads the CALL's
// arguments and writes the answer back; this only shows the dialog (design: DIALOGS.md).

using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using CobolDotNet.Runtime;
using DlgResult = CobolDotNet.Runtime.DialogAnswer;
using WinResult = System.Windows.Forms.DialogResult;

namespace CobolDotNet.Forms;

static class WinDialogs
{
    public static int Show(IWin32Window owner, DialogRequest r) => r.Kind switch
    {
        DialogKind.Message => Message(owner, r),
        DialogKind.Input => Input(owner, r),
        DialogKind.OpenFile => OpenFile(owner, r),
        DialogKind.SaveFile => SaveFile(owner, r),
        DialogKind.PickFolder => PickFolder(owner, r),
        DialogKind.PickList => PickList(owner, r),
        _ => WinControls.Show(owner, r),
    };

    internal static string Title(DialogRequest r) => string.IsNullOrWhiteSpace(r.Title) ? Application.ProductName : r.Title;

    static int Message(IWin32Window owner, DialogRequest r)
    {
        var buttons = r.Buttons switch
        {
            "OK-CANCEL" => MessageBoxButtons.OKCancel,
            "YES-NO" => MessageBoxButtons.YesNo,
            "YES-NO-CANCEL" => MessageBoxButtons.YesNoCancel,
            _ => MessageBoxButtons.OK,
        };
        var icon = r.Icon switch
        {
            "WARNING" => MessageBoxIcon.Warning,
            "ERROR" => MessageBoxIcon.Error,
            "QUESTION" => MessageBoxIcon.Question,
            _ => MessageBoxIcon.Information,
        };
        return MessageBox.Show(owner, r.Text, Title(r), buttons, icon) switch
        {
            WinResult.OK or WinResult.Yes => DlgResult.Ok,
            WinResult.No => DlgResult.No,
            _ => r.Buttons == "OK" ? DlgResult.Ok : DlgResult.Cancelled,
        };
    }

    /// <summary>A small form: prompt, one text box, OK / Cancel (and the list chooser's frame).</summary>
    internal static Form SmallForm(string title, out FlowLayoutPanel body, out Button ok)
    {
        var f = new Form
        {
            Text = title, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
            ShowInTaskbar = false, StartPosition = FormStartPosition.CenterParent,
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(12),
            Font = SystemFonts.MessageBoxFont,
        };
        body = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Dock = DockStyle.Fill };
        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Anchor = AnchorStyles.Right, Margin = new Padding(0, 10, 0, 0) };
        ok = new Button { Text = "OK", DialogResult = WinResult.OK, AutoSize = true };
        var cancel = new Button { Text = "Cancel", DialogResult = WinResult.Cancel, AutoSize = true };
        buttons.Controls.Add(cancel);
        buttons.Controls.Add(ok);
        f.AcceptButton = ok;
        f.CancelButton = cancel;
        f.Controls.Add(body);
        body.Controls.Add(buttons);   // moved to the end by the caller
        return f;
    }

    internal static void AddLast(FlowLayoutPanel body, Control c)
    {
        var buttons = body.Controls[body.Controls.Count - 1];
        body.Controls.Add(c);
        body.Controls.SetChildIndex(buttons, body.Controls.Count - 1);
    }

    static int Input(IWin32Window owner, DialogRequest r)
    {
        using var f = SmallForm(Title(r), out var body, out var ok);
        AddLast(body, new Label { Text = r.Text, AutoSize = true, MaximumSize = new Size(480, 0) });
        var box = new TextBox { Text = r.Answer ?? "", Width = 360 };
        if (r.MaxLength > 0) box.MaxLength = r.MaxLength;
        AddLast(body, box);
        f.FormClosing += (s, e) =>
        {
            if (f.DialogResult != WinResult.OK || r.Check == null) return;
            var (text, error) = r.Check(box.Text);
            if (error != null)
            {
                MessageBox.Show(f, error, Title(r), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                e.Cancel = true;
                box.Focus();
                box.SelectAll();
            }
        };
        if (f.ShowDialog(owner) != WinResult.OK) return DlgResult.Cancelled;
        r.Answer = box.Text;
        return DlgResult.Ok;
    }

    /// <summary>"Text files|*.txt|All files|*.*", or All files when it's empty or malformed.</summary>
    static string Filter(string f)
    {
        if (string.IsNullOrWhiteSpace(f)) return "All files|*.*";
        var parts = f.Split('|');
        return parts.Length % 2 == 0 && parts.All(p => p.Trim().Length > 0) ? f : "All files|*.*";
    }

    static void Start(FileDialog d, DialogRequest r)
    {
        d.Title = Title(r);
        d.Filter = Filter(r.Filter);
        var a = (r.Answer ?? "").Trim();
        if (a.Length == 0) return;
        try
        {
            var full = Path.GetFullPath(a);
            if (Directory.Exists(full)) { d.InitialDirectory = full; return; }
            d.InitialDirectory = Path.GetDirectoryName(full);
            d.FileName = Path.GetFileName(full);
        }
        catch (Exception) { }
    }

    static int OpenFile(IWin32Window owner, DialogRequest r)
    {
        using var d = new OpenFileDialog { CheckFileExists = true };
        Start(d, r);
        if (d.ShowDialog(owner) != WinResult.OK) return DlgResult.Cancelled;
        r.Answer = d.FileName;
        return DlgResult.Ok;
    }

    static int SaveFile(IWin32Window owner, DialogRequest r)
    {
        using var d = new SaveFileDialog { OverwritePrompt = true };
        Start(d, r);
        if (d.ShowDialog(owner) != WinResult.OK) return DlgResult.Cancelled;
        r.Answer = d.FileName;
        return DlgResult.Ok;
    }

    static int PickFolder(IWin32Window owner, DialogRequest r)
    {
        using var d = new FolderBrowserDialog { Description = Title(r), UseDescriptionForTitle = true, ShowNewFolderButton = true };
        var a = (r.Answer ?? "").Trim();
        if (a.Length > 0) { try { d.SelectedPath = Path.GetFullPath(a); } catch (Exception) { } }
        if (d.ShowDialog(owner) != WinResult.OK) return DlgResult.Cancelled;
        r.Answer = d.SelectedPath;
        return DlgResult.Ok;
    }

    static int PickList(IWin32Window owner, DialogRequest r)
    {
        using var f = SmallForm(Title(r), out var body, out var ok);
        var list = new ListBox { Width = 360, Height = 260, IntegralHeight = true };
        list.Items.AddRange(r.Items.Cast<object>().ToArray());
        if (r.Choice >= 1 && r.Choice <= r.Items.Count) list.SelectedIndex = r.Choice - 1;
        list.DoubleClick += (s, e) => { if (list.SelectedIndex >= 0) { f.DialogResult = WinResult.OK; f.Close(); } };
        AddLast(body, list);
        if (f.ShowDialog(owner) != WinResult.OK || list.SelectedIndex < 0) return DlgResult.Cancelled;
        r.Choice = list.SelectedIndex + 1;
        return DlgResult.Ok;
    }
}
