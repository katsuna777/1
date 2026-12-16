using System.Data;
using MySqlConnector;

namespace ReysList;

internal static class Ui
{
    public static readonly Color Ink = ColorTranslator.FromHtml("#152538");
    public static readonly Color Muted = ColorTranslator.FromHtml("#4A5E71");
    public static readonly Color Background = ColorTranslator.FromHtml("#EDF3F5");
    public static readonly Color Accent = ColorTranslator.FromHtml("#006D69");
    public static readonly Color Pale = ColorTranslator.FromHtml("#E0F2EF");
    public static readonly Color Border = ColorTranslator.FromHtml("#D5E0E7");
    public static readonly Color Warning = ColorTranslator.FromHtml("#A96310");
    public static readonly Color Green = ColorTranslator.FromHtml("#18794E");
    public static readonly Color Red = ColorTranslator.FromHtml("#B93838");
    public static readonly Color Blue = ColorTranslator.FromHtml("#315EA8");

    public static readonly Color Navy = ColorTranslator.FromHtml("#14283B");
    public static readonly Color NavButton = ColorTranslator.FromHtml("#223B50");
    public static readonly Color NavText = ColorTranslator.FromHtml("#EDF5FA");

    public static Button Nav(string text, Action action)
    {
        var button = Button(text, action);
        SelectNav(button, false);
        return button;
    }

    public static void SelectNav(Button button, bool selected)
    {
        button.BackColor = selected ? Accent : NavButton;
        button.ForeColor = NavText;
        button.FlatAppearance.BorderColor = button.BackColor;
        button.FlatAppearance.MouseOverBackColor = selected ? Accent : Navy;
    }

    public static Button Metric(string text, int count, Color tone, Action action)
    {
        var button = Button($"{count}  ·  {text}", action);
        button.MinimumSize = new Size(140, 38);
        button.ForeColor = tone;
        button.TextAlign = ContentAlignment.MiddleLeft;
        return button;
    }

    public static void Style(Form form)
    {
        form.AutoScaleDimensions = new SizeF(96, 96);
        form.AutoScaleMode = AutoScaleMode.Dpi;
        form.Font = new Font("Segoe UI", 10);
        form.ForeColor = Ink;
        form.BackColor = Background;
        form.StartPosition = FormStartPosition.CenterScreen;
    }

