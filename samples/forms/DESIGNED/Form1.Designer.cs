namespace Designed;

partial class Form1
{
    private System.ComponentModel.IContainer components = null;

    protected override void Dispose(bool disposing)
    {
        if (disposing && (components != null)) components.Dispose();
        base.Dispose(disposing);
    }

    #region Windows Form Designer generated code

    private void InitializeComponent()
    {
        components = new System.ComponentModel.Container();
        Menu1 = new System.Windows.Forms.MenuStrip();
        FileMenu = new System.Windows.Forms.ToolStripMenuItem();
        ExitItem = new System.Windows.Forms.ToolStripMenuItem();
        Colors = new System.Windows.Forms.ListBox();
        Sizes = new System.Windows.Forms.ComboBox();
        Qty = new System.Windows.Forms.NumericUpDown();
        Due = new System.Windows.Forms.DateTimePicker();
        Fast = new System.Windows.Forms.RadioButton();
        Slow = new System.Windows.Forms.RadioButton();
        Pages = new System.Windows.Forms.TabControl();
        Page1 = new System.Windows.Forms.TabPage();
        Page2 = new System.Windows.Forms.TabPage();
        Go = new System.Windows.Forms.Button();
        Result = new System.Windows.Forms.Label();
        Clock = new System.Windows.Forms.Timer(components);
        Menu1.SuspendLayout();
        ((System.ComponentModel.ISupportInitialize)Qty).BeginInit();
        Pages.SuspendLayout();
        SuspendLayout();
        //
        // Menu1
        //
        Menu1.Items.AddRange(new System.Windows.Forms.ToolStripItem[] { FileMenu });
        Menu1.Location = new System.Drawing.Point(0, 0);
        Menu1.Name = "Menu1";
        Menu1.Size = new System.Drawing.Size(480, 24);
        //
        // FileMenu
        //
        FileMenu.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] { ExitItem });
        FileMenu.Name = "FileMenu";
        FileMenu.Text = "&File";
        //
        // ExitItem
        //
        ExitItem.Name = "ExitItem";
        ExitItem.Text = "E&xit";
        //
        // Colors
        //
        Colors.Items.AddRange(new object[] { "RED", "GREEN", "BLUE" });
        Colors.Location = new System.Drawing.Point(12, 36);
        Colors.Name = "Colors";
        Colors.Size = new System.Drawing.Size(120, 64);
        //
        // Sizes
        //
        Sizes.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
        Sizes.Items.AddRange(new object[] { "SMALL", "LARGE" });
        Sizes.Location = new System.Drawing.Point(150, 36);
        Sizes.Name = "Sizes";
        Sizes.Size = new System.Drawing.Size(120, 23);
        //
        // Qty
        //
        Qty.Location = new System.Drawing.Point(150, 70);
        Qty.Maximum = new decimal(new int[] { 10, 0, 0, 0 });
        Qty.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
        Qty.Name = "Qty";
        Qty.Size = new System.Drawing.Size(60, 23);
        Qty.Value = new decimal(new int[] { 1, 0, 0, 0 });
        //
        // Due
        //
        Due.Format = System.Windows.Forms.DateTimePickerFormat.Short;
        Due.Location = new System.Drawing.Point(290, 36);
        Due.Name = "Due";
        Due.Size = new System.Drawing.Size(120, 23);
        Due.Value = new System.DateTime(2026, 11, 28, 0, 0, 0, 0);
        //
        // Fast
        //
        Fast.Checked = true;
        Fast.Location = new System.Drawing.Point(290, 70);
        Fast.Name = "Fast";
        Fast.Size = new System.Drawing.Size(60, 20);
        Fast.TabStop = true;
        Fast.Text = "Fast";
        //
        // Slow
        //
        Slow.Location = new System.Drawing.Point(350, 70);
        Slow.Name = "Slow";
        Slow.Size = new System.Drawing.Size(60, 20);
        Slow.Text = "Slow";
        //
        // Pages
        //
        Pages.Controls.Add(Page1);
        Pages.Controls.Add(Page2);
        Pages.Location = new System.Drawing.Point(12, 110);
        Pages.Name = "Pages";
        Pages.SelectedIndex = 0;
        Pages.Size = new System.Drawing.Size(300, 80);
        //
        // Page1
        //
        Page1.Name = "Page1";
        Page1.Text = "One";
        //
        // Page2
        //
        Page2.Name = "Page2";
        Page2.Text = "Two";
        //
        // Go
        //
        Go.Location = new System.Drawing.Point(330, 110);
        Go.Name = "Go";
        Go.Size = new System.Drawing.Size(80, 28);
        Go.Text = "Go";
        //
        // Result
        //
        Result.AutoSize = true;
        Result.Location = new System.Drawing.Point(12, 200);
        Result.Name = "Result";
        Result.Size = new System.Drawing.Size(0, 15);
        //
        // Form1
        //
        ClientSize = new System.Drawing.Size(480, 230);
        Controls.Add(Result);
        Controls.Add(Go);
        Controls.Add(Pages);
        Controls.Add(Slow);
        Controls.Add(Fast);
        Controls.Add(Due);
        Controls.Add(Qty);
        Controls.Add(Sizes);
        Controls.Add(Colors);
        Controls.Add(Menu1);
        MainMenuStrip = Menu1;
        Name = "Form1";
        Text = "Designed";
        Menu1.ResumeLayout(false);
        Menu1.PerformLayout();
        ((System.ComponentModel.ISupportInitialize)Qty).EndInit();
        Pages.ResumeLayout(false);
        ResumeLayout(false);
        PerformLayout();
    }

    #endregion

    private System.Windows.Forms.MenuStrip Menu1;
    private System.Windows.Forms.ToolStripMenuItem FileMenu;
    private System.Windows.Forms.ToolStripMenuItem ExitItem;
    private System.Windows.Forms.ListBox Colors;
    private System.Windows.Forms.ComboBox Sizes;
    private System.Windows.Forms.NumericUpDown Qty;
    private System.Windows.Forms.DateTimePicker Due;
    private System.Windows.Forms.RadioButton Fast;
    private System.Windows.Forms.RadioButton Slow;
    private System.Windows.Forms.TabControl Pages;
    private System.Windows.Forms.TabPage Page1;
    private System.Windows.Forms.TabPage Page2;
    private System.Windows.Forms.Button Go;
    private System.Windows.Forms.Label Result;
    private System.Windows.Forms.Timer Clock;
}
