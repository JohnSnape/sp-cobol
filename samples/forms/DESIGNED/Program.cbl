000010 IDENTIFICATION DIVISION.
000020 PROGRAM-ID. DESIGNED.
000030* A form laid out in the designer (Form1.Designer.cs): lists, a
000040* number box, a date, option buttons, a menu and tab pages, all
000050* through FORM1.cpy and Control.Property names.
000060 DATA DIVISION.
000070 WORKING-STORAGE SECTION.
000080     COPY FORM1.
000085 01  WS-QTY                PIC Z9.
000090 PROCEDURE DIVISION.
000100 MAIN-PARA.
000110     CALL "SP-FORM-SHOW" USING FORM1
000120     DISPLAY "TITLE " Form1.Text
000130     DISPLAY "COLORS " Colors.ItemCount " SIZES " Sizes.ItemCount
000140     DISPLAY "QTY " Qty.Value " DUE " Due.Value
000150     DISPLAY "FAST " Fast.Checked " SLOW " Slow.Checked
000160     PERFORM UNTIL Form1.Sender = "EXITITEM"
000170         CALL "SP-FORM-WAIT" USING FORM1
000180         DISPLAY "EVENT " Form1.Event " " Form1.Sender
000190         EVALUATE Form1.Sender
000200             WHEN "COLORS"
000210                 DISPLAY "  COLOR " Colors.SelectedIndex
000220             WHEN "QTY"
000230                 DISPLAY "  QTY " Qty.Value
000240             WHEN "DUE"
000250                 DISPLAY "  DUE " Due.Value
000260             WHEN "SLOW"
000270                 DISPLAY "  SLOW " Slow.Checked " " Fast.Checked
000280             WHEN "PAGES"
000290                 DISPLAY "  PAGE " Pages.SelectedIndex
000300             WHEN "GO"
000310                 PERFORM GO-PRESSED
000320         END-EVALUATE
000330     END-PERFORM
000340     CALL "SP-FORM-CLOSE" USING FORM1
000350     DISPLAY "DONE"
000360     STOP RUN.
000370
000380 GO-PRESSED.
000385     MOVE Qty.Value TO WS-QTY
000390     STRING Colors.Items (Colors.SelectedIndex + 1)
000400                DELIMITED SPACE
000410            " x " DELIMITED SIZE
000420            WS-QTY DELIMITED SIZE
000430            INTO Result.Text
000440     MOVE "Red" TO Result.BackColor
000450     MOVE "MAGENTA" TO Colors.Items (4)
000460     MOVE 4 TO Colors.ItemCount
000470     MOVE 3 TO Colors.SelectedIndex
000480     MOVE "N" TO Go.Enabled
000490     MOVE 1 TO Pages.SelectedIndex
000500     MOVE "Done" TO Form1.Text.