    public static Label Label(string value, float size = 10, bool bold = false, Color? color = null) => new()
    {
        Text = value, AutoSize = true, Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular),
        ForeColor = color ?? Ink, Margin = new Padding(3, 5, 3, 5)
    };

    public static Button Button(string value, Action? action, bool primary = false)
    {
        var b = new Button
        {
            Text = value, AutoSize = true, MinimumSize = new Size(0, 34), FlatStyle = FlatStyle.Flat,
            BackColor = primary ? Accent : Color.White, ForeColor = primary ? Color.White : Ink,
            Padding = new Padding(8, 0, 8, 0), Margin = new Padding(3, 2, 5, 4), Cursor = Cursors.Hand
        };
        b.FlatAppearance.BorderColor = primary ? Accent : Border;
        b.FlatAppearance.MouseOverBackColor = primary ? ColorTranslator.FromHtml("#005653") : Pale;
        if (action is not null) b.Click += (_, _) => action();
        return b;
    }

    public static FlowLayoutPanel Flow(params Control[] controls)
    {
        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true,
            Margin = Padding.Empty
        };
        flow.Controls.AddRange(controls);
        return flow;
    }

    public static TableLayoutPanel Stack() => new()
    {
        ColumnCount = 1, ColumnStyles = { new ColumnStyle(SizeType.Percent, 100) }, Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
        Margin = Padding.Empty
    };

    public static void Add(this TableLayoutPanel stack, Control control, bool fill = false)
    {
        int row = stack.RowCount++;
        stack.RowStyles.Add(new RowStyle(fill ? SizeType.Percent : SizeType.AutoSize, fill ? 100 : 0));
        stack.Controls.Add(control, 0, row);
    }

    public static TextBox Text(string value = "", int max = 250, bool password = false) => new()
    {
        Text = value, MaxLength = max, Width = 250, UseSystemPasswordChar = password, Margin = new Padding(3, 4, 8, 4)
    };

    public static ComboBox Combo(IEnumerable<object> choices, int width = 170)
    {
        var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = width, Margin = new Padding(3, 4, 8, 4) };
        combo.Items.AddRange(choices.ToArray());
        if (combo.Items.Count > 0) combo.SelectedIndex = 0;
        return combo;
    }

    public static long Selected(ComboBox combo) => (combo.SelectedItem as Choice)?.Id ?? 0;
    public static void Select(ComboBox combo, long id)
    {
        for (int i = 0; i < combo.Items.Count; i++)
            if (combo.Items[i] is Choice item && item.Id == id) { combo.SelectedIndex = i; return; }
    }

    public static DateTimePicker Date(DateTime value, bool time = false) => new()
    {
        Format = DateTimePickerFormat.Custom, CustomFormat = time ? ReysList.Format.Date : "dd.MM.yyyy",
        Value = value, Width = time ? 202 : 137, Margin = new Padding(3, 4, 8, 4)
    };

    public static DateTime Minutes(DateTime value) => new(value.Year, value.Month, value.Day, value.Hour, value.Minute, 0);

    public static NumericUpDown Integer(long value, int maximum = int.MaxValue) => new()
    {
        Maximum = maximum, Value = Math.Clamp(value, 0, maximum), ThousandsSeparator = true, Width = 180
    };

    public static bool Confirm(IWin32Window owner, string message) =>
        MessageBox.Show(owner, message, "РейсЛист", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2)
            == DialogResult.Yes;

    public static void Run(IWin32Window owner, Action action)
    {
        try { action(); }
        catch (Exception ex)
        {
            string message = ex switch
            {
                InvalidOperationException => ex.Message,
                UnauthorizedAccessException => "Нет доступа к папке или файлу. Проверьте права на запись.",
                MySqlException { Number: 1205 or 1213 } => "База данных занята. Повторите действие через несколько секунд.",
                MySqlException { Number: 1062 or 1451 or 1452 or 3819 } => "Запись нарушает ограничения базы. Проверьте уникальные поля и состояние записи.",
                MySqlException => "Не удалось подключиться к MySQL Server или выполнить запрос. Проверьте службу MySQL и параметры подключения.",
                IOException => "Не удалось прочитать или сохранить файл. Проверьте путь, свободное место и доступ к файлу.",
                System.Drawing.Printing.InvalidPrinterException => "В Windows не настроен доступный принтер.",
                _ => "Операция завершилась ошибкой. Подробности записаны в журнал, если папка журнала доступна."
            };
            if (ex is not InvalidOperationException)
            {
                try
                {
                    string log = Path.Combine(Store.Root, "Logs");
                    Directory.CreateDirectory(log);
                    File.AppendAllText(Path.Combine(log, "errors.txt"),
                        $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {ex.GetType().Name} ({ex.HResult:X}){Environment.NewLine}");
                }
                catch (Exception logError) when (logError is IOException or UnauthorizedAccessException) { }
            }
            MessageBox.Show(owner, message, "РейсЛист", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    public static DataGridView Grid() => new()
    {
        Dock = DockStyle.Fill, ReadOnly = true, AutoGenerateColumns = false, AllowUserToAddRows = false,
        AllowUserToDeleteRows = false, AllowUserToResizeRows = false, MultiSelect = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect, RowHeadersVisible = false,
        BackgroundColor = Color.White, BorderStyle = BorderStyle.FixedSingle, GridColor = Border,
        EnableHeadersVisualStyles = false, ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
        AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.DisplayedCells,
        DefaultCellStyle = new DataGridViewCellStyle { ForeColor = Ink, SelectionBackColor = Pale,
            SelectionForeColor = Ink, Padding = new Padding(5, 5, 5, 5), WrapMode = DataGridViewTriState.True },
        ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle { BackColor = NavButton, ForeColor = NavText,
            Padding = new Padding(5, 5, 5, 5), WrapMode = DataGridViewTriState.True },
        AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle { BackColor = Color.FromArgb(251, 252, 254) }
    };

    public static void Bind(DataGridView grid, DataTable data)
    {
        grid.DataSource = null;
        grid.Columns.Clear();
        foreach (DataColumn column in data.Columns)
        {
            if (column.ColumnName == "id") continue;
            bool wide = column.ColumnName is "Маршрут" or "Водитель" or "ФИО" or "Автомобиль";
            grid.Columns.Add(new DataGridViewTextBoxColumn
            {
                DataPropertyName = column.ColumnName, HeaderText = column.ColumnName, Name = column.ColumnName,
                SortMode = DataGridViewColumnSortMode.Automatic, MinimumWidth = wide ? 155 : 90,
                Width = wide ? 210 : column.DataType == typeof(DateTime) ? 148 : 125,
                DefaultCellStyle = new DataGridViewCellStyle
                {
                    Format = column.DataType == typeof(DateTime) ? Format.Date : column.DataType == typeof(decimal) ? "0.##" : "",
                    NullValue = "—"
                }
            });
        }
        grid.DataSource = data;
        grid.ClearSelection();
        grid.CurrentCell = null;
    }
}

internal sealed class Editor : Form
{
    private readonly TableLayoutPanel fields = Ui.Stack();
    private readonly TableLayoutPanel input = new() { Dock = DockStyle.Top, ColumnCount = 2, AutoSize = true };
    private bool dirty;
    private bool saving;

    public Editor(string caption, string action, Action commit, bool wide = false)
    {
        Ui.Style(this);
        Text = caption;
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(wide ? 770 : 590, wide ? 650 : 470);
        MinimumSize = new Size(470, 340);
        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(18, 8, 18, 10) };
        input.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 183));
        input.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        fields.Dock = DockStyle.Top;
        fields.Add(Ui.Label(caption, 18, true));
        fields.Add(input);
        scroll.Controls.Add(fields);
        var b = Ui.Button(action, null, true);
        b.Click += (_, _) =>
        {
            if (saving) return;
            saving = true;
            b.Enabled = false;
            Ui.Run(this, () =>
            {
                commit();
                dirty = false;
                DialogResult = DialogResult.OK;
                Close();
            });
            if (!IsDisposed) b.Enabled = true;
            saving = false;
        };
        var cancel = Ui.Button("Закрыть", Close);
        var footer = Ui.Flow(b, cancel);
        footer.Dock = DockStyle.Bottom;
        footer.Padding = new Padding(18, 8, 18, 8);
        Controls.Add(scroll);
        Controls.Add(footer);
        AcceptButton = b;
        CancelButton = cancel;
        FormClosing += (_, e) => { if (dirty && !Ui.Confirm(this, "Закрыть форму без сохранения изменений?")) e.Cancel = true; };
    }

    public void Field(string name, Control control)
    {
        var label = Ui.Label(name);
        label.MaximumSize = new Size(174, 0);
        label.UseMnemonic = true;
        control.AccessibleName = name.Replace("&", "");
        int row = input.RowCount++;
        input.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        input.Controls.Add(label, 0, row);
        input.Controls.Add(control, 1, row);
        if (control is TextBox text)
        {
            text.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            text.TextChanged += (_, _) => { if (!text.ReadOnly) dirty = true; };
        }
        if (control is ComboBox combo) combo.SelectionChangeCommitted += (_, _) => dirty = true;
        if (control is DateTimePicker date) date.ValueChanged += (_, _) => dirty = true;
        if (control is NumericUpDown num) num.ValueChanged += (_, _) => dirty = true;
        if (control is CheckBox check) check.CheckedChanged += (_, _) => dirty = true;
    }
}

