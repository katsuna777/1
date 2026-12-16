using MySqlConnector;
namespace Gruz;

static class UI
{
    public static readonly Color Navy = Color.FromArgb(22, 50, 78), Paper = Color.FromArgb(239, 244, 249), Amber = Color.FromArgb(255, 190, 73);
    public static string Caption(Database db) => "ГрузЗаявка   •   ООО «ГРОМ»" + (db?.Demo == true ? "   •   Демо" : "");
    public static void Style(Form f)
    {
        f.Font = new Font("Segoe UI", 10);
        f.AutoScaleDimensions = new SizeF(96, 96);
        f.AutoScaleMode = AutoScaleMode.Dpi;
        f.StartPosition = FormStartPosition.CenterParent;
        f.BackColor = Paper;
        f.ForeColor = Navy;
    }
    public static void Try(Action action, Action<Problem> error = null)
    {
        try { action(); }
        catch (Problem p) when (error != null) { error(p); }
        catch (Exception ex)
        {
            string msg = ex switch
            {
                Problem => ex.Message,
                MySqlException { Number: 1205 or 1213 } => "База занята. Повторите операцию через несколько секунд.",
                MySqlException => "Не удалось выполнить запрос к серверу MySQL. Проверьте запуск MySQL 8.0 и строку подключения.",
                _ => "Не удалось выполнить операцию. Проверьте доступ к файлу, свободное место и папку."
            };
            MessageBox.Show(msg, "ГрузЗаявка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
    public static Button Btn(string title, Action click, bool main = false, bool dark = false)
    {
        Button b = new()
        {
            Text = title,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlatStyle = FlatStyle.Flat,
            BackColor = main ? Amber : dark ? Navy : Color.White,
            ForeColor = dark ? Color.White : Navy,
            Padding = new(7, 3, 7, 3),
            Cursor = Cursors.Hand
        };
        b.FlatAppearance.BorderSize = 0;
        b.Click += (_, _) => Try(click);
        return b;
    }
    public static Label Label(string text, bool bold = false) => new()
    {
        Text = text,
        AutoSize = true,
        Margin = new(6, 9, 6, 5),
        Font = new Font("Segoe UI", 10, bold ? FontStyle.Bold : FontStyle.Regular),
        UseMnemonic = false
    };
    public static FlowLayoutPanel Bar(params Control[] controls)
    {
        FlowLayoutPanel p = new() { AutoSize = true, Dock = DockStyle.Top, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new(3) };
        p.Controls.AddRange(controls);
        return p;
    }
    public static ComboBox Choice(int width = 230) => new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = width, Margin = new(4, 7, 4, 3), DropDownWidth = Math.Max(width, 370) };
    public static TextBox Search(string hint, int width) => new() { PlaceholderText = hint, Width = width, Margin = new(5, 7, 4, 4) };
    public static DataGridView Grid()
    {
        var g = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            RowHeadersVisible = false,
            AutoGenerateColumns = false,
            MultiSelect = false,
            BackgroundColor = Color.White,
            BorderStyle = BorderStyle.None,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            EnableHeadersVisualStyles = false,
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            GridColor = Paper,
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            ColumnHeadersHeight = 39
        };
        g.RowTemplate.Height = 36;
        g.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(247, 250, 253);
        g.ColumnHeadersDefaultCellStyle = new() { BackColor = Color.FromArgb(222, 232, 242), ForeColor = Navy, SelectionBackColor = Color.FromArgb(222, 232, 242), SelectionForeColor = Navy };
        g.DefaultCellStyle = new() { SelectionBackColor = Color.FromArgb(208, 230, 248), SelectionForeColor = Navy, Padding = new(3, 0, 3, 0) };
        return g;
    }
    public static void Col(this DataGridView grid, string title, int min, bool fill = false)
    {
        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = title,
            MinimumWidth = min,
            Width = min,
            SortMode = DataGridViewColumnSortMode.NotSortable,
            AutoSizeMode = fill ? DataGridViewAutoSizeColumnMode.Fill : DataGridViewAutoSizeColumnMode.None
        });
    }
    public static void Stack(this Control parent, Control body, params Control[] top)
    {
        parent.Controls.Add(body);
        foreach (var c in top.Reverse()) parent.Controls.Add(c);
    }
    public static bool Confirm(string text) => MessageBox.Show(text, "ГрузЗаявка", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
}

