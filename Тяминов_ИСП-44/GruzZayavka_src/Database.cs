using MySqlConnector;
using System.Security.Cryptography;

namespace Gruz;

public class Problem(string message, string field = "") : Exception(message)
{
    public string Field => field;
}

public enum Book { Clients, Drivers, Cars }

public record Entry(long Id, string Name, string Detail, string Contact, string Note, bool Active, long Revision)
{
    public override string ToString() => Name + "  ·  " + Detail;
}

public partial class Database
{
    readonly string connStr;
    readonly string dbName;
    public bool Demo { get; }
    public string Login { get; private set; }
    public bool Manager => Login == "manager";
    public string Role => Manager ? "Менеджер" : "Диспетчер";
    public const string New = "Новая", Busy = "В работе", Done = "Выполнена";

    public Database(bool demo) : this(demo, Environment.GetEnvironmentVariable("GRUZ_MYSQL_CONNECTION") ?? "Server=localhost;Port=3306;Uid=root;Pwd=;") { }
    internal Database(bool demo, string baseConnection)
    {
        Demo = demo;
        dbName = demo ? "gruz_zayavka_demo" : "gruz_zayavka";
        var builder = new MySqlConnectionStringBuilder(baseConnection)
        {
            Database = "",
            AllowUserVariables = true,
            CharacterSet = "utf8mb4"
        };
        using (var initConn = new MySqlConnection(builder.ConnectionString))
        {
            initConn.Open();
            using var createDb = initConn.CreateCommand();
            createDb.CommandText = $"CREATE DATABASE IF NOT EXISTS `{dbName}` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;";
            createDb.ExecuteNonQuery();
        }
        builder.Database = dbName;
        connStr = builder.ConnectionString;
        using var c = Open();
        using var tx = c.BeginTransaction();
        var hasTables = Convert.ToInt64(Value(c, "SELECT COUNT(*) FROM information_schema.tables WHERE table_schema=@p0 AND table_name='metadata'", dbName)) > 0;
        if (!hasTables)
        {
            Run(c, Schema);
            Run(c, "INSERT INTO metadata VALUES(@p0)", Demo ? "demo" : "work");
            if (demo) Seed(c);
        }
        var expected = demo ? "demo" : "work";
        var actual = Value(c, "SELECT kind FROM metadata LIMIT 1")?.ToString();
        if (actual == null)
        {
            Run(c, "INSERT INTO metadata VALUES(@p0)", expected);
            if (demo && Convert.ToInt64(Value(c, "SELECT COUNT(*) FROM users")) == 0) Seed(c);
        }
        else if (actual != expected)
        {
            throw new Problem("Неверное назначение базы данных MySQL. Проверьте подключение.");
        }
        tx.Commit();
    }

    sealed class Link(MySqlConnection connection) : IDisposable
    {
        public MySqlTransaction Transaction;
        public MySqlTransaction BeginTransaction() => Transaction = connection.BeginTransaction();
        public MySqlCommand CreateCommand() => connection.CreateCommand();
        public void Dispose() => connection.Dispose();
    }

    Link Open()
    {
        var c = new MySqlConnection(connStr);
        c.Open();
        return new Link(c);
    }

    static MySqlCommand Command(Link c, string sql, params object[] values)
    {
        var cmd = c.CreateCommand();
        cmd.Transaction = c.Transaction;
        cmd.CommandText = sql;
        for (int i = 0; i < values.Length; i++) cmd.Parameters.AddWithValue("@p" + i, values[i] ?? DBNull.Value);
        return cmd;
    }

    static object Value(Link c, string sql, params object[] values)
    {
        using var cmd = Command(c, sql, values);
        return cmd.ExecuteScalar();
    }

    static int Run(Link c, string sql, params object[] values)
    {
        using var cmd = Command(c, sql, values);
        return cmd.ExecuteNonQuery();
    }

    long Write(Func<Link, long> action)
    {
        using var c = Open();
        using var tx = c.BeginTransaction();
        var result = action(c);
        tx.Commit();
        return result;
    }

