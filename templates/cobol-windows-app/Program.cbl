000010*>----------------------------------------------------------------
000020*> Your first COBOL Windows program.
000030*>
000040*> The window is Form1: double-click Form1.cs in Solution Explorer
000050*> to lay it out with the toolbox and the Properties panel. Every
000060*> build writes FORM1.cpy from it, so this program can use each
000070*> control's properties as Control.Property, e.g. FirstName.Text.
000080*>
000090*> Press F5 to run it.
000100*>
000110*> Layout reminder (fixed format): columns 1-6 are the sequence
000120*> number (000010, 000020, ... by tens, so new lines fit between),
000130*> column 7 is '*' for a comment, code goes in columns 8-72.
000140*>----------------------------------------------------------------
000150 IDENTIFICATION DIVISION.
000160 PROGRAM-ID. HELLOWIN.
000170
000180 DATA DIVISION.
000190 WORKING-STORAGE SECTION.
000200*> the form and all its controls, written by the build
000210     COPY FORM1.
000220 01  WS-STEP                 PIC 999.
000230
000240 PROCEDURE DIVISION.
000250 MAIN-PARA.
000260     CALL "SP-FORM-SHOW" USING FORM1
000270*>   Answer each thing the user does, until they close the window
000280     PERFORM UNTIL Form1.Event = "CLOSE"
000290         CALL "SP-FORM-WAIT" USING FORM1
000300         EVALUATE Form1.Sender ALSO Form1.Event
000310             WHEN "HELLOBUTTON" ALSO "CLICK"
000320                 PERFORM SAY-HELLO
000330             WHEN "FIRSTNAME" ALSO "ENTER"
000340                 PERFORM SAY-HELLO
000350         END-EVALUATE
000360     END-PERFORM
000370     CALL "SP-FORM-CLOSE" USING FORM1
000380     STOP RUN.
000390
000400 SAY-HELLO.
000410     IF FirstName.Text = SPACES
000420         MOVE "Please type your name first." TO Answer.Text
000430     ELSE
000440*>       a little work, to show the progress bar on the form
000450         PERFORM VARYING WS-STEP FROM 0 BY 20 UNTIL WS-STEP > 100
000460             MOVE WS-STEP TO Progress1.Value
000470             CALL "SP-FORM-UPDATE" USING FORM1
000480         END-PERFORM
000490         STRING "Hello, " DELIMITED SIZE
000500                FirstName.Text DELIMITED "  "
000510                "!" DELIMITED SIZE
000520             INTO Answer.Text
000530         IF Shout.Checked = "Y"
000540             MOVE FUNCTION UPPER-CASE (Answer.Text) TO Answer.Text
000550         END-IF
000560     END-IF.
