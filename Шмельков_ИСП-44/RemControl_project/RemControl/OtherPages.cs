using static RemControl.Design;

namespace RemControl;

partial class MainForm
{
    const string MonthPeriod = "Выбранный месяц";
    const string CustomPeriod = "Произвольный период";
    DateTime month = new(DateTime.Today.Year, DateTime.Today.Month, 1);
    DateTime firstCustom = DateTime.Today;
    DateTime lastCustom = DateTime.Today;
    string period = MonthPeriod;
    string scheduleStatus = "Все статусы";
    bool calendarView;

    void Schedule()
    {
        var today = DateTime.Today;
        var (first, last) = period switch
        {
            "Сегодня" => (today, today),
            "Ближайшие 7 дней" => (today, today.AddDays(6)),
            "Ближайшие 30 дней" => (today, today.AddDays(29)),
            CustomPeriod => (firstCustom, lastCustom),
            _ => (month, month.AddMonths(1).AddDays(-1))
        };
        var range = Label(period == MonthPeriod ? month.ToString("MMMM yyyy")
            : first == last ? first.ToString("dd.MM.yyyy") : $"{first:dd.MM.yyyy} — {last:dd.MM.yyyy}", 12, true);
        range.Margin = new Padding(3, 10, 12, 4);
        var previous = Button("‹", () => { month = month.AddMonths(-1); ShowMain(); });
        var next = Button("›", () => { month = month.AddMonths(1); ShowMain(); });
        previous.AccessibleName = "Предыдущий месяц";
        next.AccessibleName = "Следующий месяц";
        previous.Enabled = next.Enabled = period == MonthPeriod;
        var choose = Combo([MonthPeriod, "Сегодня", "Ближайшие 7 дней", "Ближайшие 30 дней", CustomPeriod], period);
        choose.AccessibleName = "Период графика";
        choose.SelectedIndexChanged += (_, _) =>
        {
            var selected = Value(choose);
            if (selected != CustomPeriod || EditRange()) period = selected;
            ShowMain();
        };
        var state = Combo(new[] { "Все статусы" }.Concat(Ref.Statuses), scheduleStatus);
        state.Width = 138;
        state.SelectedIndexChanged += (_, _) => { scheduleStatus = Value(state); ShowMain(); };
        filters.Controls.AddRange([previous, range, next, Button("Сегодня", () => { period = "Сегодня"; ShowMain(); }),
            Button(calendarView ? "Список" : "Календарь", () => { calendarView = !calendarView; ShowMain(); }), choose, state]);
        if (period == CustomPeriod)
            filters.Controls.Add(Button("Изменить даты", () => { if (EditRange()) ShowMain(); }));
        var jobs = service.Jobs
            .Where(j => j.Start.Date <= last && j.End.Date >= first && (scheduleStatus == "Все статусы" || j.Status == scheduleStatus))
            .OrderBy(j => j.Start).ThenBy(j => j.End).ThenBy(j => j.Id).ToList();
        if (jobs.Count == 0)
        {
            Display(Label("В выбранном периоде нет работ.", 12));
            return;
        }

        if (calendarView) ShowCalendar(first, last, jobs);
        else ShowJobs(jobs);
    }

    bool EditRange()
    {
        using var form = new Editor("Произвольный период");
        var start = form.Day("С", firstCustom);
        var end = form.Day("По", lastCustom);
        form.Apply("Применить", () =>
        {
            Workflow.Need(start.Value.Date <= end.Value.Date, "Дата окончания должна быть не раньше начала.");
            firstCustom = start.Value.Date;
            lastCustom = end.Value.Date;
        });
        return form.Run(this);
    }

