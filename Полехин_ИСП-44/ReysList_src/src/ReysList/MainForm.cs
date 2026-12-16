using System.Data;

namespace ReysList;

internal sealed partial class MainForm : Form
{
    private readonly Store store = null!;
    private readonly Session user = null!;
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 30_000 };
    private readonly List<Button> sections = [];
    private readonly string[] states = ["Все статусы", "Запланирован", "В рейсе", "Завершён", "Отменён", "Задержан"];
    private DateTime from = DateTime.Today;
    private DateTime to = DateTime.Today;
    private string page = "";
    private bool details = true;
    private Action? refresh;
    private (bool Driver, long Id)? historyTarget;
    public bool SignOut { get; private set; }

    public MainForm()
    {
        Ui.Style(this);
        InitializeComponent();
    }

    public MainForm(Store store, Session user) : this()
    {
        this.store = store;
        this.user = user;
        var area = Screen.FromPoint(Cursor.Position).WorkingArea;
        Size = new Size(Math.Min(1270, area.Width - 20), Math.Min(790, area.Height - 20));
        masthead.Controls.AddRange([new Mark(), Ui.Label("РейсЛист", 17, true, Ui.NavText),
            Ui.Label(user.Dispatcher ? "Диспетчерская" : "Кабинет водителя", 10, false, Ui.NavText)]);
        string[] names = user.Dispatcher
            ? ["Сводка", "Рейсы", "Путевые листы", "Расписание", "История", "Справочники", "Отчёты"]
            : ["Мои рейсы", "Мои путевые листы", "Моя история"];
        foreach (string name in names)
        {
            var button = Ui.Nav(name, () => OpenPage(name));
            sections.Add(button);
            navigation.Controls.Add(button);
        }
        masthead.Controls.Add(Ui.Nav("Профиль", Profile));
        masthead.Controls.Add(Ui.Nav("Выход", () => { SignOut = true; Close(); }));
        modeStatus.Text = (store.Demo ? "Демонстрационный режим" : "Рабочий режим") + "   ·   MySQL Server подключён";
        timer.Tick += (_, _) =>
        {
            if (Enabled && ActiveForm == this && (page is "Сводка" or "Мои рейсы"))
                Ui.Run(this, () => refresh?.Invoke());
        };
        Shown += (_, _) => { OpenPage(names[0]); timer.Start(); };
        FormClosed += (_, _) => timer.Dispose();
    }

    private void OpenPage(string name)
    {
        Ui.Run(this, () =>
        {
            page = name;
            refresh = null;
            while (content.Controls.Count > 0) content.Controls[0].Dispose();
            countStatus.Text = "";
            foreach (Button b in sections) Ui.SelectNav(b, b.Text == page);
            if (name == "Справочники") DirectoryPage();
            else if (name == "Отчёты") ReportPage();
            else TripsPage();
        });
    }

    private TableLayoutPanel Page(string title, params Control[] actions)
    {
        var stack = Ui.Stack();
        stack.AutoSize = false;
        var head = Ui.Flow(Ui.Label(title, 23, true));
        head.Controls.AddRange(actions);
        stack.Add(head);
        stack.Add(Ui.Label($"{user.Name}  ·  {(user.Dispatcher ? "Диспетчер" : "Водитель")}  ·  {DateTime.Today:dddd, d MMMM yyyy}",
            10, false, Ui.Muted));
        content.Controls.Add(stack);
        return stack;
    }

    private ComboBox Resource(bool driver) => Ui.Combo(
        new[] { new Choice(0, driver ? "Все водители" : "Все автомобили") }.Concat(store.Options(user, driver, false)), 205);

    private void OpenHistory(bool driver, long id)
    {
        historyTarget = (driver, id);
        OpenPage("История");
    }

    private void TripsPage()
    {
        bool summary = page == "Сводка";
        bool driverHome = page == "Мои рейсы";
        bool schedule = page == "Расписание";
        bool history = page.EndsWith("история", StringComparison.OrdinalIgnoreCase);
        bool bills = page.EndsWith("путевые листы", StringComparison.OrdinalIgnoreCase);
        bool shared = !history && !bills && user.Dispatcher;
        bool detailed = summary || driverHome || page == "Рейсы";
        string title = summary ? "Оперативная сводка" : page;

        var actions = new List<Control>();
        if (user.Dispatcher && !history && !bills) actions.Add(Ui.Button("＋ Создать рейс", () =>
        {
            Ui.Run(this, () =>
            {
                if (PlanEditor(null, from)) refresh?.Invoke();
            });
        }, true));
        var toggle = Ui.Button(details ? "Свернуть подробности" : "Показать подробности", null);
        if (detailed) actions.Add(toggle);
        var stack = Page(title, actions.ToArray());
        var filter = Ui.Flow();
        filter.BackColor = Color.White;
        filter.Padding = new Padding(5, 3, 5, 1);
        filter.Margin = new Padding(0, 4, 0, 5);
        var grid = Ui.Grid();
        grid.AccessibleName = "Таблица рейсов";
        var start = Ui.Date(shared ? from : DateTime.Today.AddDays(history || bills ? -30 : 0));
        var end = Ui.Date(shared ? to : DateTime.Today.AddDays(bills ? 30 : 0));
        var state = Ui.Combo(states, 142);
        var driver = user.Dispatcher ? Resource(true) : Ui.Combo([]);
        var vehicle = user.Dispatcher ? Resource(false) : bills
            ? Ui.Combo(new[] { new Choice(0, "Все автомобили") }.Concat(store.MyVehicles(user)), 205)
            : Ui.Combo([]);
        var search = Ui.Text(max: 100);
        search.Width = 175;
        search.PlaceholderText = bills ? "Номер путевого листа" : "Номер, маршрут, участник";
        var own = Ui.Combo(["Сегодня", "Предстоящие", "В рейсе", "Завершённые", "Все мои рейсы", "Выбранный период"], 175);
        var scale = Ui.Combo(["День / период", "Неделя"], 139);
        var tabs = new TabControl { Dock = DockStyle.Fill, Height = 38, SizeMode = TabSizeMode.Normal };
        tabs.TabPages.Add("Все рейсы");
        tabs.TabPages.Add("По водителю");
        tabs.TabPages.Add("По автомобилю");
        tabs.TabPages.Add("Журнал изменений");
        if (history && user.Dispatcher)
        {
            var tabHeader = new Panel { Dock = DockStyle.Fill, Height = 29 };
            tabHeader.Controls.Add(tabs);
            stack.Add(tabHeader);
        }
        void Shift(DateTime date, int? duration = null)
        {
            int days = duration ?? (scale.SelectedIndex == 1 ? 6 : (end.Value.Date - start.Value.Date).Days);
            start.Value = date;
            end.Value = date.AddDays(Math.Max(0, days));
            Reload();
        }
        if (shared)
        {
            filter.Controls.AddRange([Ui.Button("‹", () => Shift(start.Value.AddDays(-1))),
                Ui.Button("Сегодня", () => Shift(DateTime.Today, scale.SelectedIndex == 1 ? 6 : 0)),
                Ui.Button("›", () => Shift(start.Value.AddDays(1)))]);
        }
        if (driverHome)
        {
            filter.Controls.AddRange([own, start, end]);
            start.Visible = end.Visible = false;
        }
        else
        {
            filter.Controls.AddRange([Ui.Label("С"), start, Ui.Label("по"), end]);
            if (shared) filter.Controls.Add(Ui.Button("Период", () =>
            {
                var a = Ui.Date(start.Value);
                var b = Ui.Date(end.Value);
                using var dialog = new Editor("Период рейсов", "Применить", () =>
                    Format.Require(a.Value.Date <= b.Value.Date, "Начальная дата должна быть не позже конечной."));
                dialog.Field("С", a);
                dialog.Field("По", b);
                if (dialog.ShowDialog(this) == DialogResult.OK) Shift(a.Value.Date, (b.Value.Date - a.Value.Date).Days);
            }));
            if (schedule) filter.Controls.Add(scale);
            filter.Controls.Add(state);
            if (user.Dispatcher && !summary) filter.Controls.AddRange([driver, vehicle]);
            if (!user.Dispatcher && bills) filter.Controls.Add(vehicle);
            if (!summary && !schedule) filter.Controls.Add(search);
        }
        filter.Controls.Add(Ui.Button("Обновить", Reload));
        stack.Add(filter);

        var stats = Ui.Flow();
        if (summary) stack.Add(stats);
        stats.Margin = new Padding(0, 0, 0, 4);
        var active = Ui.Stack();
        active.BackColor = Ui.Pale;
        active.Padding = new Padding(10, 4, 10, 4);
        active.Margin = new Padding(0, 0, 0, 6);
        if (driverHome) stack.Add(active);
        var side = Ui.Stack();
        side.Dock = DockStyle.Top;
        side.Padding = new Padding(12, 6, 12, 6);
        var panel = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Color.White };
        panel.Controls.Add(side);
        var split = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 287));
        split.Controls.Add(grid, 0, 0);
        panel.Margin = new Padding(8, 0, 0, 0);
        split.Controls.Add(panel, 1, 0);
        void SizeDetails()
        {
            panel.Visible = detailed && details && content.ClientSize.Width >= 860;
            split.ColumnStyles[1].Width = panel.Visible ? Math.Max(270, DeviceDpi * 287 / 96) : 0;
            toggle.Text = details ? "Свернуть подробности" : "Показать подробности";
        }
        SizeDetails();
        split.SizeChanged += (_, _) => SizeDetails();
        toggle.Click += (_, _) => { details = !details; SizeDetails(); };
        stack.Add(split, true);
        var footer = Ui.Flow();
        footer.AccessibleName = "Действия выбранного рейса";
        var historyTotals = Ui.Label("", 10, true);
        var extra = Ui.Flow();
        if (summary) stack.Add(extra);
        if (history) stack.Add(historyTotals);
        stack.Add(footer);
        string attention = "";
        DataRow[] visible = [];
        bool binding = false;
        long SelectedId() => grid.CurrentRow?.DataBoundItem is DataRowView row ? row.Row.Num("id") : 0;

        void Reload() => Ui.Run(this, () => refresh?.Invoke());
        void LoadRows()
        {
            long selected = SelectedId();
            DateTime a = start.Value.Date, b = end.Value.Date;
            Format.Require(a <= b, "Начальная дата должна быть не позже конечной.");
            if (history && user.Dispatcher && tabs.SelectedIndex == 3)
            {
                var journal = Tables.Audit(store.AuditRows(user, a, b), general: true);
                visible = [];
                Ui.Bind(grid, journal);
                Clear(footer);
                historyTotals.Text = journal.Rows.Count == 0 ? "За выбранный период изменений нет" : "";
                countStatus.Text = $"   Записей · {journal.Rows.Count}";
                return;
            }
            if (shared) { from = a; to = b; }
            if (driverHome)
            {
                a = own.SelectedIndex switch
                {
                    0 or 1 => DateTime.Today,
                    5 => a,
                    _ => new DateTime(1900, 1, 1)
                };
                b = own.SelectedIndex switch { 0 => a, 5 => b, _ => new DateTime(2200, 1, 1) };
            }

            var basis = history ? "history" : bills ? "issued" : summary || schedule || driverHome ? "schedule" : "plan";
            var all = store.Trips(user, a, b, basis, Ui.Selected(driver), Ui.Selected(vehicle)).Rows.Cast<DataRow>().ToArray();
            if (history) all = all.Where(r => r.Str("status") is "completed" or "cancelled").OrderByDescending(r =>
                r.IsNull("actual_return") ? r.Str("planned_departure") : r.Str("actual_return")).ToArray();
            if (bills) all = all.Where(r => r.Num("bill_id") > 0).ToArray();
            if (summary) all = all.OrderBy(r => r.Num("late") > 0 ? 0 : r.Str("status") switch
                { "in_progress" => 1, "planned" => 2, "completed" => 3, _ => 4 }).ToArray();

            bool HasIssue(DataRow r, string issue) => issue switch
            {
                "Без путевого листа" => r.Str("status") == "planned" && r.Num("bill_id") == 0,
                "Выезд просрочен" => r.Str("status") == "planned" && r.Time("planned_departure") < DateTime.Now,
                "Возвращение просрочено" => r.Num("late") > 0,
                "Занятость" => r.Num("blocked") > 0,
                _ => true
            };

            if (summary)
            {
                Clear(stats);
                for (int i = 1; i <= 3; i++)
                {
                    int index = i;
                    string status = states[i];
                    stats.Controls.Add(Ui.Metric(status, all.Count(r => Format.State(r.Str("status")) == status),
                        index == 2 ? Ui.Blue : index == 3 ? Ui.Green : Ui.Ink,
                        () => { state.SelectedIndex = index; attention = ""; Reload(); }));
                }
                stats.Controls.Add(Ui.Metric("Просрочено", all.Count(r => r.Num("late") > 0), Ui.Red,
                    () => { state.SelectedIndex = 5; attention = ""; Reload(); }));
                Clear(extra);
                var issues = new[] { "Без путевого листа", "Выезд просрочен", "Возвращение просрочено", "Занятость" };
                bool found = false;
                foreach (string issue in issues)
                {
                    int count = all.Count(r => HasIssue(r, issue));
                    if (count == 0) continue;
                    found = true;
                    extra.Controls.Add(Ui.Button($"{issue} · {count}", () =>
                    { state.SelectedIndex = 0; attention = attention == issue ? "" : issue; Reload(); }, attention == issue));
                }
                if (!found) extra.Controls.Add(Ui.Label("Все рейсы выполняются по графику", 10, false, Ui.Green));
            }

            string phrase = search.Text.Trim();
            visible = all.Where(r => (state.SelectedIndex == 0 || (state.SelectedIndex == 5
                    ? r.Num("late") > 0 : Format.State(r.Str("status")) == state.Text)) &&
                (!driverHome || own.SelectedIndex switch
                {
                    1 => r.Str("status") == "planned" && r.Time("planned_departure") >= DateTime.Now,
                    2 => r.Str("status") == "in_progress",
                    3 => r.Str("status") == "completed",
                    _ => true
                }) && HasIssue(r, attention) && (phrase.Length == 0 || (bills
                    ? Format.Bill(r.Num("bill_id"))
                    : $"{Format.Trip(r.Num("id"))} {r.Route()} {r.Str("full_name")} {r.Str("registration_number")}")
                    .Contains(phrase, StringComparison.CurrentCultureIgnoreCase))).ToArray();
            binding = true;
            try
            {
                Ui.Bind(grid, Tables.TripGrid(visible, bills, history, schedule));
                if (selected > 0)
                    foreach (DataGridViewRow item in grid.Rows)
                        if (item.DataBoundItem is DataRowView bound && bound.Row.Num("id") == selected)
                        { grid.CurrentCell = item.Cells[0]; item.Selected = true; break; }
            }
            finally { binding = false; }
            countStatus.Text = $"   Записей · {visible.Length}";
            ShowSelection();

            if (driverHome)
            {
                Clear(active);
                var current = store.Current(user).Rows.Cast<DataRow>().ToArray();
                var upcoming = current.Where(r => r.Str("status") == "planned" && r.Time("planned_departure") >= DateTime.Now).ToArray();
                var nearest = current.FirstOrDefault(r => r.Str("status") == "in_progress") ??
                    upcoming.FirstOrDefault() ?? current.FirstOrDefault();
                active.Add(Ui.Label($"Предстоящие рейсы · {upcoming.Length}", 11, true, Ui.Accent));
                if (nearest is not null)
                {
                    active.Add(Ui.Label($"{Format.Trip(nearest.Num("id"))}  ·  {nearest.Route()}  ·  {nearest.Str("registration_number")}  ·  " +
                        $"{Format.Show(nearest["planned_departure"])}  ·  {Format.State(nearest.Str("status"))}  ·  {Format.Bill(nearest.Num("bill_id"))}"));
                    active.Add(TripActions(nearest, compact: true));
                }
                else active.Add(Ui.Label("У вас нет запланированных рейсов"));
            }
            if (history)
            {
                var closed = visible.Where(r => r.Str("status") == "completed").ToArray();
                historyTotals.Text = $"Завершено · {closed.Length}     Отменено · {visible.Length - closed.Length}     " +
                    $"Пробег · {closed.Sum(r => r.Mileage()):N0} км     Заправлено топлива · {closed.Sum(r => r.Num("fuel_added_centiliters")) / 100m:0.##} л";
                if (user.Dispatcher && Ui.Selected(vehicle) > 0 && visible.Length > 0)
                    historyTotals.Text += $"\nОдометр · {visible[0].Num("suggested_odometer"):N0} км · " +
                        string.Join(", ", closed.Select(r => r.Str("full_name")).Distinct());
            }
        }

        void ShowSelection()
        {
            if (binding) return;
            Clear(side);
            Clear(footer);
            var row = visible.FirstOrDefault(r => r.Num("id") == SelectedId());
            if (row is null)
            {
                if (detailed) side.Add(Ui.Label("Выберите рейс для просмотра подробной информации"));
                if (visible.Length == 0 && tabs.SelectedIndex != 3)
                    footer.Controls.Add(Ui.Label(bills ? "Путевые листы за выбранный период не найдены" :
                        "На выбранную дату рейсы не назначены", 10, false, Ui.Muted));
                return;
            }
            if (detailed)
            {
                side.Add(Ui.Label(Format.Trip(row.Num("id")), 18, true));
                side.Add(Ui.Label(Tables.State(row), 11, true, Tables.StateColor(Tables.State(row))));
                var label = Ui.Label(TripSummary(row));
                label.MaximumSize = new Size(DeviceDpi * 235 / 96, 0);
                side.Add(label);
                side.Add(TripActions(row, compact: false));
            }
            if (!panel.Visible || bills || history) footer.Controls.Add(TripActions(row, compact: true, bills: bills));
        }

        refresh = LoadRows;
        grid.CurrentCellChanged += (_, _) => ShowSelection();
        grid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0 && SelectedId() > 0) Action(() => { if (bills) ShowBill(SelectedId(), this); else Card(SelectedId()); });
        };
        grid.CellFormatting += (_, e) =>
        {
            if (e.RowIndex >= 0 && grid.Columns[e.ColumnIndex].Name == "Статус" && e.Value is string text)
                e.CellStyle!.ForeColor = Tables.StateColor(text);
        };
        state.SelectionChangeCommitted += (_, _) => { attention = ""; Reload(); };
        own.SelectionChangeCommitted += (_, _) => { start.Visible = end.Visible = own.SelectedIndex == 5; Reload(); };
        scale.SelectionChangeCommitted += (_, _) => Shift(start.Value.Date, scale.SelectedIndex == 1 ? 6 : 0);
        driver.SelectionChangeCommitted += (_, _) => Reload();
        vehicle.SelectionChangeCommitted += (_, _) => Reload();
        search.TextChanged += (_, _) => Reload();
        start.CloseUp += (_, _) =>
        {
            if (schedule && scale.SelectedIndex == 1) Shift(start.Value.Date, 6);
            else { if (end.Value.Date < start.Value.Date) end.Value = start.Value; Reload(); }
        };
        end.CloseUp += (_, _) => Reload();
        start.Validated += (_, _) =>
        {
            if (shared && start.Value.Date != from)
            {
                if (schedule && scale.SelectedIndex == 1) Shift(start.Value.Date, 6);
                else { if (end.Value.Date < start.Value.Date) end.Value = start.Value; Reload(); }
            }
        };
        tabs.SelectedIndexChanged += (_, _) =>
        {
            Ui.Select(driver, 0);
            Ui.Select(vehicle, 0);
            driver.Visible = tabs.SelectedIndex == 1;
            vehicle.Visible = tabs.SelectedIndex == 2;
            state.Visible = search.Visible = tabs.SelectedIndex != 3;
            Reload();
        };
        if (history && user.Dispatcher)
        {
            driver.Visible = vehicle.Visible = false;
            if (historyTarget is { } target)
            {
                tabs.SelectedIndex = target.Driver ? 1 : 2;
                Ui.Select(target.Driver ? driver : vehicle, target.Id);
                historyTarget = null;
            }
        }
        LoadRows();
    }

    private static void Clear(Control parent)
    {
        parent.SuspendLayout();
        while (parent.Controls.Count > 0) parent.Controls[0].Dispose();
        if (parent is TableLayoutPanel table) { table.RowStyles.Clear(); table.RowCount = 0; }
        parent.ResumeLayout();
    }

    private void Action(Action action) => Ui.Run(this, action);

    private void Profile()
    {
        var old = Ui.Text(max: 128, password: true);
        var secret = Ui.Text(max: 128, password: true);
        var repeat = Ui.Text(max: 128, password: true);
        using var dialog = new Editor(user.Name, "Изменить пароль", () =>
        {
            Format.Require(secret.Text == repeat.Text, "Пароли не совпадают.");
            store.ChangePassword(user, old.Text, secret.Text);
        });
        dialog.Field(store.Demo ? "Текущий пароль (если задан)" : "Текущий пароль", old);
        dialog.Field("Новый пароль", secret);
        dialog.Field("Повтор пароля", repeat);
        if (dialog.ShowDialog(this) == DialogResult.OK) MessageBox.Show(this, "Пароль изменён.", "РейсЛист");
    }
}
