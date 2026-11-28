# Windows Forms controls from COBOL (2026-11-28)

Every control in Visual Studio's Windows Forms toolbox (.NET 9), and how a COBOL program
uses it in SP COBOL. There are three ways, and each control falls into one:

1. **SCREEN SECTION** draws it, in the window *and* on the DOS-style console screen.
2. **A routine you CALL**: a dialog, picker or short-lived window that opens, gets an
   answer and closes. In the window it is the real control; on the console a text
   version on the same 80x25 screen; with no screen at all, plain lines. Answers come
   back in RETURN-CODE with 88-levels in the SPDIALOG copybook (see DIALOGS.md for the
   conventions every routine follows).
3. **Not callable**: controls that stay on a window as part of its layout (containers,
   menu bars, scroll bars) or that aren't user interface at all. They need a form laid out
   in Visual Studio's designer (the COBOL Windows App template, FORMS.md: built
   2026-11-28, where Panel, GroupBox, TabControl and MenuStrip are ordinary controls with
   Control.Property names), or they belong to another part of COBOL.

Status: **built** = in SP COBOL now (all of them as of 2026-11-28; the suite tests CONTROLS
and DIALOGS drive the text versions, and an in-process smoke test checked every Windows one).

## Common Controls

| Control | How from COBOL | Status |
|---|---|---|
| Button | SCREEN SECTION: function keys (with CRT STATUS) become buttons in the window | built |
| CheckBox | SCREEN SECTION: a 1-character `PIC X` input field | built |
| CheckedListBox | `CALL "SP-PICK-MANY"`: tick any number of entries of a table | built |
| ComboBox | `CALL "SP-PICK-LIST"` (choose one of a list) | built |
| DateTimePicker | `CALL "SP-PICK-DATE"` | built |
| Label | SCREEN SECTION literal (`VALUE "..."`) | built |
| LinkLabel | `CALL "SP-OPEN-DOCUMENT"` (open a web address or file) | built |
| ListBox | `CALL "SP-PICK-LIST"`, or `SP-PICK-MANY` for several | built |
| ListView | `CALL "SP-VIEW-TABLE"` (a table shown in columns, read only) | built |
| MaskedTextBox | SCREEN SECTION input field with an edited PICTURE (`PIC 99/99/9999`, `ZZ9.99`) | built |
| MonthCalendar | `CALL "SP-PICK-DATE"` | built |
| NotifyIcon | `CALL "SP-NOTIFY"` (a notification that doesn't stop the program) | built |
| NumericUpDown | `CALL "SP-PICK-NUMBER"` | built |
| PictureBox | `CALL "SP-SHOW-PICTURE"` (console: the picture's name and size) | built |
| ProgressBar | `CALL "SP-PROGRESS"`, `"SP-PROGRESS-STEP"`, `"SP-PROGRESS-END"` | built |
| RadioButton | `CALL "SP-PICK-LIST"` (one choice of a few) | built |
| RichTextBox | `CALL "SP-EDIT-TEXT"` (several lines of text; plain text, no fonts) | built |
| TextBox | SCREEN SECTION input field; multi-line: `CALL "SP-EDIT-TEXT"` | built |
| ToolTip | Not callable: hover help belongs to a designed form | — |
| TreeView | `CALL "SP-PICK-LIST"` with indented entries (a tree drawn as a list) | built |
| WebBrowser / WebView2 | `CALL "SP-OPEN-DOCUMENT"` opens the page in the user's browser | built |
| DomainUpDown | `CALL "SP-PICK-LIST"` | built |
| TrackBar | `CALL "SP-PICK-NUMBER"` | built |

## Containers

Panel, GroupBox, FlowLayoutPanel, TableLayoutPanel, SplitContainer, TabControl: **not
callable.** They arrange other controls on a window. On a screen, SCREEN SECTION's LINE and
COL do the arranging; several "tabs" are several screens a program DISPLAYs in turn.

## Menus & Toolbars

| Control | How from COBOL | Status |
|---|---|---|
| ContextMenuStrip | `CALL "SP-PICK-LIST"` (a pop-up menu is a list to choose from) | built |
| MenuStrip | Not callable (a menu bar across a designed window). A menu *screen* is a SCREEN SECTION, or `SP-PICK-LIST` | — |
| StatusStrip | SCREEN SECTION: a line at the bottom of the screen (`LINE 25`) | built |
| ToolStrip, ToolStripContainer | Not callable (window layout) | — |

## Data

| Control | How from COBOL | Status |
|---|---|---|
| DataGridView | `CALL "SP-EDIT-TABLE"`: the table's entries as rows, its fields as columns (named and checked from the COBOL data description) | built |
| DataSet, BindingSource, BindingNavigator | Not callable: data binding to databases. COBOL keeps data in files (READ/WRITE) | — |
| Chart | Not in the .NET 9 toolbox | — |

## Components (not visible, or not user interface)

| Component | How from COBOL | Status |
|---|---|---|
| Timer | Waiting: `CALL "C$SLEEP" USING seconds` / `"CBL_GC_NANOSLEEP"`, GnuCOBOL's own routines. Repeating events don't fit a COBOL program, which runs top to bottom | built |
| BackgroundWorker | Not callable: a program runs one step at a time; for a long job show `SP-PROGRESS` | — |
| ErrorProvider | SCREEN SECTION: numeric fields are already checked with plain-English messages | built |
| HelpProvider | `CALL "SP-OPEN-DOCUMENT"` with a help file | built |
| ImageList | Not needed: `SP-SHOW-PICTURE` takes a file name | — |
| EventLog, FileSystemWatcher, Process, SerialPort, DirectoryEntry, DirectorySearcher, MessageQueue, PerformanceCounter, ServiceController | Not user interface; outside this design (some are GnuCOBOL system routines, e.g. `CALL "SYSTEM"`, which SP COBOL doesn't have yet) | — |

## Printing

| Control | How from COBOL | Status |
|---|---|---|
| PrintDialog | `CALL "SP-PRINT-FILE"`: choose a printer, then print a text file (a report written with WRITE or Report Writer) | built |
| PrintPreviewDialog, PrintPreviewControl | `CALL "SP-PRINT-PREVIEW"`: show the text file as it will print, with a Print button | built |
| PageSetupDialog | `CALL "SP-PAGE-SETUP"`: margins and paper, kept for the next SP-PRINT-FILE | built |
| PrintDocument | Inside SP-PRINT-FILE | built |

On the console, printing uses Windows' default printer without a dialog (after a Yes/No
question), and preview and page setup say they need the Windows version.

## Dialogs

| Control | How from COBOL | Status |
|---|---|---|
| MessageBox | `CALL "SP-MESSAGE"` | built |
| OpenFileDialog | `CALL "SP-OPEN-FILE"` | built |
| SaveFileDialog | `CALL "SP-SAVE-FILE"` | built |
| FolderBrowserDialog | `CALL "SP-PICK-FOLDER"` | built |
| ColorDialog | `CALL "SP-PICK-COLOR"`: the COBOL color number 0-7 (as in FOREGROUND-COLOR), and the red/green/blue values | built |
| FontDialog | `CALL "SP-PICK-FONT"`: the font's name and size, as text | built |

## The new routines in detail

Arguments in [brackets] may be left off. Every routine sets RETURN-CODE: 0 OK (SP-OK),
2 Cancel (SP-CANCELLED), 3 an answer didn't fit (SP-TOO-LONG), 9 a bad CALL (SP-BAD-CALL).

| CALL | USING | Notes |
|---|---|---|
| `SP-PICK-DATE` | date-field [title] | `PIC 9(8)` YYYYMMDD, as FUNCTION CURRENT-DATE gives it. Starts on the date in the field (today if it isn't a date). |
| `SP-PICK-NUMBER` | prompt number-field minimum maximum [title] | The field's PICTURE sets the decimals; the answer is kept between minimum and maximum. |
| `SP-PICK-MANY` | first-entry count flags [title] | `flags` is a `PIC X` table with an entry per row, "Y" where ticked: `FLAG (1)`. In: what starts ticked. |
| `SP-PICK-COLOR` | color-number [red green blue] [title] | `color-number` PIC 9: COBOL color 0-7 nearest the choice; red/green/blue PIC 999 0-255 for the exact color. |
| `SP-PICK-FONT` | name-field size-field [title] | Font name (PIC X) and size in points (PIC 99V9 or similar). |
| `SP-NOTIFY` | text [title] | Returns at once. Window: a Windows notification; console: the text on the bottom line. |
| `SP-OPEN-DOCUMENT` | file-or-address | Opens it with its usual program (a web browser for http...). 2 if nothing can open it. |
| `SP-SHOW-PICTURE` | file [title] | Window: the picture, sized to fit; console: its name and size in pixels. |
| `SP-PROGRESS` | text current maximum [title] | Opens the progress box. In the window it has a Cancel button. |
| `SP-PROGRESS-STEP` | current [text] | Moves the bar; returns 2 once the user has pressed Cancel. |
| `SP-PROGRESS-END` | | Closes the box. |
| `SP-EDIT-TEXT` | first-line count [title] [read-only] | The text is a table of lines (`PIC X(n) OCCURS m`), passed as its first line. "Y" in read-only only shows it. |
| `SP-EDIT-TABLE` | first-entry count [title] | Rows = entries, columns = the entry's elementary items, headed with their COBOL names; numbers checked through their PICTURE. 2 (Cancel) leaves the table as it was. |
| `SP-VIEW-TABLE` | first-entry count [title] | The same, read only. |
| `SP-PRINT-FILE` | file [title] | A text file, printed in a fixed-width font, one line per record, form feeds start a new page. |
| `SP-PRINT-PREVIEW` | file [title] | |
| `SP-PAGE-SETUP` | | |
| `C$SLEEP` | seconds | GnuCOBOL's: waits that many seconds. |
| `CBL_GC_NANOSLEEP` | nanoseconds | GnuCOBOL's: waits that many nanoseconds. |

The table routines find the entry's fields from the COBOL data description the compiler
already writes for the Visual Studio debugger (the Watch window's names), so a program
describes nothing twice.

## How the console versions differ

- Everything is typed: dates as YYYYMMDD under a month calendar, list entries by number,
  colors from the eight COBOL colors (the Windows color dialog allows any color; the
  nearest COBOL color is returned, and the exact red/green/blue too).
- SP-EDIT-TABLE shows a grid when the columns fit on the screen, otherwise one entry at a
  time with its items one per line (PgUp / PgDn move between entries).
- SP-PROGRESS draws a text bar; there is no Cancel on the console (SP-PROGRESS-STEP gives 0).
- SP-SHOW-PICTURE gives the picture's name and size in pixels (PNG, GIF, BMP, JPEG).
- SP-PRINT-FILE asks, then prints on Windows' default printer through the file's usual
  program (Notepad for .TXT); SP-PRINT-PREVIEW and SP-PAGE-SETUP need the Windows version.
- Under the test renderer (COB_SCREEN=script) SP-OPEN-DOCUMENT and printing only log what
  they would have done.
