using static RemControl.Design;

namespace RemControl;

partial class MainForm
{
    void Overview()
    {
        var items = service.Jobs.ToList();
        var summary = Row();
        summary.Controls.AddRange([
            Metric("Оборудование", service.Machines.Count(m => !m.Archived), "Оборудование"),
            Metric("На согласовании", items.Count(j => j.Status == Ref.Pending), service.Chief ? "Согласование" : "Работы"),
            Metric("Выполняется", items.Count(j => j.Status == Ref.Active), "Работы"),
            Metric("Просрочено", items.Count(j => j.Late > 0), "Уведомления")
        ]);
        filters.Controls.Add(summary);
        var upcoming = items.Where(j => j.Scheduled && j.End.Date >= DateTime.Today).OrderBy(j => j.Start).Take(12);
        ShowJobs(upcoming, "Ближайшие работы");
    }

    Control Metric(string title, int value, string target)
    {
        var b = Button(title + "\n" + value, () => Navigate(target));
        b.Font = new Font("Segoe UI", 13, FontStyle.Bold);
        b.MinimumSize = new(126, 78);
        return b;
    }

    void Machines()
    {
        var search = new TextBox { Width = 165, PlaceholderText = "Номер или название", AccessibleName = "Поиск оборудования", Margin = new(0, 7, 8, 4) };
        var archived = Combo(["Действующие", "Архив", "Все записи"]);
        archived.Width = 118;
        var shop = Combo(new[] { "Все цеха" }.Concat(service.Shops.Select(s => s.Name)));
        var grid = Table(["Инвентарный №", "Оборудование", "Категория", "Модель", "Цех", "Состояние", "Следующее ТО"]);
        grid.Columns[1].FillWeight = 175;
        void Populate()
        {
            grid.Rows.Clear();
            var matches = service.Machines.Where(m =>
                (archived.SelectedIndex == 2 || m.Archived == (archived.SelectedIndex == 1)) &&
                (shop.SelectedIndex == 0 || Value(shop) == ShopName(m.ShopId)) &&
                (m.Number.Contains(search.Text.Trim(), StringComparison.OrdinalIgnoreCase) || m.Name.Contains(search.Text.Trim(), StringComparison.OrdinalIgnoreCase)));
            foreach (var m in matches.OrderBy(m => m.Number))
                AddRow(grid, m, m.Number, m.Name, m.Category, m.Model, ShopName(m.ShopId), m.State, service.NextService(m)?.ToString("dd.MM.yyyy") ?? "—");
        }
        search.TextChanged += (_, _) => Populate();
        shop.SelectedIndexChanged += (_, _) => Populate();
        archived.SelectedIndexChanged += (_, _) => Populate();
        if (!service.Chief)
            filters.Controls.Add(Button("Добавить оборудование", () => EditMachine(new Machine { ShopId = service.User.ShopId!.Value }), true));
        filters.Controls.AddRange([Button("Открыть карточку", () => MachineCard(Chosen<Machine>(grid))), search, shop, archived]);
        OpenRows(grid, item => MachineCard((Machine)item));
        Populate();
        Display(grid);
    }

    void MachineCard(Machine m)
    {
        using var form = new Editor(m.Number + " · " + m.Name);
        form.Info($"{m.Name}\n{m.Number}  ·  {m.Category}\n{ShopName(m.ShopId)}  ·  {m.State}\nМодель: {m.Model}   Заводской №: {m.Serial}\nПроизводитель: {m.Maker}\nСледующее ТО: {service.NextService(m):dd.MM.yyyy}\n{m.Notes}");
        foreach (var job in service.Jobs.Where(j => j.MachineId == m.Id).OrderByDescending(j => j.Start).Take(15))
            form.Info($"{job.Number} · {job.Start:dd.MM.yyyy} · {job.Type} · {job.Status}");
        Action? next = null;
        form.Apply("Редактировать", () => next = () => EditMachine(m));
        if (!service.Chief && !m.Archived)
            form.Apply("Запланировать работы", () => next = () => EditJob(new Job { MachineId = m.Id, PersonId = service.User.Id }), false);
        form.Apply(m.Archived ? "Восстановить" : "В архив", () => next = () =>
        {
            if (MessageBox.Show(this, "Подтвердите изменение архивного статуса.", "Оборудование", MessageBoxButtons.OKCancel) == DialogResult.OK)
            {
                service.SaveMachine(m with { Archived = !m.Archived });
                ShowMain();
            }
        }, false);
        if (form.Run(this)) next?.Invoke();
    }

    static int? OptionalNumber(TextBox field)
    {
        if (field.Text.Trim().Length == 0) return null;
        Workflow.Need(int.TryParse(field.Text, out int value), "Введите целое число в поле «" + field.AccessibleName + "».");
        return value;
    }

    void EditMachine(Machine m)
    {
        using var form = new Editor(m.Id == 0 ? "Новое оборудование" : "Редактирование оборудования");
        var number = form.Input("Инвентарный номер", m.Number);
        var name = form.Input("Наименование", m.Name);
        var category = form.Pick("Категория", Ref.Categories, m.Category);
        var model = form.Input("Модель", m.Model);
        var serial = form.Input("Заводской номер", m.Serial);
        var maker = form.Input("Производитель", m.Maker);
        var year = form.Input("Год выпуска", m.Year?.ToString() ?? "");
        var commissioned = form.Day("Дата ввода", m.Commissioned ?? DateTime.Today);
        commissioned.ShowCheckBox = true;
        commissioned.Checked = m.Commissioned.HasValue;
        var interval = form.Input("Интервал ТО в днях", m.Interval?.ToString() ?? "");
        var condition = form.Pick("Состояние", Ref.States, m.State);
        var notes = form.Input("Описание", m.Notes, multiline: true);
        form.Apply("Сохранить оборудование", () => service.SaveMachine(m with
        {
            Number = number.Text.Trim(), Name = name.Text.Trim(), Category = Value(category),
            Model = model.Text.Trim(), Serial = serial.Text.Trim(), Maker = maker.Text.Trim(),
            Year = OptionalNumber(year), Commissioned = commissioned.Checked ? commissioned.Value.Date : null,
            Interval = OptionalNumber(interval), State = Value(condition), Notes = notes.Text.Trim()
        }));
        if (form.Run(this)) ShowMain();
    }
}
