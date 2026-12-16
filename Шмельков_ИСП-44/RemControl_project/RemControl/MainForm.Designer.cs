namespace RemControl;

internal sealed partial class MainForm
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
        ClientSize = new Size(1407, 846);
        Font = new Font("Segoe UI", 10F);
        MinimumSize = new Size(860, 545);
        Name = "MainForm";
        StartPosition = FormStartPosition.CenterScreen;
        Text = "РемКонтроль";
        ResumeLayout(false);
    }
}
