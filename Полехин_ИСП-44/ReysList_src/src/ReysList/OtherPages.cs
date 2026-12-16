using System.Data;

namespace ReysList;

internal sealed partial class MainForm
{
    private void DirectoryPage()
    {
        var stack = Page("Справочники");
        var tabs = new TabControl { Dock = DockStyle.Fill };
        foreach (bool driver in new[] { true, false })
        {
            var tab = new TabPage(driver ? "Водители" : "Автомобили");
            var inner = Ui.Stack();
            inner.AutoSize = false;
            inner.Padding = new Padding(6);
            var grid = Ui.Grid();
            var find = Ui.Text(max: 100);
            find.PlaceholderText = "Поиск";
            var active = Ui.Combo(["Все записи", "Активные", "Неактивные"], 140);
            var buttons = Ui.Flow();
            DataRow[] rows = [];

            long Id() => grid.CurrentRow?.DataBoundItem is DataRowView view ? view.Row.Num("id") : 0;
            DataRow? Selected() => rows.FirstOrDefault(r => r.Num("id") == Id());

            void Load()
            {
                long id = Id();
                string phrase = find.Text.Trim();
                rows = store.DirectoryRows(user, driver).Rows.Cast<DataRow>()
                    .Where(r => (active.SelectedIndex == 0 || (r.Num("is_active") != 0) == (active.SelectedIndex == 1)) &&
                        (phrase.Length == 0 || string.Join(" ", driver
                            ? new[] { r.Str("full_name"), r.Str("personnel_number"), r.Str("phone") }
                            : new[] { r.Str("registration_number"), r.Str("inventory_number"), r.Str("brand"), r.Str("model") })
                            .Contains(phrase, StringComparison.CurrentCultureIgnoreCase))).ToArray();
                Ui.Bind(grid, Tables.Directory(rows, driver));
                if (id > 0)
                    foreach (DataGridViewRow item in grid.Rows)
                        if (item.DataBoundItem is DataRowView view && view.Row.Num("id") == id)
                        { grid.CurrentCell = item.Cells[0]; item.Selected = true; break; }
                countStatus.Text = $"   Записей · {rows.Length}";
                UpdateButtons();
            }

            void UpdateButtons()
            {
                Clear(buttons);
                var r = Selected();
                if (r is null)
                {
                    buttons.Controls.Add(Ui.Label(rows.Length == 0 ? "Записи не найдены" : "Выберите запись для изменения", 10, false, Ui.Muted));
                    return;
                }
                long id = r.Num("id");
                bool enabled = r.Num("is_active") == 1;
                buttons.Controls.Add(Ui.Button("История рейсов", () => OpenHistory(driver, id)));
                buttons.Controls.Add(Ui.Button("Редактировать", () => Action(() => { if (EditDirectory(driver, r)) Load(); })));
                buttons.Controls.Add(Ui.Button(enabled ? "Деактивировать" : "Восстановить", () => Action(() =>
                {
                    if (!Ui.Confirm(this, enabled ? "Деактивировать выбранную запись?" : "Восстановить активность выбранной записи?")) return;
                    store.SetActive(user, driver, id, !enabled);
                    Load();
                })));
                if (driver && enabled)
                {
                    bool exists = !r.IsNull("login");
                    buttons.Controls.Add(Ui.Button(exists ? "Сбросить пароль" : "Создать учётную запись", () => Action(() =>
                    {
                        if (AccountEditor(r, exists)) Load();
                    })));
                }
            }

            inner.Add(Ui.Flow(Ui.Button(driver ? "Добавить водителя" : "Добавить автомобиль",
                () => Action(() => { if (EditDirectory(driver, null)) Load(); }), true), find, active,
                Ui.Button("Обновить", () => Action(Load))));
            inner.Add(grid, true);
            inner.Add(buttons);
            grid.CurrentCellChanged += (_, _) => UpdateButtons();
            grid.CellDoubleClick += (_, e) =>
            { if (e.RowIndex >= 0 && Selected() is DataRow row) Action(() => { if (EditDirectory(driver, row)) Load(); }); };
            find.TextChanged += (_, _) => Action(Load);
            active.SelectionChangeCommitted += (_, _) => Action(Load);
            tab.Controls.Add(inner);
            tab.Tag = (Action)Load;
            tabs.TabPages.Add(tab);
        }
        stack.Add(tabs, true);
        tabs.SelectedIndexChanged += (_, _) => Action(() => (tabs.SelectedTab?.Tag as Action)?.Invoke());
        (tabs.SelectedTab?.Tag as Action)?.Invoke();
    }

