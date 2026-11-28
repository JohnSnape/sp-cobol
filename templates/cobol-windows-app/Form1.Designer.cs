namespace CobolWinApp1;

partial class Form1
{
    /// <summary>Required designer variable.</summary>
    private System.ComponentModel.IContainer components = null;

    /// <summary>Clean up any resources being used.</summary>
    protected override void Dispose(bool disposing)
    {
        if (disposing && (components != null))
        {
            components.Dispose();
        }
        base.Dispose(disposing);
    }

    #region Windows Form Designer generated code

    /// <summary>
    /// Required method for Designer support - do not modify
    /// the contents of this method with the code editor.
    /// </summary>
    private void InitializeComponent()
    {
        NameLabel = new CobolDotNet.Forms.SpLabel();
        FirstName = new CobolDotNet.Forms.SpTextBox();
        HelloButton = new CobolDotNet.Forms.SpButton();
        Shout = new CobolDotNet.Forms.SpCheckBox();
        Answer = new CobolDotNet.Forms.SpLabel();
        Progress1 = new CobolDotNet.Forms.SpProgressBar();
        SuspendLayout();
        //
        // NameLabel
        //
        NameLabel.AutoSize = true;
        NameLabel.Location = new System.Drawing.Point(20, 23);
        NameLabel.Name = "NameLabel";
        NameLabel.Size = new System.Drawing.Size(88, 15);
        NameLabel.TabIndex = 0;
        NameLabel.Text = "Your name:";
        //
        // FirstName
        //
        FirstName.Location = new System.Drawing.Point(120, 20);
        FirstName.Name = "FirstName";
        FirstName.Size = new System.Drawing.Size(220, 23);
        FirstName.TabIndex = 1;
        //
        // HelloButton
        //
        HelloButton.Location = new System.Drawing.Point(120, 90);
        HelloButton.Name = "HelloButton";
        HelloButton.Size = new System.Drawing.Size(100, 28);
        HelloButton.TabIndex = 3;
        HelloButton.Text = "Say hello";
        HelloButton.UseVisualStyleBackColor = true;
        //
        // Shout
        //
        Shout.AutoSize = true;
        Shout.Location = new System.Drawing.Point(120, 55);
        Shout.Name = "Shout";
        Shout.Size = new System.Drawing.Size(90, 19);
        Shout.TabIndex = 2;
        Shout.Text = "In capitals";
        Shout.UseVisualStyleBackColor = true;
        //
        // Answer
        //
        Answer.AutoSize = true;
        Answer.Location = new System.Drawing.Point(20, 135);
        Answer.Name = "Answer";
        Answer.Size = new System.Drawing.Size(0, 15);
        Answer.TabIndex = 4;
        //
        // Progress1
        //
        Progress1.Location = new System.Drawing.Point(20, 165);
        Progress1.Name = "Progress1";
        Progress1.Size = new System.Drawing.Size(320, 18);
        Progress1.TabIndex = 5;
        //
        // Form1
        //
        AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
        AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
        ClientSize = new System.Drawing.Size(370, 205);
        Controls.Add(Progress1);
        Controls.Add(Answer);
        Controls.Add(Shout);
        Controls.Add(HelloButton);
        Controls.Add(FirstName);
        Controls.Add(NameLabel);
        Name = "Form1";
        Text = "Hello from COBOL";
        ResumeLayout(false);
        PerformLayout();
    }

    #endregion

    private CobolDotNet.Forms.SpLabel NameLabel;
    private CobolDotNet.Forms.SpTextBox FirstName;
    private CobolDotNet.Forms.SpButton HelloButton;
    private CobolDotNet.Forms.SpCheckBox Shout;
    private CobolDotNet.Forms.SpLabel Answer;
    private CobolDotNet.Forms.SpProgressBar Progress1;
}