    const string Schema = """
    CREATE TABLE IF NOT EXISTS metadata(
        kind VARCHAR(16) NOT NULL
    ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
    CREATE TABLE IF NOT EXISTS users(
        login VARCHAR(32) PRIMARY KEY CHECK(login IN ('manager','dispatcher')),
        salt VARBINARY(32),
        hash VARBINARY(64)
    ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
    CREATE TABLE IF NOT EXISTS Clients(
        id BIGINT AUTO_INCREMENT PRIMARY KEY,
        name VARCHAR(200) NOT NULL,
        detail VARCHAR(200) NOT NULL,
        contact VARCHAR(200),
        note TEXT,
        active TINYINT(1) NOT NULL DEFAULT 1,
        rev BIGINT NOT NULL DEFAULT 0
    ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
    CREATE TABLE IF NOT EXISTS Drivers(
        id BIGINT AUTO_INCREMENT PRIMARY KEY,
        name VARCHAR(200) NOT NULL,
        detail VARCHAR(200) NOT NULL,
        contact VARCHAR(200),
        note TEXT,
        active TINYINT(1) NOT NULL DEFAULT 1,
        rev BIGINT NOT NULL DEFAULT 0
    ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
    CREATE TABLE IF NOT EXISTS Cars(
        id BIGINT AUTO_INCREMENT PRIMARY KEY,
        name VARCHAR(32) UNIQUE NOT NULL,
        detail VARCHAR(200) NOT NULL,
        contact VARCHAR(200),
        note TEXT,
        active TINYINT(1) NOT NULL DEFAULT 1,
        rev BIGINT NOT NULL DEFAULT 0
    ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
    CREATE TABLE IF NOT EXISTS orders(
        id BIGINT AUTO_INCREMENT PRIMARY KEY,
        client BIGINT NOT NULL,
        cargo VARCHAR(255) NOT NULL,
        origin VARCHAR(255) NOT NULL,
        destination VARCHAR(255) NOT NULL,
        plan VARCHAR(32) NOT NULL,
        mass DECIMAL(10,2) CHECK(mass>0),
        note TEXT,
        created VARCHAR(32) NOT NULL,
        finished VARCHAR(32),
        driver BIGINT,
        car BIGINT,
        status VARCHAR(20) NOT NULL DEFAULT 'Новая' CHECK(status IN ('Новая','В работе','Выполнена')),
        rev BIGINT NOT NULL DEFAULT 0,
        token VARCHAR(64) UNIQUE NOT NULL,
        CHECK((driver IS NULL)=(car IS NULL)),
        CHECK(status='Новая' OR driver IS NOT NULL),
        CHECK((finished IS NOT NULL)=(status='Выполнена')),
        CONSTRAINT fk_orders_client FOREIGN KEY (client) REFERENCES Clients(id),
        CONSTRAINT fk_orders_driver FOREIGN KEY (driver) REFERENCES Drivers(id),
        CONSTRAINT fk_orders_car FOREIGN KEY (car) REFERENCES Cars(id),
        INDEX queue (status, plan),
        INDEX history (client, plan)
    ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
    CREATE TABLE IF NOT EXISTS events(
        id BIGINT AUTO_INCREMENT PRIMARY KEY,
        request BIGINT,
        stamp VARCHAR(32),
        login VARCHAR(32),
        action VARCHAR(100),
        previous TEXT,
        current TEXT,
        CONSTRAINT fk_events_request FOREIGN KEY (request) REFERENCES orders(id),
        CONSTRAINT fk_events_login FOREIGN KEY (login) REFERENCES users(login),
        INDEX journal (request, id)
    ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
    """;

    public bool NeedsSetup()
    {
        using var c = Open();
        return !Demo && Convert.ToInt64(Value(c, "SELECT count(*) FROM users")) == 0;
    }

    static byte[] Hash(string password, byte[] salt) =>
        Rfc2898DeriveBytes.Pbkdf2(password, salt, 210000, HashAlgorithmName.SHA512, 32);

