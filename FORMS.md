# Windows forms from COBOL (2026-11-28)

Status: **built**. Runtime `CobolDotNet.Forms` (FormsBinding.cs, WinUi.cs, CobolControls.cs),
SDK `CobolForms.cs` (the copybooks) and the dot rewrite in `CobolCompile.cs`, template
`templates/cobol-windows-app` (`dotnet new cobol-windows`, "COBOL Windows App"). Tests:
`tools/run-forms-tests.ps1` (samples/forms: HELLOWIN = the template, DESIGNED, PROGFORM).

The user asked for two ways to build a Windows program's screens in SP COBOL, both
working with the same COBOL code:

1. **Drag and drop**: lay out a form in Visual Studio's Windows Forms designer, with the
   toolbox and the Properties panel, as most programmers do.
2. **Programmatically**: the COBOL program adds the controls itself.

and to reach every control's properties from COBOL as `FirstName.Enabled`, where
FirstName is the name the programmer gave the control. A progress bar can sit on the form
like any control, or pop up (`SP-PROGRESS`, CONTROLS.md). Text boxes, buttons and the rest
are ordinary controls with all their properties.

## Properties are COBOL data items

`FirstName.Enabled` is the data item `FIRSTNAME-ENABLED`: the control's name, a hyphen,
the property's name as the Properties panel shows it. In the PROCEDURE DIVISION the dot
between two names is turned into that hyphen when the program is compiled, so both
spellings work:

```cobol
           MOVE "N" TO SaveButton.Enabled
           MOVE "Ada" TO FirstName.Text
           IF FirstName.Text = SPACES ...
           MOVE 40 TO Progress1.Value
```

Why a hyphen and not `ENABLED OF FIRSTNAME`: TEXT, VALUE, LEFT, TOP, DATE, COLOR, FONT,
SIZE, EVENT and CONTROL are COBOL reserved words, so properties can't be data items of
those names. `FIRSTNAME-TEXT` never is. Turning `.` into `-` keeps every line and column
where it was (compiler messages and the debugger stay right), and needs no grammar change.

Values: text properties are `PIC X`; yes/no properties (Enabled, Visible, Checked) are
`PIC X` with `Y` or `N`; numbers are numeric items; dates are `PIC 9(8)` YYYYMMDD; colors are a
COBOL color number 0-7 (numeric item) or a color name (`PIC X`, e.g. `Red`); choices from a
list (Dock, TextAlign ...) are their names in `PIC X`. Indexes keep .NET's meaning
(SelectedIndex 0 is the first entry, -1 is none). A list's entries are a table:
`ListBox1-Items` (`PIC X(n) OCCURS m`) and `ListBox1-ItemCount`.

Any property of the control can be used, not only the ones in the generated copybook: add
a data item named `CONTROL-PROPERTY` under the control's group and it is bound by name.

## The form is a COBOL group

```cobol
       01  FORM1.
           05  FORM1-TEXT          PIC X(100).
           05  FORM1-EVENT         PIC X(16).
           05  FORM1-SENDER        PIC X(31).
           05  FIRSTNAME.
               10  FIRSTNAME-TEXT    PIC X(256).
               10  FIRSTNAME-ENABLED PIC X.
               ...
           05  SAVEBUTTON.
               10  SAVEBUTTON-TEXT   PIC X(100).
               ...
```

For a form laid out in the designer, **the build writes this copybook** (`FORM1.cpy`, from
`Form1.Designer.cs`) every time it builds; the program says `COPY FORM1.` in
WORKING-STORAGE. For the programmatic way the programmer writes the groups.

## Running it: an event loop

```cobol
           CALL "SP-FORM-SHOW" USING FORM1
           PERFORM UNTIL Form1.Event = "CLOSE"
               CALL "SP-FORM-WAIT" USING FORM1
               EVALUATE Form1.Sender ALSO Form1.Event
                   WHEN "SAVEBUTTON" ALSO "CLICK"
                       PERFORM SAVE-THE-NAME
               END-EVALUATE
           END-PERFORM
           CALL "SP-FORM-CLOSE" USING FORM1
```

| CALL | What it does |
|---|---|
| `SP-FORM-SHOW` form | Creates the form (the designer's Form1 if there is one, else an empty form) and shows it. A property that is still blank or zero in COBOL takes the designer's value; any other is sent to the form. |
| `SP-FORM-WAIT` form | Sends the properties the program changed to the form, waits for something to happen, then copies every property back into COBOL and sets `FORM-EVENT` and `FORM-SENDER`. |
| `SP-FORM-UPDATE` form | Sends the changes now without waiting (a progress bar during a long job). |
| `SP-FORM-CLOSE` form | Closes it. |
| `SP-ADD-CONTROL` form control type | Puts a new control on the form: `type` is its class name (`TextBox`, `Button`, `ProgressBar` ...), its name is the COBOL group's name, and its properties come from the group. |

Events (`FORM-EVENT`): `CLICK` (buttons, check boxes, option buttons, links, menu items,
pictures), `CHANGE` (a list's choice, a number box, slider, date, tab), `DOUBLE-CLICK`
(lists), `ENTER` (Enter in a text box), `CLOSE` (the user closed the form; it stays open
until the program calls SP-FORM-CLOSE, so it can ask "Save changes?").

## The toolbox

A COBOL Windows App has a file `CobolControls.cs` with the controls a COBOL program can
use: Label, TextBox, MaskedTextBox, RichTextBox, Button, CheckBox, RadioButton, LinkLabel,
ListBox, CheckedListBox, ComboBox, NumericUpDown, TrackBar, ProgressBar, DateTimePicker,
MonthCalendar, PictureBox, GroupBox, Panel, TabControl, MenuStrip, StatusStrip. Each is the
ordinary control (its whole Properties panel), marked "SP COBOL". Visual Studio lists the
project's own controls in a toolbox tab named after the project, at the top; checked in VS
2022 on 2026-11-28 (all 22 there, the designer shows the template's form). They have to be
in the project: the same classes inside the SP COBOL library, or generated into obj\ by
the build, don't appear in the toolbox.

The forms derive from `CobolDotNet.Forms.CobolForm`, which asks the designer for toolbox
items marked "SP COBOL" (`ToolboxItemFilter`, Require), so the standard Windows Forms tabs
should grey out. Whether Visual Studio's .NET designer does that could not be checked: the
toolbox isn't visible to automation and nothing may be clicked on this PC. Either way the
SP COBOL tab is there, and the build warns (COB2002) about a control the copybook can't
describe (a Timer, a DataGridView), which stays on the form untouched.

## Testing without a person

`COB_FORMS_SCRIPT=file` plays what a user does whenever the program waits in SP-FORM-WAIT:
`SET name.Property value`, `CLICK name`, `ENTER name`, `CLOSE`, and `EXPECT name.Property
value`, which prints PASS or FAIL. The forms open off the screen and DISPLAY goes to standard
output, so `tools/run-forms-tests.ps1` can compare a run with an approved `expected.out`.

## Where it runs

All forms, dialogs and the DOS-style text window share one Windows UI thread (`WinUi`); the
COBOL program runs on its own thread and blocks in SP-FORM-WAIT. The text window appears only
when the program first shows something on it, so a designed-form program has no empty
80x25 window.
