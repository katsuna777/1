using static RemControl.Design;

namespace RemControl;

partial class MainForm
{
    void Jobs(bool approval = false, bool history = false)
    {
        var items = service.Jobs.Where(j => approval ? j.Status == Ref.Pending : history ? j.Closed : !j.Closed)
            .OrderByDescending(j => j.Id).ToList();
        var search = new TextBox { Width = 170, PlaceholderText = "Номер или оборудование", AccessibleName = "Поиск работы" };
        var state = Combo(new[] { "Все статусы" }.Concat(Ref.Statuses));
        var grid = JobTable(history);
        void Populate() => FillJobs(grid, items.Where(j =>
            (state.SelectedIndex == 0 || j.Status == Value(state)) &&
            (j.Number.Contains(search.Text, StringComparison.OrdinalIgnoreCase) || Equipment(j.MachineId).Name.Contains(search.Text, StringComparison.OrdinalIgnoreCase)
             || Equipment(j.MachineId).Number.Contains(search.Text, StringComparison.OrdinalIgnoreCase))));
        search.TextChanged += (_, _) => Populate();
        state.SelectedIndexChanged += (_, _) => Populate();
        if (!service.Chief && !history)
            filters.Controls.Add(Button("Запланировать работы", () => EditJob(new Job { PersonId = service.User.Id }), true));
        if (approval)
        {
            filters.Controls.Add(Button("Утвердить выбранные", () =>
            {
                var ids = grid.SelectedRows.Cast<DataGridViewRow>().Select(r => ((Job)r.Tag!).Id).ToArray();
                service.Approve(ids);
                ShowMain();
            }, true));
            filters.Controls.Add(Button("Запросы на изменение", Requests));
        }
        filters.Controls.AddRange([Button("Открыть работу", () => JobCard(Chosen<Job>(grid))), search, state]);
        Populate();
        Display(grid);
    }

    DataGridView JobTable(bool history = false)
    {
        var headers = history
            ? new[] { "Номер", "Оборудование", "Вид", "Начало", "Окончание", "Статус", "Приоритет", "Результат" }
            : ["Номер", "Оборудование", "Вид", "Начало", "Окончание", "Статус", "Приоритет"];
        var grid = Table(headers);
        grid.Columns[0].MinimumWidth = 99;
        grid.Columns[1].FillWeight = 170;
        grid.Columns[2].FillWeight = 130;
        for (int i = 3; i <= 4; i++)
        {
            var c = grid.Columns[i];
            c.MinimumWidth = 108;
            c.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            c.Width = 108;
            c.DefaultCellStyle.Format = "dd.MM.yyyy";
            c.ValueType = typeof(DateTime);
        }
        grid.Columns[6].MinimumWidth = 90;
        OpenRows(grid, item => JobCard((Job)item));
        return grid;
    }

    void FillJobs(DataGridView grid, IEnumerable<Job> items)
    {
        grid.Rows.Clear();
        foreach (var job in items)
        {
            var machine = Equipment(job.MachineId);
            object?[] values = [job.Number, machine.Name, job.Type, job.Start, job.End, job.Status, job.Priority];
            if (grid.Columns.Count == 8) values = [.. values, job.Result];
            AddRow(grid, job, values);
            grid.Rows[^1].Cells[1].ToolTipText = $"{machine.Name} · {machine.Number} · {ShopName(machine.ShopId)}";
            if (job.Late > 0) grid.Rows[^1].Cells[5].Style.ForeColor = Color.Firebrick;
        }
    }

    void ShowJobs(IEnumerable<Job> jobs, string label = "")
    {
        var grid = JobTable();
        FillJobs(grid, jobs);
        Display(grid, label == "" ? $"Работ: {grid.Rows.Count}" : label);
    }