    public void Setup(string first, string second) => Write(c =>
    {
        if (Demo || Convert.ToInt64(Value(c, "SELECT count(*) FROM users")) != 0) throw new Problem("Настройка недоступна.");
        foreach (var (user, pass) in new[] { ("manager", first), ("dispatcher", second) })
        {
            if (string.IsNullOrWhiteSpace(pass)) throw new Problem("Введите пароль.", user);
            var salt = RandomNumberGenerator.GetBytes(16);
            Run(c, "INSERT INTO users VALUES(@p0,@p1,@p2)", user, salt, Hash(pass, salt));
        }
        return 0;
    });

    public void Enter(string login, string password = null)
    {
        Logout();
        using var c = Open();
        using var cmd = Command(c, "SELECT salt,hash FROM users WHERE login=@p0", login);
        using var r = cmd.ExecuteReader();
        if (!r.Read() || (!Demo && (password == null || !CryptographicOperations.FixedTimeEquals(Hash(password, (byte[])r[0]), (byte[])r[1]))))
            throw new Problem("Проверьте логин и пароль.", "password");
        Login = login;
    }
    public void Logout() => Login = null;
    void Require(bool? manager = null)
    {
        if (Login == null || manager != null && Manager != manager) throw new Problem("Нет прав на операцию.");
    }

    static string Required(string s, string field)
    {
        if (string.IsNullOrWhiteSpace(s)) throw new Problem("Заполните поле.", field);
        return s.Trim();
    }
    static string Table(Book b) => Enum.IsDefined(b) ? b.ToString() : throw new Problem("Неизвестный справочник.");
    public List<Entry> Entries(Book b)
    {
        Require();
        using var c = Open();
        using var cmd = Command(c, $"SELECT * FROM {Table(b)} ORDER BY name");
        using var r = cmd.ExecuteReader();
        List<Entry> items = [];
        while (r.Read()) items.Add(new(r.GetInt64(0), r.GetString(1), r.GetString(2), r[3].ToString(), r[4].ToString(), r.GetBoolean(5), r.GetInt64(6)));
        return items;
    }

    static Problem Stale() => new("Запись изменилась. Обновите список и откройте карточку заново.");
    public long SaveEntry(Book b, Entry e) => Write(c =>
    {
        Require(b == Book.Clients);
        var name = Required(e.Name, "name");
        var detail = Required(e.Detail, "detail");
        if (b == Book.Cars)
        {
            name = string.Concat(name.Where(ch => !char.IsWhiteSpace(ch))).ToUpperInvariant();
            if (Value(c, "SELECT id FROM Cars WHERE name=@p0 AND id<>@p1", name, e.Id) != null)
                throw new Problem("Такой госномер уже есть.", "name");
        }
        if (!e.Active && b != Book.Clients)
        {
            var column = b == Book.Cars ? "car" : "driver";
            var busy = Value(c, $"SELECT id FROM orders WHERE {column}=@p0 AND status<>@p1 LIMIT 1", e.Id, Done);
            if (busy != null && busy != DBNull.Value)
                throw new Problem($"Есть незавершённая заявка № {Convert.ToInt64(busy)}. Сначала снимите назначение или завершите перевозку.", "active");
        }
        var table = Table(b);
        object[] args = [name, detail, e.Contact.Trim(), e.Note.Trim(), e.Active ? 1 : 0, e.Id, e.Revision];
        if (e.Id == 0)
            return Convert.ToInt64(Value(c, $"INSERT INTO {table}(name,detail,contact,note,active) VALUES(@p0,@p1,@p2,@p3,@p4); SELECT LAST_INSERT_ID()", args));
        if (Run(c, $"UPDATE {table} SET name=@p0,detail=@p1,contact=@p2,note=@p3,active=@p4,rev=rev+1 WHERE id=@p5 AND rev=@p6", args) != 1) throw Stale();
        return e.Id;
    });
}
