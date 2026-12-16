namespace Gruz;
using static UI;

class OrdersPanel : Panel
{
    readonly Database db;
    readonly Entry client;
    readonly int[] columns;
    readonly DataGridView table = Grid();
    readonly TextBox search = Search("№, клиент или маршрут", 185);
    readonly ComboBox status = Choice(173);
    readonly DateTimePicker from = Day(), to = Day();
    readonly Label count = Label("", true);
    readonly FlowLayoutPanel actions = Bar();
    readonly TextBox details = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, BackColor = Color.White, BorderStyle = BorderStyle.None };
    readonly Label detailTitle = Label("Карточка заявки", true);
    List<Order> rows = [];
    bool loading;
    Order Selected => table.CurrentRow?.Tag as Order;
    static DateTimePicker Day() => new() { ShowCheckBox = true, Checked = false, Format = DateTimePickerFormat.Short, Width = 139, Margin = new(3, 7, 3, 3) };
    public OrdersPanel(Database db, Entry client)
    {
        this.db = db;
        this.client = client;
        Dock = DockStyle.Fill;
        status.Items.AddRange(["Все статусы", Database.New, Database.Busy, Database.Done, "Незавершённые"]);
        status.SelectedIndex = db.Manager ? 0 : 4;
        var line = Bar(count);
        if (db.Manager && client?.Active != false) line.Controls.Add(Btn("Новая заявка", () => Edit(this, db, client, null), true));
        if (client != null) line.Controls.Add(Btn("В Excel", Export));
        line.Controls.Add(Btn("Обновить", () => RefreshRows()));
        var filters = Bar(Label("Поиск"), search, status, Label("С"), from, Label("По"), to, Btn("Сбросить", Reset));
        int[] widths = [52, 150, 135, 180, 118, 112, 145, 150];
        columns = client != null ? [0, 1, 3, 4, 5, 6, 7] : [0, 1, 2, 3, 5, 6, 7];
        foreach (int i in columns) table.Col(Report.Headers[i], widths[i], i == 3);
        line.Padding = new(8, 6, 8, 3);
        filters.Padding = new(8, 4, 8, 7);
        line.BackColor = filters.BackColor = Color.White;
        actions.Dock = DockStyle.Bottom;
        this.Stack(table, line, filters);
        var card = new Panel { Dock = DockStyle.Bottom, Height = 151, Padding = new(10, 4, 10, 5), BackColor = Color.White };
        card.Stack(details, Bar(detailTitle));
        Controls.Add(card);
        Controls.Add(actions);
        void Change(object sender, EventArgs args) { if (!loading) Try(() => RefreshRows()); }
        search.TextChanged += Change;
        status.SelectedIndexChanged += Change;
        from.ValueChanged += Change;
        to.ValueChanged += Change;
        table.SelectionChanged += (_, _) => { if (!loading && !table.Disposing) ShowDetails(); };
        table.CellDoubleClick += (_, a) => { if (a.RowIndex >= 0 && Selected != null) Try(() => Journal(Selected)); };
    }

    void Reset()
    {
        loading = true;
        search.Clear();
        status.SelectedIndex = db.Manager ? 0 : 4;
        from.Checked = to.Checked = false;
        loading = false;
        RefreshRows();
    }

    public void RefreshRows(long select = 0)
    {
        if (select == 0) select = Selected?.Id ?? 0;
        loading = true;
        try
        {
            rows.Clear();
            table.Rows.Clear();
            count.Text = "Нет данных";
            if (from.Checked && to.Checked && from.Value.Date > to.Value.Date)
            {
                count.Text = "Дата «С» позже даты «По»";
                return;
            }
            rows = Report.Filter(db.Orders(), client?.Id ?? 0, search.Text, status.SelectedIndex, from.Checked ? from.Value : null, to.Checked ? to.Value : null, !db.Manager);
            count.Text = (client != null ? "История" : db.Manager ? "Все заявки" : "Очередь заявок") + "  ·  " + rows.Count;
            foreach (var o in rows)
            {
                var values = Report.Cells(o);
                int i = table.Rows.Add(columns.Select(j => values[j]).ToArray());
                table.Rows[i].Tag = o;
                var statusCell = table.Rows[i].Cells[Array.IndexOf(columns, 5)];
                statusCell.Style.ForeColor = o.Status switch
                {
                    Database.New => Color.FromArgb(133, 79, 10),
                    Database.Busy => Color.FromArgb(28, 79, 145),
                    _ => Color.FromArgb(29, 103, 70)
                };
                statusCell.Style.SelectionForeColor = statusCell.Style.ForeColor;
                for (int j = 0; j < columns.Length; j++) table.Rows[i].Cells[j].ToolTipText = values[columns[j]];
                if (o.Id == select) table.CurrentCell = table[0, i];
            }
            if (table.CurrentCell == null && rows.Count > 0) table.CurrentCell = table[0, 0];
        }
        finally { loading = false; ShowDetails(); }
    }

    void ShowDetails()
    {
        actions.SuspendLayout();
        while (actions.Controls.Count > 0) actions.Controls[0].Dispose();
        var o = Selected;
        detailTitle.Text = o == null ? "Карточка заявки" : $"Заявка № {o.Id}  ·  {o.Status}  ·  {o.Plan:dd.MM.yyyy HH:mm}";
        if (o == null) details.Text = "Заявок нет. Измените условия поиска или сбросьте фильтры.";
        else
        {
            details.Text = $"Клиент: {o.Name}   {o.Contact}   {o.Phone}\r\nЗагрузка: {o.Origin}\r\nДоставка: {o.Destination}\r\nГруз: {o.Cargo}   {(o.Mass == "" ? "" : o.Mass + " кг")}    {o.Note}\r\nНазначение: {o.Pair}\r\nСоздана: {o.Created}    Завершена: {o.Finished}";
            void Button(string text, Action go, bool primary = false) => actions.Controls.Add(Btn(text, go, primary));
            if (db.Manager && o.Editable) Button("Изменить заявку", () => Edit(this, db, client, o));
            if (!db.Manager && o.Status == Database.New)
            {
                Button(o.Editable ? "Назначить" : "Заменить", () => Assign(o), o.Editable);
                if (!o.Editable)
                {
                    Button("Снять назначение", () => Act(o, Gruz.Move.Clear));
                    Button("В работу", () => Act(o, Gruz.Move.Start), true);
                }
            }
            if (!db.Manager && o.Status == Database.Busy)
                Button("Завершить", () => { if (Confirm($"Завершить заявку № {o.Id}? Отменить это действие нельзя.")) Act(o, Gruz.Move.Finish); }, true);
            Button("Журнал", () => Journal(o));
        }
        actions.ResumeLayout(true);
    }

    void Act(Order o, Move move)
    {
        db.Act(o, move);
        RefreshRows(o.Id);
    }

    void Assign(Order o)
    {
        using var e = new Editor(db, $"Назначение по заявке № {o.Id}");
        var driver = e.Pick("driver", "Водитель *", db.Entries(Book.Drivers).Where(x => x.Active), o.Driver);
        var car = e.Pick("car", "Автомобиль *", db.Entries(Book.Cars).Where(x => x.Active), o.Car);
        if (e.Run(this, () => db.Act(o, Gruz.Move.Assign, Editor.Selected(driver), Editor.Selected(car)))) RefreshRows(o.Id);
    }

    public static void Edit(Control owner, Database db, Entry client, Order o)
    {
        using var e = new Editor(db, o == null ? "Новая заявка" : $"Заявка № {o.Id}");
        e.ClientSize = new(615, Math.Min(745, (Screen.FromControl(owner).WorkingArea.Height - 75) * 96 / owner.DeviceDpi));
        var customers = db.Entries(Book.Clients).Where(x => x.Active || x.Id == o?.Client);
        var who = e.Pick("client", "Клиент *", customers, o?.Client ?? client?.Id ?? 0);
        who.Enabled = o == null;
        var cargo = e.Input("cargo", "Описание груза *", o?.Cargo, true);
        var origin = e.Input("origin", "Адрес загрузки *", o?.Origin, true);
        var dest = e.Input("destination", "Адрес доставки *", o?.Destination, true);
        var plan = e.Add("plan", "Плановая дата и время *", new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "dd.MM.yyyy    HH:mm", Value = o?.Plan ?? DateTime.Now.AddHours(1) });
        var mass = e.Input("mass", "Масса, кг", o?.Mass);
        var note = e.Input("note", "Примечание", o?.Note, true);
        var token = new Draft(0, "", "", "", DateTime.Now, "", "");
        long id = 0;
        if (e.Run(owner, () => id = db.Save(token with
        {
            Client = Editor.Selected(who),
            Cargo = cargo.Text,
            Origin = origin.Text,
            Destination = dest.Text,
            Plan = plan.Value,
            Mass = mass.Text,
            Note = note.Text
        }, o)))
        {
            if (owner is OrdersPanel panel)
            {
                if (client != null && client.Id != Editor.Selected(who) && panel.FindForm() is MainForm main) main.SelectClient(Editor.Selected(who));
                else panel.RefreshRows(id);
            }
            else if (owner is MainForm main) main.SelectClient(Editor.Selected(who));
        }
    }

    void Journal(Order o)
    {
        using var dialog = new Form { Text = $"Журнал № {o.Id}   •   " + Caption(db), ClientSize = new(865, 370) };
        Style(dialog);
        var g = Grid();
        g.Col("Дата и время", 175); g.Col("Пользователь", 130); g.Col("Действие", 125); g.Col("Было", 200, true); g.Col("Стало", 200, true);
        foreach (var x in db.Changes(o.Id)) g.Rows.Add(x.Stamp, x.User == "manager" ? "Менеджер" : "Диспетчер", x.Action, x.Previous, x.Current);
        dialog.Controls.Add(g);
        dialog.ShowDialog(this);
    }

    void Export()
    {
        if (rows.Count == 0) throw new Problem("Нет строк для выгрузки.");
        using var dialog = new SaveFileDialog { Filter = "Книга Excel (*.xlsx)|*.xlsx", FileName = "История заявок.xlsx", Title = "Сохранить историю" + (db.Demo ? " · Демо" : "") };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        Report.Export(db, rows, dialog.FileName, columns);
        MessageBox.Show(this, "Сохранено строк: " + rows.Count, Caption(db));
    }
}



