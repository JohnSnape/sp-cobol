# Windows dialogs from COBOL (2026-11-28)

Status: **built** (runtime `Screen/Dialogs.cs`, Windows `CobolDotNet.Forms/WinDialogs.cs`,
copybook `runtime/copy/SPDIALOG.cpy`; suite test `samples/DIALOGS.cbl`). The user chose the
defaults for the open questions: the `SP-` names, RETURN-CODE answers, all six routines.

COBOL has no statements for message boxes, file pickers or list choosers, and SP COBOL's
SCREEN SECTION covers only what a DOS screen can show (labels, text boxes, check boxes,
function-key buttons). This design adds the common Windows dialogs as **routines you CALL**,
the way GnuCOBOL offers `CBL_` routines. No new COBOL words and no grammar changes, keeping
the 2026-11-21 rule: standard COBOL plus SCREEN SECTION.

```cobol
       COPY SPDIALOG.
       ...
           CALL "SP-MESSAGE" USING "Save changes before closing?"
                                   "Payroll" SP-YES-NO-CANCEL
                             RETURNING SP-RESULT
           EVALUATE TRUE
             WHEN SP-YES       PERFORM SAVE-FILE
             WHEN SP-CANCELLED GO TO MAIN-MENU
           END-EVALUATE
```

## Goals

1. **Beginner-shaped.** One CALL per dialog, all arguments plain `PIC X` items or literals,
   the answer in a field you name, and plain-English 88-levels for the result.
2. **Works in both screen modes.** In the window (`PROG-Win.exe`) each routine shows the real
   Windows dialog. In the DOS-style console (`PROG.exe`) it shows a text version on the same
   80x25 screen. So using a dialog does **not** turn a project Windows-only: no COB2001 error,
   `ScreenMode = Both` keeps working.
3. **Testable headless.** The scripted test renderer (`COB_SCREEN=script`) answers dialogs
   from the `.keys` file, so the regression suite covers them without a desktop.

## The routines (first set)

All arguments after the first are optional; leave trailing ones off or pass `OMITTED`.
Text arguments are trimmed of trailing spaces. Results are written back space-padded.

| CALL | USING | What it does |
|---|---|---|
| `SP-MESSAGE` | text, title, buttons, icon | Message box. `buttons`: `SP-OK-ONLY` (default), `SP-OK-CANCEL`, `SP-YES-NO`, `SP-YES-NO-CANCEL`. `icon`: `SP-INFO` (default), `SP-WARNING`, `SP-ERROR`, `SP-QUESTION`. The answer is the result code. |
| `SP-INPUT` | prompt, answer-field, title | One line of text from the user. `answer-field` goes in pre-filled with its current value. Numeric fields are checked like screen fields. |
| `SP-OPEN-FILE` | file-name-field, filter, title | File-open dialog. Starts in the folder and name already in the field, returns the full path. `filter` like `"Text files|*.txt|All files|*.*"`. |
| `SP-SAVE-FILE` | file-name-field, filter, title | Save-as dialog; asks before overwriting an existing file. |
| `SP-PICK-FOLDER` | folder-field, title | Folder picker. |
| `SP-PICK-LIST` | first-entry, count, choice, title | Choose one entry from a table: pass its **first entry**, e.g. `CITY (1)`, and how many entries to offer. `choice` is a number: in = the entry to highlight, out = the one picked. This is the ListBox a DOS screen can't have, as a dialog. |

Later, if wanted: `SP-PRINT-FILE` (print dialog, then print a text file such as a report),
`SP-OPEN-DOCUMENT` (open a file or web address with its usual program), `SP-COLOR`.

### Result codes

Every routine sets `RETURN-CODE`, so `RETURNING SP-RESULT` copies it into the copybook's field:

| Code | 88-level | Meaning |
|---|---|---|
| 0 | `SP-OK`, `SP-YES` | OK / Yes / a file, folder or entry was chosen |
| 1 | `SP-NO` | No |
| 2 | `SP-CANCELLED` | Cancel, Esc, or the dialog was closed |
| 3 | `SP-TOO-LONG` | The answer didn't fit the field (it holds the start of it) |
| 9 | `SP-BAD-CALL` | An argument is missing or the wrong kind (a plain-English message is shown too) |

### SPDIALOG copybook

