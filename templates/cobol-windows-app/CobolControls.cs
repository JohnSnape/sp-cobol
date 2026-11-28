// The controls a COBOL program can use: this file puts them in the designer's toolbox, in
// this project's own tab. Each is the ordinary Windows control, so the Properties panel
// shows all its properties, and Program.cbl reaches them as Control.Property
// (FirstName.Text). Form1 is a CobolForm, which asks the toolbox for these.
// You don't need to change anything here.
using System.ComponentModel;
using System.Drawing;
using W = System.Windows.Forms;
using C = CobolDotNet.Forms;

namespace CobolWinApp1.Cobol;

[ToolboxItem(true), ToolboxItemFilter("SP COBOL"), ToolboxBitmap(typeof(W.Label))] public class Label : C.SpLabel { }
[ToolboxItem(true), ToolboxItemFilter("SP COBOL"), ToolboxBitmap(typeof(W.TextBox))] public class TextBox : C.SpTextBox { }
[ToolboxItem(true), ToolboxItemFilter("SP COBOL"), ToolboxBitmap(typeof(W.MaskedTextBox))] public class MaskedTextBox : C.SpMaskedTextBox { }
[ToolboxItem(true), ToolboxItemFilter("SP COBOL"), ToolboxBitmap(typeof(W.RichTextBox))] public class RichTextBox : C.SpRichTextBox { }
[ToolboxItem(true), ToolboxItemFilter("SP COBOL"), ToolboxBitmap(typeof(W.Button))] public class Button : C.SpButton { }
[ToolboxItem(true), ToolboxItemFilter("SP COBOL"), ToolboxBitmap(typeof(W.CheckBox))] public class CheckBox : C.SpCheckBox { }
[ToolboxItem(true), ToolboxItemFilter("SP COBOL"), ToolboxBitmap(typeof(W.RadioButton))] public class RadioButton : C.SpRadioButton { }
[ToolboxItem(true), ToolboxItemFilter("SP COBOL"), ToolboxBitmap(typeof(W.LinkLabel))] public class LinkLabel : C.SpLinkLabel { }
[ToolboxItem(true), ToolboxItemFilter("SP COBOL"), ToolboxBitmap(typeof(W.ListBox))] public class ListBox : C.SpListBox { }
[ToolboxItem(true), ToolboxItemFilter("SP COBOL"), ToolboxBitmap(typeof(W.CheckedListBox))] public class CheckedListBox : C.SpCheckedListBox { }
[ToolboxItem(true), ToolboxItemFilter("SP COBOL"), ToolboxBitmap(typeof(W.ComboBox))] public class ComboBox : C.SpComboBox { }
[ToolboxItem(true), ToolboxItemFilter("SP COBOL"), ToolboxBitmap(typeof(W.NumericUpDown))] public class NumericUpDown : C.SpNumericUpDown { }
[ToolboxItem(true), ToolboxItemFilter("SP COBOL"), ToolboxBitmap(typeof(W.TrackBar))] public class TrackBar : C.SpTrackBar { }
[ToolboxItem(true), ToolboxItemFilter("SP COBOL"), ToolboxBitmap(typeof(W.ProgressBar))] public class ProgressBar : C.SpProgressBar { }
[ToolboxItem(true), ToolboxItemFilter("SP COBOL"), ToolboxBitmap(typeof(W.DateTimePicker))] public class DateTimePicker : C.SpDateTimePicker { }
[ToolboxItem(true), ToolboxItemFilter("SP COBOL"), ToolboxBitmap(typeof(W.MonthCalendar))] public class MonthCalendar : C.SpMonthCalendar { }
[ToolboxItem(true), ToolboxItemFilter("SP COBOL"), ToolboxBitmap(typeof(W.PictureBox))] public class PictureBox : C.SpPictureBox { }
[ToolboxItem(true), ToolboxItemFilter("SP COBOL"), ToolboxBitmap(typeof(W.GroupBox))] public class GroupBox : C.SpGroupBox { }
[ToolboxItem(true), ToolboxItemFilter("SP COBOL"), ToolboxBitmap(typeof(W.Panel))] public class Panel : C.SpPanel { }
[ToolboxItem(true), ToolboxItemFilter("SP COBOL"), ToolboxBitmap(typeof(W.TabControl))] public class TabControl : C.SpTabControl { }
[ToolboxItem(true), ToolboxItemFilter("SP COBOL"), ToolboxBitmap(typeof(W.MenuStrip))] public class MenuStrip : C.SpMenuStrip { }
[ToolboxItem(true), ToolboxItemFilter("SP COBOL"), ToolboxBitmap(typeof(W.StatusStrip))] public class StatusStrip : C.SpStatusStrip { }
