// Form1: lay it out in Visual Studio's designer (double-click Form1.cs in Solution
// Explorer). Its toolbox offers the controls a COBOL program can use; set their
// properties in the Properties panel. The program is Program.cbl: it reaches each control
// as Control.Property, for example FirstName.Text, through FORM1.cpy, which the build
// writes from this form every time. There is no C# to write here.
using CobolDotNet.Forms;

namespace CobolWinApp1;

public partial class Form1 : CobolForm
{
    public Form1()
    {
        InitializeComponent();
    }
}
