using static RemControl.Design;

namespace RemControl;

internal sealed partial class MainForm : Form
{
    readonly string connectionString;
    MySqlRepository? repository;
    Workflow service = null!;
    string page = "Обзор";
    TableLayoutPanel content = null!;
    FlowLayoutPanel filters = null!;
    Control view = null!;
    Label status = null!;
    readonly string[] pages = ["Обзор", "Оборудование", "Работы", "Согласование", "График работ", "Уведомления", "История", "Отчёты", "Цеха", "Журнал", "Настройки"];

    public MainForm(string connectionString)
    {
        this.connectionString = connectionString;
        InitializeComponent();
        Load += (_, _) =>
        {
            var area = Screen.FromControl(this).WorkingArea;
            Size = new Size(Math.Min(Width, area.Width), Math.Min(Height, area.Height));
        };
        LoginScreen(true);
    }

    void Clear()
    {
        foreach (Control child in Controls.Cast<Control>().ToArray()) child.Dispose();
    }

    void LoginScreen(bool demo)
    {
        repository = null;
        Text = "РемКонтроль · Вход";
        Clear();
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, BackColor = Paper };
        layout.ColumnStyles.Add(new(SizeType.Percent, 34));
        layout.ColumnStyles.Add(new(SizeType.Percent, 66));
        Controls.Add(layout);
        var brand = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Ink, Padding = new Padding(32, 62, 18, 12) };
        var logo = Label("РемКонтроль", 28, true);
        logo.ForeColor = Orange;
        var desc = Label("Учёт оборудования\nи обслуживание\nпроизводственных цехов", 15);
        desc.ForeColor = Color.White;
        brand.Controls.AddRange([logo, desc]);
        layout.Controls.Add(brand, 0, 0);

        var fields = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(32, 28, 12, 18) };
        fields.Controls.Add(Label("Вход в систему", 24, true));
        var modes = Row();
        modes.Controls.AddRange([Button("Демонстрационный", () => LoginScreen(true), demo), Button("Рабочий", () => LoginScreen(false), !demo)]);
        fields.Controls.Add(modes);
        fields.Controls.Add(Label(demo ? "MySQL Server · учебная база remcontrol" : "MySQL Server · рабочая база remcontrol", 11));
        var login = new TextBox { AccessibleName = "Логин", Width = 280 };
        var password = new TextBox { AccessibleName = "Пароль", Width = 280, UseSystemPasswordChar = true };
        fields.Controls.AddRange([Label("Логин"), login, Label("Пароль"), password]);
        var show = new CheckBox { Text = "Показать пароль", AutoSize = true };
        show.CheckedChanged += (_, _) => password.UseSystemPasswordChar = !show.Checked;
        fields.Controls.Add(show);
        void Enter(string who, bool quick)
        {
            var store = new MySqlRepository(connectionString, demo);
            Workflow.Need(!store.NeedsSetup(), "Сначала создайте учётную запись главного механика.");
            var workflow = new Workflow(store);
            workflow.Login(who, password.Text, quick);
            repository = store;
            service = workflow;
            page = "Обзор";
            ShowMain();
        }
        var sign = Button("Войти", () => Enter(login.Text.Trim(), false), true);
        fields.Controls.Add(sign);
        AcceptButton = sign;
        if (demo)
        {
            fields.Controls.Add(Button("Войти как механик цеха", () => Enter("mechanic", true)));
            fields.Controls.Add(Button("Войти как главный механик", () => Enter("chief", true)));
        }
        else
        {
            fields.Controls.Add(Button("Первичная настройка", () =>
            {
                var store = new MySqlRepository(connectionString, false);
                Workflow.Need(store.NeedsSetup(), "Рабочий профиль уже настроен.");
                using var editor = new Editor("Первичная настройка");
                var name = editor.Input("Имя главного механика");
                var account = editor.Input("Логин");
                var secret = editor.Input("Пароль от 8 символов", secret: true);
                editor.Apply("Создать профиль", () => store.InitializeWork(account.Text, name.Text, secret.Text));
                if (editor.Run(this)) login.Text = account.Text.Trim();
            }));
        }
        layout.Controls.Add(fields, 1, 0);
    }

    void ShowMain()
    {
        SuspendLayout();
        try
        {
            AcceptButton = null;
            Clear();
            var shell = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, BackColor = Paper };
            shell.ColumnStyles.Add(new(SizeType.Absolute, 202));
            shell.ColumnStyles.Add(new(SizeType.Percent, 100));
            Controls.Add(shell);
            var menu = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, BackColor = Ink, Padding = new Padding(12, 12, 6, 8) };
            var brand = Label("РемКонтроль", 15, true);
            brand.ForeColor = Orange;
            menu.Controls.Add(brand);
            foreach (var name in pages.Where(x => service.Chief || x is not ("Отчёты" or "Согласование" or "Журнал")))
            {
                var b = Button(name, () => Navigate(name));
                b.AutoSize = false;
                b.Width = 158;
                b.TextAlign = ContentAlignment.MiddleLeft;
                b.BackColor = page == name ? Color.FromArgb(58, 65, 74) : Ink;
                b.ForeColor = page == name ? Orange : Color.White;
                b.Margin = new Padding(0, 1, 0, 2);
                b.FlatAppearance.BorderSize = 0;
                menu.Controls.Add(b);
            }
            var user = Label(service.User.Name + "\n" + service.User.Role, 9);
            user.ForeColor = Color.White;
            menu.Controls.AddRange([user, Button("Выйти", () => { service.Logout(); LoginScreen(repository!.Demo); })]);
            shell.Controls.Add(menu, 0, 0);

            content = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(18, 9, 14, 7) };
            content.ColumnStyles.Add(new(SizeType.Percent, 100));
            content.RowStyles.Add(new(SizeType.AutoSize));
            content.RowStyles.Add(new(SizeType.AutoSize));
            content.RowStyles.Add(new(SizeType.Percent, 100));
            content.RowStyles.Add(new(SizeType.AutoSize));
            shell.Controls.Add(content, 1, 0);
            var top = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, Margin = Padding.Empty };
            top.ColumnStyles.Add(new(SizeType.Percent, 100));
            top.ColumnStyles.Add(new(SizeType.AutoSize));
            top.Controls.Add(Label(page, 24, true), 0, 0);
            var headerActions = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Right, Margin = Padding.Empty };
            var date = Label(DateTime.Today.ToString("dd.MM.yyyy"));
            date.Margin = new Padding(0, 12, 20, 0);
            headerActions.Controls.AddRange([date, Button("Обновить", () => { service.Refresh(); ShowMain(); })]);
            top.Controls.Add(headerActions, 1, 0);
            content.Controls.Add(top, 0, 0);
            filters = Row();
            content.Controls.Add(filters, 0, 1);
            view = new Panel();
            content.Controls.Add(view, 0, 2);
            status = Label("", 9);
            status.ForeColor = Muted;
            content.Controls.Add(status, 0, 3);
            Text = "РемКонтроль · " + page;
            RenderPage();
        }
        finally { ResumeLayout(); }
    }

    void Navigate(string target)
    {
        page = target;
        service.Refresh();
        ShowMain();
    }

    void Display(Control control, string message = "")
    {
        content.Controls.Remove(view);
        view.Dispose();
        view = control;
        view.Dock = DockStyle.Fill;
        content.Controls.Add(view, 0, 2);
        status.Text = (repository!.Demo ? "Демонстрационный режим" : "Рабочий режим") + "   ·   MySQL Server" + (message == "" ? "" : "   ·   " + message);
    }

    void RenderPage()
    {
        switch (page)
        {
            case "Оборудование": Machines(); break;
            case "Работы": Jobs(); break;
            case "Согласование": Jobs(approval: true); break;
            case "График работ": Schedule(); break;
            case "Уведомления": Notices(); break;
            case "История": Jobs(history: true); break;
            case "Отчёты": Reports(); break;
            case "Цеха": Shops(); break;
            case "Журнал": Audit(); break;
            case "Настройки": Settings(); break;
            default: Overview(); break;
        }
    }

    string ShopName(int id) => service.Shops.FirstOrDefault(x => x.Id == id)?.Name ?? "—";
    string PersonName(int id) => service.People.FirstOrDefault(x => x.Id == id)?.Name ?? "Главный механик";
    Machine Equipment(int id) => service.Machines.First(x => x.Id == id);

    static DataGridView Table(string[] headers)
    {
        var grid = Grid();
        for (int i = 0; i < headers.Length; i++)
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "c" + i, HeaderText = headers[i], SortMode = DataGridViewColumnSortMode.Automatic, MinimumWidth = 65 });
        return grid;
    }

    static void AddRow(DataGridView grid, object tag, params object?[] values)
    {
        var row = grid.Rows[grid.Rows.Add(values)];
        row.Tag = tag;
        foreach (DataGridViewCell cell in row.Cells)
            cell.ToolTipText = Convert.ToString(cell.Value) ?? "";
    }

    void OpenRows(DataGridView grid, Action<object> open)
    {
        grid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && grid.Rows[e.RowIndex].Tag is object item)
                Guard(() => open(item));
        };
    }

    static T Chosen<T>(DataGridView grid) where T : class =>
        grid.CurrentRow?.Tag as T ?? throw new InvalidOperationException("Выберите строку в списке.");
}
