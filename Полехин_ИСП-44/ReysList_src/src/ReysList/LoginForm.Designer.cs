namespace ReysList;

internal sealed partial class LoginForm
{
    private TableLayoutPanel layout = null!;

    private void InitializeComponent()
    {
        layout = new TableLayoutPanel();
        SuspendLayout();
        layout.Name = "layout";
        layout.ColumnCount = 1;
        layout.Dock = DockStyle.Top;
        layout.Padding = new Padding(26, 19, 26, 12);
        layout.AutoSize = true;
        layout.BackColor = Color.White;
        AutoScroll = true;
        ClientSize = new Size(610, 485);
        MinimumSize = new Size(500, 400);
        Text = "РейсЛист";
        Controls.Add(layout);
        ResumeLayout(false);
    }
}