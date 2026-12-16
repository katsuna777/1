namespace ReysList;

internal sealed partial class LoginForm : Form
{
    private readonly ComboBox mode = Ui.Combo(["Демонстрационный режим", "Рабочий режим"], 250);
    private readonly TextBox login = Ui.Text(max: 50);
    private readonly TextBox password = Ui.Text(max: 128, password: true);
    private ComboBox drivers = Ui.Combo([], 270);
    private readonly FlowLayoutPanel driverRow = Ui.Flow();
    private readonly TableLayoutPanel quick = Ui.Stack();
    private Store? active;
    public Store? SelectedStore { get; private set; }
    public Session? SelectedUser { get; private set; }

    public LoginForm() : this(true) { }

    public LoginForm(bool demo)
    {
        Ui.Style(this);
        InitializeComponent();
        mode.AccessibleName = "Режим работы";
        login.AccessibleName = "Логин";
        password.AccessibleName = "Пароль";
        mode.SelectedIndex = demo ? 0 : 1;
        var title = Ui.Flow(new Mark(), Ui.Label("РейсЛист", 21, true));
        layout.Add(title);
        layout.Add(Ui.Label("Учёт рейсов и путевых листов", 12));
        layout.Add(Ui.Label("ООО «Абрис»  ·  Учебный проект", 10, false, Ui.Muted));
        layout.Add(Ui.Flow(Ui.Label("&Режим"), mode));
        layout.Add(Ui.Flow(Ui.Label("&Логин"), login));
        var show = new CheckBox { Text = "Показать пароль", AutoSize = true };
        show.CheckedChanged += (_, _) => password.UseSystemPasswordChar = !show.Checked;
        layout.Add(Ui.Flow(Ui.Label("&Пароль"), password, show));
        var enter = Ui.Button("Войти", () => Ui.Run(this, () =>
        {
            Store store = GetStore();
            if (store.NeedsDispatcher()) { Setup(store); return; }
            EnterSession(store, store.Login(login.Text, password.Text));
        }), true);
        AcceptButton = enter;
        layout.Add(Ui.Flow(enter));
        quick.BackColor = Ui.Pale;
        quick.Padding = new Padding(9);
        quick.Add(Ui.Label("Быстрый вход", 12, true));
        quick.Add(Ui.Flow(Ui.Button("Войти как диспетчер", () => Fast(null))));
        quick.Add(driverRow);
        quick.Add(Ui.Flow(Ui.Button("Восстановить учебные данные", ResetDemo)));
        layout.Add(quick);
        mode.SelectedIndexChanged += (_, _) =>
        {
            active = null;
            login.Clear();
            password.Clear();
            SwitchMode();
        };
        Shown += (_, _) => SwitchMode();
    }

    private Store GetStore()
    {
        if (active is not null) return active;
        var result = new Store(mode.SelectedIndex == 0);
        result.Initialize();
        return active = result;
    }

    private void SwitchMode()
    {
        quick.Visible = mode.SelectedIndex == 0;
        Ui.Run(this, () =>
        {
            Store store = GetStore();
            if (store.Demo)
            {
                drivers.Dispose();
                while (driverRow.Controls.Count > 0) driverRow.Controls[0].Dispose();
                drivers = Ui.Combo(store.DemoDrivers(), 270);
                drivers.AccessibleName = "Учебный водитель";
                var button = Ui.Button("Войти как водитель", () => Fast(Ui.Selected(drivers)));
                button.Enabled = drivers.Items.Count > 0;
                driverRow.Controls.AddRange([drivers, button]);
            }
            else if (store.NeedsDispatcher()) Setup(store);
        });
    }

    private void Setup(Store store)
    {
        var name = Ui.Text(max: 150);
        var account = Ui.Text(max: 50);
        var secret = Ui.Text(max: 128, password: true);
        var repeat = Ui.Text(max: 128, password: true);
        using var editor = new Editor("Первый диспетчер", "Создать учётную запись", () =>
        {
            Format.Require(secret.Text == repeat.Text, "Пароли не совпадают.");
            store.CreateDispatcher(name.Text, account.Text, secret.Text);
        });
        editor.Field("&Имя", name);
        editor.Field("&Логин", account);
        editor.Field("&Пароль", secret);
        editor.Field("П&овтор пароля", repeat);
        if (editor.ShowDialog(this) == DialogResult.OK) { login.Text = account.Text; password.Focus(); }
    }

    private void ResetDemo()
    {
        if (mode.SelectedIndex != 0 || !Ui.Confirm(this,
            "Все изменения демонстрационных данных будут удалены. Рабочие данные не будут затронуты")) return;
        Ui.Run(this, () => { GetStore().Initialize(reset: true); SwitchMode(); });
    }

    private void Fast(long? id) => Ui.Run(this, () =>
    {
        Store store = GetStore();
        EnterSession(store, store.Quick(id));
    });

    private void EnterSession(Store store, Session user)
    {
        SelectedStore = store;
        SelectedUser = user;
        password.Clear();
        DialogResult = DialogResult.OK;
        Close();
    }
}

internal sealed class Mark : UserControl
{
    public Mark() { Size = new Size(41, 41); Margin = new Padding(3, 2, 8, 3); }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var brush = new SolidBrush(Ui.Accent);
        using var pen = new Pen(Color.White, 1.7f);
        e.Graphics.ScaleTransform(Width / 41f, Height / 41f);
        e.Graphics.FillEllipse(brush, 0, 0, 39, 39);
        e.Graphics.DrawLines(pen, (Point[])[new Point(12, 9), new Point(23, 9), new Point(28, 14), new Point(28, 30),
            new Point(11, 30), new Point(11, 9), new Point(12, 9)]);
        e.Graphics.DrawLines(pen, (Point[])[new Point(15, 25), new Point(19, 20), new Point(22, 23), new Point(25, 17)]);
        e.Graphics.DrawEllipse(pen, 13, 24, 3, 3);
    }
}

