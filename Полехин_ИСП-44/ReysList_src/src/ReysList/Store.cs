using System.Data;
using System.Security.Cryptography;
using MySqlConnector;

namespace ReysList;

internal sealed partial class Store
{
    public static string Root
    {
        get
        {
            string? local = Environment.GetEnvironmentVariable("LOCALAPPDATA");
            if (string.IsNullOrWhiteSpace(local) || !Path.IsPathFullyQualified(local))
                local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(local, "ReysList");
        }
    }
    public bool Demo { get; }
    public const string DefaultConnectionString = "Server=localhost;Port=3306;Database=reyslist;Uid=root;Pwd=;";
    private readonly string connectionString;

    public Store(bool demo, string? connection = null)
    {
        Demo = demo;
        connectionString = string.IsNullOrWhiteSpace(connection)
            ? (Environment.GetEnvironmentVariable("REYSLIST_MYSQL") ?? DefaultConnectionString)
            : connection;
    }

    private MySqlConnection Open()
    {
        var connection = new MySqlConnection(connectionString);
        try { connection.Open(); return connection; }
        catch { connection.Dispose(); throw; }
    }

    public void Initialize(bool reset = false)
    {
        Format.Require(!reset || Demo, "Сброс доступен только в учебном режиме.");
        using var c = Open();
        using var t = c.BeginTransaction();
        long usersCount = Convert.ToInt64(Scalar(c, t, "SELECT count(*) FROM users"));
        if (!reset && usersCount > 0)
        {
            t.Commit();
            return;
        }
        if (reset)
        {
            Exec(c, t, """
                DELETE FROM change_log; DELETE FROM waybills; DELETE FROM trips;
                DELETE FROM users; DELETE FROM drivers; DELETE FROM vehicles;
                ALTER TABLE trips AUTO_INCREMENT = 1;
                ALTER TABLE waybills AUTO_INCREMENT = 1;
                """);
            DemoData.Seed(c, t);
        }
        else if (Demo && usersCount == 0)
        {
            DemoData.Seed(c, t);
        }
        t.Commit();
    }

    private static MySqlCommand Command(MySqlConnection c, MySqlTransaction? t, string sql,
        (string Name, object? Value)[] parameters)
    {
        var command = c.CreateCommand();
        command.Transaction = t;
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return command;
    }

    internal static int Exec(MySqlConnection c, MySqlTransaction? t, string sql,
        params (string, object?)[] parameters)
    {
        using var command = Command(c, t, sql, parameters);
        return command.ExecuteNonQuery();
    }

    internal static object? Scalar(MySqlConnection c, MySqlTransaction? t, string sql,
        params (string, object?)[] parameters)
    {
        using var command = Command(c, t, sql, parameters);
        return command.ExecuteScalar();
    }

    internal static DataTable Query(MySqlConnection c, MySqlTransaction? t, string sql,
        params (string, object?)[] parameters)
    {
        using var command = Command(c, t, sql, parameters);
        using var reader = command.ExecuteReader();
        var result = new DataTable { Locale = System.Globalization.CultureInfo.CurrentCulture };
        for (int i = 0; i < reader.FieldCount; i++) result.Columns.Add(reader.GetName(i), typeof(object));
        while (reader.Read())
        {
            var values = new object[reader.FieldCount];
            reader.GetValues(values);
            result.Rows.Add(values);
        }
        return result;
    }

    private T Write<T>(Func<MySqlConnection, MySqlTransaction, T> action)
    {
        using var c = Open();
        using var t = c.BeginTransaction();
        T result = action(c, t);
        t.Commit();
        return result;
    }

    private const string Accounts = """
        SELECT u.* FROM users u LEFT JOIN drivers d ON d.id=u.driver_id
        WHERE u.is_active=1 AND (u.role='dispatcher' OR d.is_active=1)
        """;

    private static Session ToSession(DataRow row) => new(row.Num("id"), row.Str("display_name"),
        row.IsNull("driver_id") ? null : row.Num("driver_id"));

    private static void Authorize(MySqlConnection c, MySqlTransaction? t, Session s, bool dispatcher = false)
    {
        var rows = Query(c, t, Accounts + " AND u.id=@id", ("@id", s.Id));
        Format.Require(rows.Rows.Count == 1 && ToSession(rows.Rows[0]).DriverId == s.DriverId &&
            (!dispatcher || s.Dispatcher), "Действие недоступно для текущей учётной записи.");
    }

    public bool NeedsDispatcher()
    {
        using var c = Open();
        return !Demo && Convert.ToInt64(Scalar(c, null, "SELECT count(*) FROM users WHERE role='dispatcher'")) == 0;
    }

    public void CreateDispatcher(string name, string login, string password)
    {
        Format.Require(!Demo, "Первичная настройка доступна в рабочем режиме.");
        Write((c, t) =>
        {
            Format.Require(Convert.ToInt64(Scalar(c, t, "SELECT count(*) FROM users WHERE role='dispatcher'")) == 0,
                "Учётная запись диспетчера уже создана.");
            AddAccount(c, t, name, login, password, null);
            return 0;
        });
    }

    private const int Iterations = 600_000;