class Editor : Form
{
    readonly TableLayoutPanel fields = new() { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, Padding = new(14, 6, 23, 10) };
    readonly Dictionary<string, Control> inputs = [];
    readonly ErrorProvider errors = new();
    readonly Label message = UI.Label("");
    bool dirty, saved;
    public Editor(Database db, string title)
    {
        UI.Style(this);
        Text = title + "   •   " + UI.Caption(db);
        ClientSize = new(580, 510);
        MinimumSize = new(380, 310);
        MaximizeBox = false;
        errors.ContainerControl = this;
        errors.BlinkStyle = ErrorBlinkStyle.NeverBlink;
        fields.ColumnStyles.Add(new(SizeType.Percent, 100));
        var scroll = new Panel { AutoScroll = true, Dock = DockStyle.Fill };
        scroll.Controls.Add(fields);
        Controls.Add(scroll);
        fields.Controls.Add(UI.Label(title + (db.Demo ? "   ·   Демо" : ""), true));
        FormClosing += (_, e) => { if (dirty && !saved && !UI.Confirm("Закрыть без сохранения изменений?")) e.Cancel = true; };
        FormClosed += (_, _) => errors.Dispose();
    }
    public T Add<T>(string key, string title, T input) where T : Control
    {
        inputs[key] = input;
        fields.Controls.Add(UI.Label(title));
        input.Dock = DockStyle.Top;
        input.TabIndex = inputs.Count;
        if (input is ComboBox combo) combo.DropDownWidth = Math.Min(800, Screen.PrimaryScreen.WorkingArea.Width - 40);
        fields.Controls.Add(input);
        input.TextChanged += (_, _) => { if (errors.GetError(input) != "") { errors.SetError(input, ""); message.Text = ""; } };
        input.TextChanged += (_, _) => dirty = true;
        if (input is CheckBox box) box.CheckedChanged += (_, _) => dirty = true;
        if (input is DateTimePicker dt) dt.ValueChanged += (_, _) => dirty = true;
        if (input is ComboBox cb) cb.SelectedIndexChanged += (_, _) => dirty = true;
        return input;
    }
    public TextBox Input(string key, string title, string value = "", bool lines = false) => Add(key, title, new TextBox
    {
        Text = value,
        Multiline = lines,
        Height = lines ? 55 : 27,
        ScrollBars = lines ? ScrollBars.Vertical : ScrollBars.None
    });
    public ComboBox Pick(string key, string title, IEnumerable<Entry> entries, long id)
    {
        var cb = UI.Choice(505);
        foreach (var item in entries) cb.Items.Add(item);
        cb.SelectedItem = entries.FirstOrDefault(x => x.Id == id);
        return Add(key, title, cb);
    }
    public static long Selected(ComboBox cb) => (cb.SelectedItem as Entry)?.Id ?? 0;
    public bool Run(IWin32Window owner, Action save, string label = "Сохранить")
    {
        message.ForeColor = Color.DarkRed;
        message.MaximumSize = new(420, 0);
        var footer = new Panel { AutoSize = true, Dock = DockStyle.Bottom };
        message.Dock = DockStyle.Top;
        footer.Controls.Add(message);
        var ok = UI.Btn(label, () =>
        {
            errors.Clear();
            TrySave(save);
        }, true);
        var cancel = UI.Btn("Отмена", Close);
        CancelButton = cancel;
        var buttons = UI.Bar(ok, cancel);
        buttons.Dock = DockStyle.Bottom;
        footer.Controls.Add(buttons);
        Controls.Add(footer);
        dirty = false;
        return ShowDialog(owner) == DialogResult.OK;
    }
    void TrySave(Action save) => UI.Try(() =>
    {
        save();
        saved = true;
        DialogResult = DialogResult.OK;
    }, p =>
    {
        message.Text = p.Message;
        if (inputs.TryGetValue(p.Field, out var c))
        {
            errors.SetError(c, p.Message);
            c.Focus();
            errors.SetIconAlignment(c, ErrorIconAlignment.MiddleRight);
        }
    });
}


