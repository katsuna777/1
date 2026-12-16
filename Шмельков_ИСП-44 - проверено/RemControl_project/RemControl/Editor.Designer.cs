namespace RemControl;

internal sealed partial class Editor
{
    private System.ComponentModel.IContainer? components = null;

    protected override void Dispose(bool disposing)
    {
        if (disposing && (components != null))
        {
            components.Dispose();
        }
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        SuspendLayout();
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = Design.Paper;
        ClientSize = new Size(584, 641);
        Font = new Font("Segoe UI", 10F);
        MinimumSize = new Size(440, 350);
        Name = "Editor";
        StartPosition = FormStartPosition.CenterParent;
        ResumeLayout(false);
    }
}