    private static (string Hash, string Salt) Password(string password)
    {
        Format.Require(password.Length is >= 8 and <= 128, "Пароль должен содержать от 8 до 128 символов.");
        byte[] salt = RandomNumberGenerator.GetBytes(16);
        return (Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, 32)),
            Convert.ToBase64String(salt));
    }

    private static bool Verify(DataRow row, string password)
    {
        if (row.IsNull("password_hash") || password.Length > 128) return false;
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, Convert.FromBase64String(row.Str("password_salt")),
            (int)row.Num("password_iterations"), HashAlgorithmName.SHA256, 32);
        return CryptographicOperations.FixedTimeEquals(hash, Convert.FromBase64String(row.Str("password_hash")));
    }

    private static void AddAccount(MySqlConnection c, MySqlTransaction t, string name, string login, string password, long? driver)
    {
        name = name.Trim();
        login = login.Trim().ToLowerInvariant();
        Format.Require(name.Length is > 0 and <= 150 && login.Length is >= 3 and <= 50 && !login.Any(char.IsWhiteSpace),
            "Введите имя и логин без пробелов длиной от 3 до 50 символов.");
        var key = Password(password);
        Exec(c, t, """
            INSERT INTO users(login,display_name,password_hash,password_salt,password_iterations,role,driver_id,created_at)
            VALUES(@login,@name,@hash,@salt,@iterations,@role,@driver,@now)
            """, ("@login", login), ("@name", name), ("@hash", key.Hash), ("@salt", key.Salt),
            ("@iterations", Iterations), ("@role", driver is null ? "dispatcher" : "driver"), ("@driver", driver), ("@now", Format.Now));
    }

    public Session Login(string login, string password)
    {
        Format.Require(!string.IsNullOrWhiteSpace(login) && password.Length > 0, "Введите логин и пароль.");
        using var c = Open();
        string key = login.Trim().ToLowerInvariant();
        var rows = Query(c, null, Accounts + " AND u.login=@login", ("@login", key));
        if (rows.Rows.Count == 0 && Scalar(c, null, "SELECT id FROM users WHERE login=@login", ("@login", key)) is not null)
            throw new InvalidOperationException("Учётная запись недоступна.");
        Format.Require(rows.Rows.Count == 1 && Verify(rows.Rows[0], password), "Неверный логин или пароль.");
        return ToSession(rows.Rows[0]);
    }

    public List<Choice> DemoDrivers()
    {
        Format.Require(Demo, "Быстрый вход доступен только в учебном режиме.");
        using var c = Open();
        return Choices(Query(c, null, Accounts + " AND u.demo_quick=1 AND u.role='driver' ORDER BY u.id", []), "display_name");
    }

    public Session Quick(long? userId)
    {
        Format.Require(Demo, "Быстрый вход доступен только в учебном режиме.");
        using var c = Open();
        var rows = Query(c, null, Accounts + " AND u.demo_quick=1 AND " +
            (userId.HasValue ? "u.id=@id AND u.role='driver'" : "u.role='dispatcher'"), ("@id", userId));
        Format.Require(rows.Rows.Count == 1, "Учётная запись недоступна.");
        return ToSession(rows.Rows[0]);
    }

    public void ChangePassword(Session s, string oldPassword, string newPassword)
    {
        Write((c, t) =>
        {
            Authorize(c, t, s);
            var row = Query(c, t, "SELECT * FROM users WHERE id=@id", ("@id", s.Id)).Rows[0];
            Format.Require(Verify(row, oldPassword) || (Demo && row.IsNull("password_hash") && row.Num("demo_quick") == 1
                && oldPassword.Length == 0), "Текущий пароль введён неверно.");
            SetPassword(c, t, s.Id, newPassword);
            Log(c, t, s.Id, "users", "Смена пароля", driver: s.DriverId);
            return 0;
        });
    }

    private static void SetPassword(MySqlConnection c, MySqlTransaction t, long id, string password)
    {
        var key = Password(password);
        Exec(c, t, "UPDATE users SET password_hash=@hash,password_salt=@salt,password_iterations=@n WHERE id=@id",
            ("@hash", key.Hash), ("@salt", key.Salt), ("@n", Iterations), ("@id", id));
    }

    internal static void Log(MySqlConnection c, MySqlTransaction t, long user, string entity, string action,
        long? trip = null, long? driver = null, long? vehicle = null, string? old = null, string? current = null, string? reason = null)
    {
        Exec(c, t, """
            INSERT INTO change_log(user_id,entity_type,trip_id,driver_id,vehicle_id,action,description,old_values,new_values,reason,created_at)
            VALUES(@user,@entity,@trip,@driver,@vehicle,@action,@description,@old,@new,@reason,@now)
            """, ("@user", user), ("@entity", entity), ("@trip", trip), ("@driver", driver), ("@vehicle", vehicle),
            ("@action", action), ("@description", trip is long number ? $"{action} · {Format.Trip(number)}" : action),
            ("@old", old), ("@new", current), ("@reason", reason), ("@now", Format.Now));
    }

    private static List<Choice> Choices(DataTable table, string name) =>
        table.Rows.Cast<DataRow>().Select(r => new Choice(r.Num("id"), r.Str(name))).ToList();
}