    void EditJob(Job job)
    {
        var equipment = service.Machines.Where(m => !m.Archived).OrderBy(m => m.Number).ToList();
        Workflow.Need(equipment.Count > 0, "Сначала добавьте оборудование.");
        var people = service.People.Where(p => p.Enabled && p.ShopId == service.User.ShopId).ToList();
        using var form = new Editor(job.Id == 0 ? "Планирование работ" : "Редактирование работы");
        string Caption(Machine m) => $"{m.Number} · {m.Name}";
        var machine = form.Pick("Оборудование", equipment.Select(Caption), equipment.Where(m => m.Id == job.MachineId).Select(Caption).FirstOrDefault());
        var type = form.Pick("Вид работы", Ref.Types, job.Type);
        var start = form.Day("Начало", job.Start);
        var end = form.Day("Окончание", job.End);
        var owner = form.Pick("Ответственный", people.Select(p => $"{p.Name} · {p.Login}"));
        owner.SelectedIndex = Math.Max(0, people.FindIndex(p => p.Id == job.PersonId));
        var priority = form.Pick("Приоритет", Ref.Priorities, job.Priority);
        var reason = form.Input("Причина", job.Reason);
        var plan = form.Input("План работ", job.Plan, multiline: true);
        var stop = form.Check("Требуется остановка оборудования", job.Stop);
        void Save(bool submitted) => service.Plan(job with
        {
            MachineId = equipment[machine.SelectedIndex].Id, PersonId = people[owner.SelectedIndex].Id,
            Type = Value(type), Start = start.Value.Date, End = end.Value.Date, Priority = Value(priority),
            Reason = reason.Text.Trim(), Plan = plan.Text.Trim(), Stop = stop.Checked
        }, submitted);
        form.Apply("Отправить на согласование", () => Save(true));
        form.Apply("Сохранить черновик", () => Save(false), false);
        if (form.Run(this)) ShowMain();
    }

    void JobCard(Job job)
    {
        var m = Equipment(job.MachineId);
        using var form = new Editor(job.Number + " · " + job.Status);
        form.Info($"{job.Type} · {job.Priority}\n{m.Number} · {m.Name}\n{ShopName(m.ShopId)} · {PersonName(job.PersonId)}\n{job.Start:dd.MM.yyyy} — {job.End:dd.MM.yyyy}\nПричина: {job.Reason}\nПлан: {job.Plan}");
        if (job.Finished.HasValue)
            form.Info($"Завершено {job.Finished:dd.MM.yyyy HH:mm}\n{job.Actual}\n{job.Result}\nРекомендации: {job.Advice}");
        foreach (var entry in service.Trail("Работа", job.Id).OrderByDescending(e => e.Id))
            form.Info($"{entry.Time:dd.MM.yyyy HH:mm}  ·  {entry.Action}");
        Action? next = null;
        void Action(string title, Action run, bool accent = false) => form.Apply(title, () => next = run, accent);
        void Change(string target, string reason = "", string final = "")
        {
            service.Transition(job.Id, target, reason, final);
            ShowMain();
        }
        if (service.Chief)
        {
            if (job.Status == Ref.Pending)
            {
                Action("Утвердить работу", () => { service.Approve([job.Id]); ShowMain(); }, true);
                Action("Отклонить", () => Reason("Отклонить работу", value => Change(Ref.Rejected, value)));
            }
            if (job.Scheduled) Action("Отменить работу", () => Reason("Отменить работу", (value, state) => Change(Ref.Cancel, value, state), job.Status == Ref.Active));
            if (job.Status == Ref.Done) Action("Исправить результат", () => Complete(job));
        }
        else
        {
            if (job.Status is Ref.Draft or Ref.Rejected) Action("Редактировать план", () => EditJob(job), true);
            if (job.Status == Ref.Pending) Action("Отозвать заявку", () => Change(Ref.Draft));
            if (job.Status == Ref.Draft) Action("Отменить черновик", () => Reason("Отменить черновик", value => Change(Ref.Cancel, value)));
            if (job.Status == Ref.Approved)
            {
                if (job.PersonId == service.User.Id)
                    Action("Начать работы", () =>
                    {
                        if (job.Start.Date > DateTime.Today) Reason("Досрочное начало", value => Change(Ref.Active, value));
                        else Change(Ref.Active);
                    }, true);
                Action("Запросить перенос", () => RequestChange(job, "Перенос"));
                Action("Запросить отмену", () => RequestChange(job, "Отмена"));
            }
            if (job.Status == Ref.Active && job.PersonId == service.User.Id) Action("Завершить работы", () => Complete(job), true);
            if (job.Status == Ref.Done && job.Repeat && !m.Archived)
                Action("Повторная работа", () => EditJob(new Job { MachineId = m.Id, PersonId = service.User.Id, ParentId = job.Id, Reason = job.Problems, Plan = job.Advice }));
        }
        if (form.Run(this)) next?.Invoke();
    }

