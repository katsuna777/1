namespace Gruz;

class LoginForm : Form
{
    readonly TextBox login = new() { Width = 320, PlaceholderText = "Логин" };
    readonly TextBox pass = new() { Width = 320, PlaceholderText = "Пароль", UseSystemPasswordChar = true };
    readonly Label warning = UI.Label("");
    public LoginForm()
    {
        UI.Style(this);
        Text = UI.Caption(null);
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new(446, 505);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        var body = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new(40, 18, 8, 6), FlowDirection = FlowDirection.TopDown, AutoScroll = true, WrapContents = false };
        var heading = UI.Label("ГрузЗаявка", true);
        heading.Font = new("Segoe UI", 21, FontStyle.Bold);
        var enter = UI.Btn("Войти", () => EnterApp(false), true);
        AcceptButton = enter;
        warning.ForeColor = Color.DarkRed;
        body.Controls.AddRange([heading,
            UI.Label("ООО «ГРОМ»    /    Грузоперевозки"),
            UI.Label("Логин", true),
            login,
            UI.Label("Пароль", true),
            pass,
            UI.Bar(enter, UI.Btn("Первичная настройка", Setup)),
            warning,
            UI.Label("Учебная база", true),
            UI.Bar(UI.Btn("Демо: менеджер", () => EnterApp(true, "manager"), false, true), UI.Btn("Демо: диспетчер", () => EnterApp(true, "dispatcher"), false, true))]);
        Controls.Add(body);
    }

    void Setup()
    {
        var db = new Database(false);
        if (!db.NeedsSetup()) throw new Problem("Учётные записи уже созданы.");
        using var e = new Editor(db, "Пароли рабочих пользователей");
        var m = e.Input("manager", "Менеджер · логин manager");
        var d = e.Input("dispatcher", "Диспетчер · логин dispatcher");
        m.UseSystemPasswordChar = d.UseSystemPasswordChar = true;
        if (e.Run(this, () => db.Setup(m.Text, d.Text))) { login.Text = "manager"; pass.Clear(); warning.Text = "Введите заданный пароль."; }
    }

    void EnterApp(bool demo, string name = null)
    {
        var db = new Database(demo);
        if (db.NeedsSetup()) { Setup(); return; }
        UI.Try(() =>
        {
            db.Enter(name ?? login.Text.Trim(), pass.Text);
            warning.Text = "";
            login.Clear();
            pass.Clear();
            Hide();
            try
            {
                using var window = new MainForm(db);
                window.ShowDialog();
            }
            finally
            {
                db.Logout();
                if (!IsDisposed && !Disposing) { Show(); login.Focus(); }
            }
        }, p => warning.Text = p.Message);
    }
}