Shipped with the compiler package (on the copybook path, like GnuCOBOL's copy folder):

```cobol
       01  SP-RESULT        PIC S9(4) COMP-5.
           88  SP-OK              VALUE 0.
           88  SP-YES             VALUE 0.
           88  SP-NO              VALUE 1.
           88  SP-CANCELLED       VALUE 2.
           88  SP-TOO-LONG        VALUE 3.
           88  SP-BAD-CALL        VALUE 9.
       01  SP-BUTTONS-VALUES.
           05  SP-OK-ONLY        PIC X(16) VALUE "OK".
           05  SP-OK-CANCEL      PIC X(16) VALUE "OK-CANCEL".
           05  SP-YES-NO         PIC X(16) VALUE "YES-NO".
           05  SP-YES-NO-CANCEL  PIC X(16) VALUE "YES-NO-CANCEL".
           05  SP-INFO           PIC X(16) VALUE "INFO".
           05  SP-WARNING        PIC X(16) VALUE "WARNING".
           05  SP-ERROR          PIC X(16) VALUE "ERROR".
           05  SP-QUESTION       PIC X(16) VALUE "QUESTION".
```

(`SP-OK` the 88 and `SP-OK-ONLY` the button style are separate names on purpose.) The words
can also be passed as literals: `CALL "SP-MESSAGE" USING "Done." "Payroll" "OK" "INFO"`.

## The console versions

Drawn on the program's 80x25 screen (the same `ScreenGrid` SCREEN SECTION uses), in a framed
box in the middle, with what was underneath put back afterwards:

- `SP-MESSAGE`: the text wrapped to 60 columns, then the buttons as keys:
  `[O]K`, `[Y]es  [N]o  [C]ancel`. Enter picks the first, Esc is Cancel.
- `SP-INPUT`: the prompt and an input field (the same editing as a screen field).
- `SP-OPEN-FILE` / `SP-SAVE-FILE` / `SP-PICK-FOLDER`: type the name; the box lists the first ten
  sub-folders and matching files of the folder to help. Open checks the file exists, Save asks
  before replacing one. (Picking from the list with the arrow keys: later, if wanted.)
- `SP-PICK-LIST`: the entries numbered, 14 to a page (PgUp / PgDn); type the number.
- A typed answer is at most 72 characters on the console screen (the box's width).

A program that never used SCREEN SECTION and runs with output redirected (no console)
gets plain lines instead: the message printed, the answer read from standard input.

## How it's built

- **Runtime (CobolDotNet.Runtime):** a `Dialogs.cs` with one static method per routine, marked
  `[CobolProgram("SP-MESSAGE")]` and so on. CALL already finds any such method in the
  loaded assemblies, so **the compiler doesn't change**. The methods get each argument's size
  and type from `cob_procedure_params` (codegen fills it before every CALL, as libcob's
  CBL_ routines use it), validate, and hand a plain request to the screen renderer.
- **Renderer interface:** a renderer that can show real dialogs implements `IDialogRenderer`
  (`int ShowDialog(DialogRequest r)`). Without it, the runtime draws the text versions on the
  screen grid and answers them with an ordinary ACCEPT, so the console and the test renderer
  need nothing of their own. The Forms renderer (CobolDotNet.Forms) shows `MessageBox`, a small input form,
  `OpenFileDialog` / `SaveFileDialog` / `FolderBrowserDialog`, and a ListBox form, all owned
  by the program's window (modal, centred on it).
- **Name lookup:** the program's own programs win, so a program that already has an
  `SP-MESSAGE` of its own keeps calling it. The built-ins (`[CobolBuiltin]` methods) are
  looked up last.
- **The COB2001 check** stays as it is: it looks at form designer files, not CALLs, so dialogs
  never trip it.

## Testing

- Suite tests with `.keys` scripts, one per routine: answers, Esc/Cancel, answers too long,
  missing arguments, numeric `SP-INPUT`, file dialogs against a small folder the test makes.
- Forms dialogs: a smoke test (run 2026-11-28, all seven cases right) opens each one and a
  timer inside the same process fills it in and closes it through messages to its own windows,
  no keystrokes sent to the desktop, per the no-SendKeys rule.
- No stock reference exists (GnuCOBOL has no such routines), so expected outputs are
  approved by hand, as for the other screen tests.

## Portability note

Programs that CALL these routines need SP COBOL; under GnuCOBOL the CALL fails with "module not
found" unless someone supplies routines of the same names (a small C library could do that
later, with the same console versions).