    void Reason(string title, Action<string> save) => Reason(title, (value, _) => save(value), false);

    void Reason(string title, Action<string, string> save, bool final)
    {
        using var form = new Editor(title);
        var reason = form.Input("Причина", multiline: true);
        var state = final ? form.Pick("Фактическое состояние", Ref.States.Where(s => s != Ref.States[2])) : null;
        form.Apply("Подтвердить", () => save(reason.Text.Trim(), state == null ? "" : Value(state)));
        form.Run(this);
    }

    void Complete(Job job)
    {
        using var form = new Editor("Результат работ");
        var actual = form.Input("Выполненные работы", job.Actual, multiline: true);
        var result = form.Pick("Результат", Ref.Outcomes, job.Result);
        var problems = form.Input("Оставшиеся неисправности", job.Problems);
        var advice = form.Input("Рекомендации", job.Advice);
        var usable = form.Check("Эксплуатация допустима при частичном результате", job.FinalState == Ref.States[1]);
        var parts = form.Input("Заменённые детали", job.Parts);
        var materials = form.Input("Материалы", job.Materials);
        var downtime = form.Input("Простой в часах", job.Downtime.ToString());
        var repeat = form.Check("Нужна повторная работа", job.Repeat);
        var correction = service.Chief ? form.Input("Причина исправления") : null;
        form.Apply("Сохранить результат", () =>
        {
            Workflow.Need(decimal.TryParse(downtime.Text, out decimal hours), "Введите длительность простоя числом.");
            service.Finish(job with
            {
                Finished = job.Finished ?? DateTime.Now, Actual = actual.Text.Trim(), Result = Value(result), Problems = problems.Text,
                Advice = advice.Text, Parts = parts.Text, Materials = materials.Text, Downtime = hours, Repeat = repeat.Checked
            }, usable.Checked, correction?.Text ?? "");
        });
        if (form.Run(this)) ShowMain();
    }

    void RequestChange(Job job, string kind)
    {
        using var form = new Editor(kind + " · " + job.Number);
        var reason = form.Input("Причина");
        var first = kind == "Перенос" ? form.Day("Новое начало", job.Start) : null;
        var last = kind == "Перенос" ? form.Day("Новое окончание", job.End) : null;
        form.Apply("Отправить запрос", () => service.Ask(job.Id, kind, first?.Value.Date ?? job.Start, last?.Value.Date ?? job.End, reason.Text));
        if (form.Run(this)) ShowMain();
    }

    void Requests()
    {
        var pending = service.Requests.Where(r => r.Decision == Ref.Pending).ToList();
        Workflow.Need(pending.Count > 0, "Ожидающих запросов нет.");
        using var form = new Editor("Запросы на изменение");
        var item = form.Pick("Запрос", pending.Select(r => $"РМ-{r.JobId:D6} · {r.Kind} · {r.Start:dd.MM.yyyy}–{r.End:dd.MM.yyyy} · {r.Reason}"));
        var why = form.Input("Обоснование решения");
        form.Apply("Принять запрос", () => service.Decide(pending[item.SelectedIndex].Id, true, why.Text));
        form.Apply("Отклонить запрос", () => service.Decide(pending[item.SelectedIndex].Id, false, why.Text), false);
        if (form.Run(this)) ShowMain();
    }
}