    void ShowCalendar(DateTime first, DateTime last, List<Job> jobs)
    {
        if ((last - first).Days > 62)
        {
            var agenda = new ListView { View = View.Details, FullRowSelect = true, Dock = DockStyle.Fill };
            agenda.Columns.Add("Работа", 105);
            agenda.Columns.Add("Оборудование", 265);
            agenda.Columns.Add("Плановые даты", 205);
            agenda.Columns.Add("Статус", 145);
            foreach (var group in jobs.GroupBy(j => j.Start < first ? first : j.Start.Date))
            {
                var heading = new ListViewGroup(group.Key.ToString("dd.MM.yyyy"));
                agenda.Groups.Add(heading);
                foreach (var job in group)
                {
                    var item = new ListViewItem([job.Number, Equipment(job.MachineId).Name, $"{job.Start:dd.MM.yyyy} — {job.End:dd.MM.yyyy}", job.Status], heading);
                    item.Tag = job;
                    agenda.Items.Add(item);
                }
            }
            agenda.ItemActivate += (_, _) => { if (agenda.SelectedItems.Count > 0) Guard(() => JobCard((Job)agenda.SelectedItems[0].Tag!)); };
            Display(agenda, $"Работ: {jobs.Count}");
            return;
        }

        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        var days = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 7, BackColor = Paper };
        for (int i = 0; i < 7; i++) days.ColumnStyles.Add(new(SizeType.Percent, 100F / 7));
        string[] labels = ["Пн", "Вт", "Ср", "Чт", "Пт", "Сб", "Вс"];
        for (int i = 0; i < 7; i++) days.Controls.Add(Label(labels[i], 10, true), i, 0);
        int startColumn = ((int)first.DayOfWeek + 6) % 7;
        for (int offset = 0; offset <= (last - first).Days; offset++)
        {
            var day = first.AddDays(offset);
            var active = jobs.Where(j => j.Start.Date <= day && j.End.Date >= day).ToList();
            var card = Button($"{day:dd.MM}\n{(active.Count == 0 ? "—" : $"Работ: {active.Count}")}", () =>
            {
                using var dialog = new Form { Text = day.ToString("dd.MM.yyyy"), StartPosition = FormStartPosition.CenterParent, Width = 900, Height = 410, Font = Font };
                var table = JobTable();
                FillJobs(table, active);
                dialog.Controls.Add(table);
                dialog.ShowDialog(this);
            }, day == DateTime.Today);
            card.Dock = DockStyle.Fill;
            card.MinimumSize = new(0, 62);
            card.Margin = new Padding(3);
            card.Enabled = active.Count > 0;
            days.Controls.Add(card, (offset + startColumn) % 7, 1 + (offset + startColumn) / 7);
        }
        scroll.Controls.Add(days);
        Display(scroll, $"Работ: {jobs.Count}");
    }

    void Notices()
    {
        var grid = Table(["Объект", "Событие", "Срок"]);
        foreach (var job in service.Jobs)
        {
            string? detail = job.Late > 0 ? $"Просрочено на {job.Late} дн."
                : job.Status is Ref.Pending or Ref.Rejected ? job.Status
                : job.Scheduled && job.Start.Date <= DateTime.Today.AddDays(7) ? "Приближается срок" : null;
            if (detail != null) AddRow(grid, job, job.Number + " · " + Equipment(job.MachineId).Name, detail, job.End.ToString("dd.MM.yyyy"));
        }
        foreach (var machine in service.Machines.Where(m => !m.Archived))
        {
            var time = service.NextService(machine);
            if (time.HasValue && time.Value.Date <= DateTime.Today.AddDays(7))
                AddRow(grid, machine, machine.Number + " · " + machine.Name, "Техническое обслуживание", time.Value.ToString("dd.MM.yyyy"));
        }
        OpenRows(grid, item => { if (item is Job job) JobCard(job); else MachineCard((Machine)item); });
        Display(grid, $"Уведомлений: {grid.Rows.Count}");
    }

    void Reports()
    {
        Workflow.Need(service.Chief, "Отчёты доступны главному механику.");
        var type = Combo(Reporting.Titles);
        type.AccessibleName = "Вид отчёта";
        type.Width = 268;
        var first = Date(DateTime.Today.AddMonths(-1));
        var last = Date(DateTime.Today);
        var shop = Combo(new[] { "Все цеха" }.Concat(service.Shops.Select(s => s.Name)));
        shop.Width = 135;
        Report? current = null;
        void Build(bool record)
        {
            current = Reporting.Build(service, type.SelectedIndex, first.Value.Date, last.Value.Date, shop.SelectedIndex == 0 ? "" : Value(shop));
            if (record) service.ReportEvent(current.Title, false);
            var grid = Grid();
            grid.DataBindingComplete += (_, _) =>
            {
                foreach (DataGridViewColumn column in grid.Columns)
                    if (column.ValueType == typeof(DateTime)) column.DefaultCellStyle.Format = "dd.MM.yyyy";
            };
            grid.DataSource = current.Rows;
            Display(grid, $"Строк: {current.Rows.Rows.Count}");
        }
        filters.Controls.AddRange([type, Label("С"), first, Label("По"), last, shop,
            Button("Сформировать отчёт", () => Build(true), true), Button("Экспорт XLSX", () =>
            {
                var report = current ?? throw new InvalidOperationException("Сначала сформируйте отчёт.");
                using var dialog = new SaveFileDialog { Filter = "Книга Excel (*.xlsx)|*.xlsx", FileName = report.Title + ".xlsx", AddExtension = true };
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                Reporting.Export(service, report, dialog.FileName);
                service.ReportEvent(report.Title, true);
                status.Text = "Отчёт сохранён · " + Path.GetFileName(dialog.FileName);
            })]);
        Build(false);
    }

    void Shops()
    {
        var grid = Table(["Код", "Цех", "Описание", "Оборудование", "Статус"]);
        foreach (var shop in service.Shops.OrderBy(s => s.Code))
            AddRow(grid, shop, shop.Code, shop.Name, shop.Description, service.Machines.Count(m => m.ShopId == shop.Id && !m.Archived), shop.Archived ? "Архив" : "Действующий");
        void Edit(Shop shop)
        {
            using var form = new Editor("Карточка цеха");
            if (service.Chief)
            {
                var code = form.Input("Код цеха", shop.Code);
                var name = form.Input("Название цеха", shop.Name);
                var desc = form.Input("Описание", shop.Description);
                var archive = form.Check("Архив", shop.Archived);
                form.Apply("Сохранить цех", () => service.SaveShop(shop with { Code = code.Text.Trim(), Name = name.Text.Trim(), Description = desc.Text.Trim(), Archived = archive.Checked }));
            }
            else form.Info(shop.Code + " · " + shop.Name + "\n" + shop.Description);
            if (form.Run(this)) ShowMain();
        }
        if (service.Chief) filters.Controls.Add(Button("Добавить цех", () => Edit(new Shop()), true));
        filters.Controls.Add(Button("Открыть цех", () => Edit(Chosen<Shop>(grid))));
        OpenRows(grid, row => Edit((Shop)row));
        Display(grid);
    }

    void Audit()
    {
        var grid = Table(["Дата", "Сотрудник", "Объект", "Действие"]);
        foreach (var entry in service.Audit.OrderByDescending(e => e.Id))
            AddRow(grid, entry, entry.Time.ToString("dd.MM.yyyy HH:mm"), PersonName(entry.PersonId), $"{entry.Entity} · {entry.Target}", entry.Action);
        OpenRows(grid, row =>
        {
            var entry = (Entry)row;
            using var dialog = new Editor("Событие журнала");
            dialog.Info($"{entry.Time:dd.MM.yyyy HH:mm} · {PersonName(entry.PersonId)}\n{entry.Action}\n\nДо: {entry.Before}\nПосле: {entry.After}");
            dialog.Run(this);
        });
        Display(grid, $"Событий: {grid.Rows.Count}");
    }

    void Settings()
    {
        var panel = Row();
        panel.FlowDirection = FlowDirection.TopDown;
        panel.WrapContents = false;
        panel.AutoScroll = true;
        panel.Controls.Add(Label(service.User.Name + "  ·  " + service.User.Role, 14, true));
        panel.Controls.Add(Label("База данных\n" + repository!.ConnectionDisplay));
        panel.Controls.Add(Button("Сменить пароль", () =>
        {
            using var form = new Editor("Изменение пароля");
            var old = form.Input("Текущий пароль", secret: true);
            var next = form.Input("Новый пароль", secret: true);
            form.Apply("Сохранить пароль", () => service.Password(old.Text, next.Text));
            form.Run(this);
        }));
        if (service.Chief && !repository.Demo)
            panel.Controls.Add(Button("Добавить механика", () =>
            {
                var shops = service.Shops.Where(s => !s.Archived).ToList();
                Workflow.Need(shops.Count > 0, "Создайте цех в разделе «Цеха».");
                using var form = new Editor("Новый механик");
                var shop = form.Pick("Цех", shops.Select(s => s.Name));
                var name = form.Input("Имя механика");
                var login = form.Input("Логин");
                var password = form.Input("Пароль от 8 символов", secret: true);
                form.Apply("Создать учётную запись", () => service.AddMechanic(login.Text, name.Text, password.Text, shops[shop.SelectedIndex].Id));
                form.Run(this);
            }));
        panel.Controls.Add(Label("О программе", 14, true));
        panel.Controls.Add(Label("РемКонтроль · Курсовая работа Шмелькова\nУчёт ремонта и обслуживания производственного оборудования АО «Авиаагрегат».\nУчебные подразделения, сотрудники и оборудование вымышлены."));
        Display(panel);
    }
}