    private bool EditDirectory(bool driver, DataRow? r)
    {
        TextBox Input(string column, int max = 120) => Ui.Text(r?.Str(column) ?? "", max);
        long id = r?.Num("id") ?? 0;
        if (driver)
        {
            var name = Input("full_name", 150);
            var number = Input("personnel_number", 30);
            var phone = Input("phone", 25);
            var category = Input("license_category", 30);
            var notes = Input("notes", 500);
            var login = Ui.Text(max: 50);
            var secret = Ui.Text(max: 128, password: true);
            var repeat = Ui.Text(max: 128, password: true);
            using var dialog = new Editor(id == 0 ? "Добавление водителя" : "Данные водителя", "Сохранить", () =>
            {
                bool account = id == 0 && (login.Text.Length > 0 || secret.Text.Length > 0 || repeat.Text.Length > 0);
                Format.Require(!account || secret.Text == repeat.Text, "Пароли не совпадают.");
                store.SaveDriver(user, id, name.Text, number.Text, phone.Text, category.Text, notes.Text,
                    account ? login.Text : null, account ? secret.Text : null);
            }, id == 0);
            dialog.Field("ФИО", name);
            dialog.Field("Табельный номер", number);
            dialog.Field("Телефон", phone);
            dialog.Field("Категория прав", category);
            dialog.Field("Примечание", notes);
            if (id == 0)
            {
                dialog.Field("Учётная запись", Ui.Label("Можно создать сейчас или позднее."));
                dialog.Field("Логин", login);
                dialog.Field("Начальный пароль", secret);
                dialog.Field("Повтор пароля", repeat);
            }
            return dialog.ShowDialog(this) == DialogResult.OK;
        }

        var reg = Input("registration_number", 20);
        var inventory = Input("inventory_number", 30);
        var brand = Input("brand", 80);
        var model = Input("model", 80);
        var year = Input("manufacture_year", 4);
        var odo = Ui.Integer(r?.Num("initial_odometer") ?? 0);
        var note = Input("notes", 500);
        using var car = new Editor(id == 0 ? "Добавление автомобиля" : "Данные автомобиля", "Сохранить", () =>
        {
            int parsed = 0;
            Format.Require(year.Text.Length == 0 || int.TryParse(year.Text, out parsed), "Введите год выпуска числом.");
            store.SaveVehicle(user, id, reg.Text, inventory.Text, brand.Text, model.Text,
                year.Text.Length == 0 ? null : parsed, (int)odo.Value, note.Text);
        }, true);
        car.Field("Госномер", reg);
        car.Field("Инвентарный номер", inventory);
        car.Field("Марка", brand);
        car.Field("Модель", model);
        car.Field("Год выпуска", year);
        car.Field("Начальный одометр, км", odo);
        car.Field("Примечание", note);
        return car.ShowDialog(this) == DialogResult.OK;
    }

    private bool AccountEditor(DataRow row, bool exists)
    {
        var id = row.Num("id");
        var login = Ui.Text(row.Str("login"), 50);
        login.ReadOnly = exists;
        var password = Ui.Text(max: 128, password: true);
        var repeat = Ui.Text(max: 128, password: true);
        using var dialog = new Editor(exists ? "Сброс пароля водителя" : "Учётная запись водителя", "Сохранить", () =>
        {
            Format.Require(password.Text == repeat.Text, "Пароли не совпадают.");
            store.DriverAccount(user, id, login.Text, password.Text, exists);
        });
        dialog.Field("Водитель", Ui.Label(row.Str("full_name")));
        dialog.Field("Логин", login);
        dialog.Field("Новый пароль", password);
        dialog.Field("Повтор пароля", repeat);
        return dialog.ShowDialog(this) == DialogResult.OK;
    }

