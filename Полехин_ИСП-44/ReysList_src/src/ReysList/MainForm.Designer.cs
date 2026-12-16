namespace ReysList;

internal sealed partial class MainForm
{
    private TableLayoutPanel frame = null!;
    private FlowLayoutPanel masthead = null!;
    private FlowLayoutPanel navigation = null!;
    private Panel content = null!;
    private StatusStrip status = null!;
    private ToolStripStatusLabel modeStatus = null!;
    private ToolStripStatusLabel countStatus = null!;

    private void InitializeComponent()
    {
        frame = new TableLayoutPanel();
        masthead = new FlowLayoutPanel();
        navigation = new FlowLayoutPanel();
        content = new Panel();
        status = new StatusStrip();
        modeStatus = new ToolStripStatusLabel();
        countStatus = new ToolStripStatusLabel();
        SuspendLayout();
        frame.Dock = DockStyle.Fill;
        frame.ColumnCount = 1;
        frame.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        frame.RowCount = 4;
        frame.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        frame.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        frame.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        frame.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        masthead.Dock = DockStyle.Fill;
        masthead.AutoSize = true;
        masthead.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        masthead.BackColor = Ui.Navy;
        masthead.Padding = new Padding(16, 8, 12, 3);
        masthead.Margin = Padding.Empty;
        navigation.Dock = DockStyle.Fill;
        navigation.AutoSize = true;
        navigation.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        navigation.BackColor = Ui.Navy;
        navigation.Padding = new Padding(12, 1, 12, 8);
        navigation.Margin = Padding.Empty;
        content.Dock = DockStyle.Fill;
        content.Padding = new Padding(18, 8, 18, 6);
        content.Margin = Padding.Empty;
        status.Dock = DockStyle.Fill;
        status.SizingGrip = false;
        status.BackColor = Color.White;
        status.Items.AddRange([modeStatus, countStatus]);
        frame.Controls.Add(masthead, 0, 0);
        frame.Controls.Add(navigation, 0, 1);
        frame.Controls.Add(content, 0, 2);
        frame.Controls.Add(status, 0, 3);
        Controls.Add(frame);
        ClientSize = new Size(1210, 720);
        MinimumSize = new Size(790, 560);
        Text = "РейсЛист";
        ResumeLayout(false);
    }
}
