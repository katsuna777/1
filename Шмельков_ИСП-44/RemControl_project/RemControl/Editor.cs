namespace RemControl;

internal sealed partial class Editor : Form
{
    readonly FlowLayoutPanel fields = new()
    {
        Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true,
        Padding = new Padding(16, 5, 16, 12)
    };
    readonly FlowLayoutPanel actions = Design.Row();

    public Editor(string title)
    {
        InitializeComponent();
        Text = title;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        layout.ColumnStyles.Add(new(SizeType.Percent, 100));
        layout.RowStyles.Add(new(SizeType.Percent, 100));
        layout.RowStyles.Add(new(SizeType.AutoSize));
        layout.Controls.Add(fields, 0, 0);
        fields.ClientSizeChanged += (_, _) => ResizeFields();
        actions.Padding = new Padding(16, 2, 10, 5);
        layout.Controls.Add(actions, 0, 1);
        Controls.Add(layout);
        Load += (_, _) => Height = Math.Min(Height, Screen.FromControl(this).WorkingArea.Height - 24);
    }

    T Field<T>(string title, T control) where T : Control
    {
        fields.Controls.Add(Design.Label(title, 10, true));
        control.AccessibleName = title;
        control.Width = Math.Max(280, fields.ClientSize.Width - 56);
        fields.Controls.Add(control);
        return control;
    }

    public TextBox Input(string title, string value = "", bool secret = false, bool multiline = false) =>
        Field(title, new TextBox { Text = value, UseSystemPasswordChar = secret, Multiline = multiline, Height = multiline ? 68 : 30 });
    public ComboBox Pick(string title, IEnumerable<string> values, string? value = null) => Field(title, Design.Combo(values, value));
    public DateTimePicker Day(string title, DateTime value) => Field(title, Design.Date(value));
    public CheckBox Check(string title, bool value) => Field(title, new CheckBox { Text = title, Checked = value, AutoSize = true });

    void ResizeFields()
    {
        int width = Math.Max(280, fields.ClientSize.Width - 56);
        foreach (Control control in fields.Controls)
        {
            if (control is Label label) label.MaximumSize = new Size(width, 0);
            else if (control.Width != width) control.Width = width;
        }
    }

    public void Info(string text)
    {
        var label = Design.Label(text);
        label.MaximumSize = new Size(Math.Max(280, fields.ClientSize.Width - 56), 0);
        fields.Controls.Add(label);
    }

    public void Apply(string title, Action save, bool accent = true)
    {
        var button = Design.Button(title, () => { save(); DialogResult = DialogResult.OK; }, accent);
        actions.Controls.Add(button);
        AcceptButton ??= button;
    }

    public bool Run(IWin32Window owner)
    {
        var cancel = Design.Button("Закрыть", Close);
        actions.Controls.Add(cancel);
        CancelButton = cancel;
        return ShowDialog(owner) == DialogResult.OK;
    }
}
