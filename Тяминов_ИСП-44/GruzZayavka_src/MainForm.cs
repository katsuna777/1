namespace Gruz;
using static UI;

class MainForm : Form
{
    readonly Database db;
    readonly Panel page = new() { Dock = DockStyle.Fill, Padding = new(10) };
    public MainForm(Database session)
    {
        db = session;
        Style(this);
        Text = Caption(db) + "   /   " + db.Role;
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new(860, 610);
        ClientSize = new(1250, 690);
        WindowState = FormWindowState.Maximized;
        var nav = Bar(Label("ГрузЗаявка", true));
        nav.Padding = new(12, 9, 8, 9);
        nav.BackColor = Navy;
        nav.ForeColor = Color.White;
        List<Button> sections = [];
        void SelectSection(Button selected)
        {
            foreach (var b in sections)
            {
                b.BackColor = b == selected ? Amber : Navy;
                b.ForeColor = b == selected ? Navy : Color.White;
            }
        }
        void Link(string text, Action go)
        {
            Button b = null;
            b = Btn(text, () => { go(); SelectSection(b); }, false, true);
            sections.Add(b);
            nav.Controls.Add(b);
        }
        if (db.Manager) Link("Клиенты", () => DirectoryPage(Book.Clients));
        Link(db.Manager ? "Все заявки" : "Очередь заявок", Queue);
        if (!db.Manager)
        {
            Link("Водители", () => DirectoryPage(Book.Drivers));
            Link("Автомобили", () => DirectoryPage(Book.Cars));
        }
        nav.Controls.Add(Label("    " + db.Role + (db.Demo ? "   ·   Демо" : ""), true));
        Link("Выход", Close);
        this.Stack(page, nav);
        if (db.Manager) DirectoryPage(Book.Clients); else Queue();
        SelectSection(sections[0]);
    }

    void ClearPage()
    {
        while (page.Controls.Count > 0) page.Controls[0].Dispose();
    }
    public void SelectClient(long id) => DirectoryPage(Book.Clients, id);
    void Queue()
    {
        var list = new OrdersPanel(db, null);
        ClearPage();
        page.Controls.Add(list);
        list.RefreshRows();
    }

    static string Digits(string s) => string.Concat(s.Where(char.IsDigit));
    void DirectoryPage(Book b, long selected = 0)
    {
        var entries = db.Entries(b);
        ClearPage();
        bool clients = b == Book.Clients, cars = b == Book.Cars;
        var title = clients ? "Клиенты" : cars ? "Автомобили" : "Водители";
        var area = new Panel { Dock = clients ? DockStyle.Left : DockStyle.Fill, Width = 325, Padding = new(0, 0, 9, 0) };
        var right = new Panel { Dock = DockStyle.Fill, AutoScroll = true, AutoScrollMinSize = new Size(490, 442) };
        if (clients) page.Controls.Add(right);
        page.Controls.Add(area);
        var search = Search(cars ? "Номер или модель" : "Название, ФИО или телефон", 283);
        var grid = Grid();
        grid.Col(cars ? "Госномер" : clients ? "Клиент" : "ФИО", 135, true);
        grid.Col(cars ? "Модель" : "Телефон", 144, !clients);
        var info = Label("");
        Entry Current() => grid.CurrentRow?.Tag as Entry;
        void Edit(Entry item)
        {
            using var e = new Editor(db, item == null ? "Добавление · " + title : "Изменение · " + title);
            var name = e.Input("name", cars ? "Госномер *" : clients ? "Компания или ФИО *" : "ФИО *", item?.Name);
            var detail = e.Input("detail", cars ? "Марка и модель *" : "Телефон *", item?.Detail);
            var contact = clients ? e.Input("contact", "Контактное лицо", item?.Contact) : null;
            var note = clients ? e.Input("note", "Примечание", item?.Note, true) : null;
            var active = e.Add("active", "Доступность", new CheckBox { Text = "Активная запись", Checked = item?.Active ?? true, AutoSize = true });
            long id = 0;
            if (e.Run(this, () => id = db.SaveEntry(b, new(item?.Id ?? 0, name.Text, detail.Text, contact?.Text ?? "", note?.Text ?? "", active.Checked, item?.Revision ?? 0))))
                DirectoryPage(b, id);
        }
        var edit = Btn("Изменить", () => { if (Current() != null) Edit(Current()); });
        var add = Btn("Добавить", () => Edit(null), !clients);
        area.Stack(grid, Bar(Label(title, true), info, Label("·   Поиск ↓")), Bar(search), Bar(add, edit, Btn("Обновить", () => DirectoryPage(b, Current()?.Id ?? 0))));
        void ShowClient()
        {
            var item = Current();
            edit.Enabled = item != null;
            if (!clients) return;
            while (right.Controls.Count > 0) right.Controls[0].Dispose();
            if (item == null)
            {
                right.Controls.Add(Bar(Label("Выберите или добавьте клиента."), Btn("Новая заявка", () => OrdersPanel.Edit(this, db, null, null), true)));
                return;
            }
            var list = new OrdersPanel(db, item);
            var data = new TextBox
            {
                ReadOnly = true,
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                Height = 65,
                Dock = DockStyle.Top,
                BackColor = Color.White,
                BorderStyle = BorderStyle.None,
                Margin = new(0, 0, 0, 6),
                Text = item.Name + (item.Active ? "" : "   ·   Неактивен") + Environment.NewLine + item.Contact + "   " + item.Detail + "   " + item.Note
            };
            right.Stack(list, data);
            list.RefreshRows();
        }
        bool loading = false;
        void Fill()
        {
            loading = true;
            grid.Rows.Clear();
            var q = search.Text.Trim();
            foreach (var item in entries.Where(x => x.Name.Contains(q, StringComparison.OrdinalIgnoreCase) || x.Detail.Contains(q, StringComparison.OrdinalIgnoreCase)
                || (!cars && Digits(q).Length > 0 && Digits(x.Detail).Contains(Digits(q)))))
            {
                int i = grid.Rows.Add((item.Active ? "" : "[Неакт.] ") + item.Name, item.Detail);
                grid.Rows[i].Tag = item;
                if (item.Id == selected) grid.CurrentCell = grid[0, i];
            }
            info.Text = grid.Rows.Count == 0 ? "Нет совпадений" : grid.Rows.Count.ToString();
            if (grid.CurrentCell == null && grid.Rows.Count > 0) grid.CurrentCell = grid[0, 0];
            loading = false;
            ShowClient();
        }
        search.TextChanged += (_, _) => Try(Fill);
        grid.SelectionChanged += (_, _) => { if (!loading && !grid.IsDisposed && !grid.Disposing) Try(ShowClient); };
        grid.CellDoubleClick += (_, a) => { if (a.RowIndex >= 0) Try(() => Edit(Current())); };
        Fill();
    }
}



