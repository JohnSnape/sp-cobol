// The form and the controls a COBOL Windows App's toolbox offers (FORMS.md).
//
// CobolForm asks Visual Studio's designer for toolbox items marked "SP COBOL"; every class
// below is a standard Windows Forms control with that mark and nothing else, so the
// Properties panel, the designer and the program see the ordinary control. COBOL reaches all
// of their properties as CONTROL-PROPERTY items (FormsBinding.cs).

using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace CobolDotNet.Forms;

static class Mark
{
    public const string Filter = "SP COBOL";
}

/// <summary>A form for a COBOL program: its toolbox offers the controls COBOL can drive.</summary>
[ToolboxItemFilter(Mark.Filter, ToolboxItemFilterType.Require)]
[DesignerCategory("Form")]
public class CobolForm : Form
{
    public CobolForm()
    {
        AutoScaleMode = AutoScaleMode.Font;
        Font = new Font("Segoe UI", 9f);
    }
}

[ToolboxItemFilter(Mark.Filter), ToolboxItem(true), ToolboxBitmap(typeof(Label))] public class SpLabel : Label { }
[ToolboxItemFilter(Mark.Filter), ToolboxItem(true), ToolboxBitmap(typeof(TextBox))] public class SpTextBox : TextBox { }
[ToolboxItemFilter(Mark.Filter), ToolboxItem(true), ToolboxBitmap(typeof(MaskedTextBox))] public class SpMaskedTextBox : MaskedTextBox { }
[ToolboxItemFilter(Mark.Filter), ToolboxItem(true), ToolboxBitmap(typeof(RichTextBox))] public class SpRichTextBox : RichTextBox { }
[ToolboxItemFilter(Mark.Filter), ToolboxItem(true), ToolboxBitmap(typeof(Button))] public class SpButton : Button { }
[ToolboxItemFilter(Mark.Filter), ToolboxItem(true), ToolboxBitmap(typeof(CheckBox))] public class SpCheckBox : CheckBox { }
[ToolboxItemFilter(Mark.Filter), ToolboxItem(true), ToolboxBitmap(typeof(RadioButton))] public class SpRadioButton : RadioButton { }
[ToolboxItemFilter(Mark.Filter), ToolboxItem(true), ToolboxBitmap(typeof(LinkLabel))] public class SpLinkLabel : LinkLabel { }
[ToolboxItemFilter(Mark.Filter), ToolboxItem(true), ToolboxBitmap(typeof(ListBox))] public class SpListBox : ListBox { }
[ToolboxItemFilter(Mark.Filter), ToolboxItem(true), ToolboxBitmap(typeof(CheckedListBox))] public class SpCheckedListBox : CheckedListBox { }
[ToolboxItemFilter(Mark.Filter), ToolboxItem(true), ToolboxBitmap(typeof(ComboBox))] public class SpComboBox : ComboBox { }
[ToolboxItemFilter(Mark.Filter), ToolboxItem(true), ToolboxBitmap(typeof(NumericUpDown))] public class SpNumericUpDown : NumericUpDown { }
[ToolboxItemFilter(Mark.Filter), ToolboxItem(true), ToolboxBitmap(typeof(TrackBar))] public class SpTrackBar : TrackBar { }
[ToolboxItemFilter(Mark.Filter), ToolboxItem(true), ToolboxBitmap(typeof(ProgressBar))] public class SpProgressBar : ProgressBar { }
[ToolboxItemFilter(Mark.Filter), ToolboxItem(true), ToolboxBitmap(typeof(DateTimePicker))] public class SpDateTimePicker : DateTimePicker { }
[ToolboxItemFilter(Mark.Filter), ToolboxItem(true), ToolboxBitmap(typeof(MonthCalendar))] public class SpMonthCalendar : MonthCalendar { }
[ToolboxItemFilter(Mark.Filter), ToolboxItem(true), ToolboxBitmap(typeof(PictureBox))] public class SpPictureBox : PictureBox { }
[ToolboxItemFilter(Mark.Filter), ToolboxItem(true), ToolboxBitmap(typeof(GroupBox))] public class SpGroupBox : GroupBox { }
[ToolboxItemFilter(Mark.Filter), ToolboxItem(true), ToolboxBitmap(typeof(Panel))] public class SpPanel : Panel { }
[ToolboxItemFilter(Mark.Filter), ToolboxItem(true), ToolboxBitmap(typeof(TabControl))] public class SpTabControl : TabControl { }
[ToolboxItemFilter(Mark.Filter), ToolboxItem(true), ToolboxBitmap(typeof(MenuStrip))] public class SpMenuStrip : MenuStrip { }
[ToolboxItemFilter(Mark.Filter), ToolboxItem(true), ToolboxBitmap(typeof(StatusStrip))] public class SpStatusStrip : StatusStrip { }