    private void ReportPage()
    {
        var stack = Page("Отчёты");
        var kind = Ui.Combo(Tables.Reports, 210);
        var a = Ui.Date(DateTime.Today.AddDays(-30));
        var b = Ui.Date(DateTime.Today);
        var driver = Resource(true);
        var vehicle = Resource(false);
        var state = Ui.Combo(states, 142);
        var grid = Ui.Grid();
        var totals = Ui.Label("", 11, true);
        var message = Ui.Label("", 10, false, Ui.Muted);
        Button export = Ui.Button("Экспорт в Excel", null);
        DataTable? report = null;
        string filters = "";
        string title = "";
        DateTime generated = default;
        void Build()
        {
            Format.Require(user.Dispatcher, "Отчёты доступны диспетчеру.");
            int index = kind.SelectedIndex;
            var rows = store.Trips(user, a.Value, b.Value, index == 0 ? "plan" : "actual", Ui.Selected(driver), Ui.Selected(vehicle))
                .Rows.Cast<DataRow>().Where(r => index != 0 || state.SelectedIndex == 0 || (state.SelectedIndex == 5
                    ? r.Num("late") != 0 : Format.State(r.Str("status")) == state.Text)).ToArray();
            (report, totals.Text) = Tables.Report(index, rows);
            title = kind.Text;
            generated = DateTime.Now;
            filters = $"{a.Value:dd.MM.yyyy} — {b.Value:dd.MM.yyyy} · {driver.Text} · {vehicle.Text}" +
                (index == 0 ? $" · {state.Text} · По плановому выезду" : " · По фактическому возвращению");
            Ui.Bind(grid, report);
            message.Text = report.Rows.Count == 0 ? $"{filters} · Нет данных за выбранный период" : filters;
            countStatus.Text = $"   Строк · {report.Rows.Count}";
            export.Enabled = true;
        }

        void Pending()
        {
            state.Visible = kind.SelectedIndex == 0;
            export.Enabled = false;
            message.Text = "Параметры изменились. Сформируйте отчёт.";
        }

        export.Click += (_, _) => Action(() =>
        {
            if (report is null) return;
            using var dialog = new SaveFileDialog { Filter = "Книга Excel (*.xlsx)|*.xlsx",
                FileName = $"{title} {DateTime.Today:yyyy-MM-dd}.xlsx", DefaultExt = "xlsx", AddExtension = true };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            Tables.Excel(dialog.FileName, title, filters, totals.Text, report,
                grid.Rows.Cast<DataGridViewRow>().Select(r => ((DataRowView)r.DataBoundItem!).Row), generated);
            MessageBox.Show(this, "Отчёт сохранён.", "РейсЛист");
        });
        stack.Add(Ui.Flow(kind, Ui.Label("С"), a, Ui.Label("по"), b, driver, vehicle, state));
        stack.Add(Ui.Flow(Ui.Button("Сформировать", () => Action(Build), true), export,
            Ui.Button("Сбросить", () => Action(() =>
            {
                kind.SelectedIndex = state.SelectedIndex = 0;
                a.Value = DateTime.Today.AddDays(-30);
                b.Value = DateTime.Today;
                Ui.Select(driver, 0);
                Ui.Select(vehicle, 0);
                Build();
            }))));
        stack.Add(message);
        stack.Add(grid, true);
        stack.Add(totals);
        kind.SelectedIndexChanged += (_, _) => Pending();
        driver.SelectedIndexChanged += (_, _) => Pending();
        vehicle.SelectedIndexChanged += (_, _) => Pending();
        state.SelectedIndexChanged += (_, _) => Pending();
        a.ValueChanged += (_, _) => Pending();
        b.ValueChanged += (_, _) => Pending();
        Build();
    }
}
