000010*----------------------------------------------------------------
000020* SPDIALOG: names for the SP COBOL dialog routines.
000030* COPY SPDIALOG. in WORKING-STORAGE, then for example:
000040*   CALL "SP-MESSAGE" USING "Save changes?" "Payroll"
000050*                           SP-YES-NO-CANCEL
000060*                     RETURNING SP-RESULT
000070*   IF SP-YES ...
000080* SP-MESSAGE SP-INPUT SP-OPEN-FILE SP-SAVE-FILE SP-PICK-FOLDER
000090* SP-PICK-LIST all set RETURN-CODE; RETURNING SP-RESULT keeps it.
000100*----------------------------------------------------------------
000110 01  SP-RESULT              PIC S9(4) COMP-5 VALUE 0.
000120     88  SP-OK                        VALUE 0.
000130     88  SP-YES                       VALUE 0.
000140     88  SP-NO                        VALUE 1.
000150     88  SP-CANCELLED                 VALUE 2.
000160     88  SP-TOO-LONG                  VALUE 3.
000170     88  SP-BAD-CALL                  VALUE 9.
000180 01  SP-DIALOG-WORDS.
000190     05  SP-OK-ONLY         PIC X(16) VALUE "OK".
000200     05  SP-OK-CANCEL       PIC X(16) VALUE "OK-CANCEL".
000210     05  SP-YES-NO          PIC X(16) VALUE "YES-NO".
000220     05  SP-YES-NO-CANCEL   PIC X(16) VALUE "YES-NO-CANCEL".
000230     05  SP-INFO            PIC X(16) VALUE "INFO".
000240     05  SP-WARNING         PIC X(16) VALUE "WARNING".
000250     05  SP-ERROR           PIC X(16) VALUE "ERROR".
000260     05  SP-QUESTION        PIC X(16) VALUE "QUESTION".
