namespace RemControl;

internal static class Design
{
    public static readonly Color Ink = Color.FromArgb(32, 37, 45);
    public static readonly Color Paper = Color.FromArgb(243, 244, 246);
    public static readonly Color Orange = Color.FromArgb(231, 149, 60);
    public static readonly Color Muted = Color.FromArgb(82, 96, 113);

    public static void Guard(Action action)
    {
        try { action(); }
        catch (Exception e)
        {
            string message = e switch
            {
                InvalidOperationException => e.Message,
                MySqlConnector.MySqlException => "Не удалось подключиться к MySQL Server или выполнить запрос. Проверьте службу MySQL и параметры подключения.",
                IOException or UnauthorizedAccessException => "Не удалось открыть или сохранить файл. Проверьте доступ к папке.",
                _ => "Операция не выполнена. Проверьте значения полей."
            };
            MessageBox.Show(message, "РемКонтроль", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    public static Button Button(string title, Action action, bool accent = false)
    {
        var button = new Button
        {
            Text = title, AutoSize = true, MinimumSize = new(0, 35), Padding = new(8, 1, 8, 1),
            Margin = new(0, 2, 8, 4), FlatStyle = FlatStyle.Flat,
            BackColor = accent ? Orange : Color.White, ForeColor = Ink, Cursor = Cursors.Hand
        };
        button.FlatAppearance.BorderColor = Color.FromArgb(211, 217, 224);
        button.Click += (_, _) => Guard(action);
        return button;
    }

    public static Label Label(string title, float size = 10, bool bold = false) => new()
    {
        Text = title, AutoSize = true, Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular),
        ForeColor = Ink, Margin = new(0, 5, 12, 5)
    };

    public static FlowLayoutPanel Row() => new() { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true, Margin = Padding.Empty };

    public static ComboBox Combo(IEnumerable<string> items, string? value = null)
    {
        var box = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 190, Margin = new(0, 5, 8, 4) };
        box.Items.AddRange(items.Cast<object>().ToArray());
        if (box.Items.Count > 0) box.SelectedIndex = 0;
        if (value != null && box.Items.Contains(value)) box.SelectedItem = value;
        return box;
    }

    public static string Value(ComboBox box) => (string?)box.SelectedItem ?? "";

    public static DateTimePicker Date(DateTime value) => new()
    {
        Format = DateTimePickerFormat.Custom, CustomFormat = "dd.MM.yyyy", Value = value,
        Width = 120, Margin = new(0, 5, 8, 4)
    };

    public static DataGridView Grid()
    {
        var grid = new DataGridView
        {
            Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
            RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            BackgroundColor = Color.White, BorderStyle = BorderStyle.None, EnableHeadersVisualStyles = false,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, GridColor = Color.FromArgb(232, 236, 240)
        };
        grid.RowTemplate.Height = 36;
        grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(233, 237, 242);
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Ink;
        grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Color.FromArgb(233, 237, 242);
        grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = Ink;
        grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 10, FontStyle.Bold);
        grid.DefaultCellStyle.Padding = new Padding(6, 3, 6, 3);
        grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(6);
        grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(255, 227, 194);
        grid.DefaultCellStyle.SelectionForeColor = Ink;
        grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(249, 250, 252);
        return grid;
    }
}
