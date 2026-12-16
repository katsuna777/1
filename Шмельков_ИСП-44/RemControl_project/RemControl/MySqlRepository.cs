using System.Globalization;
using MySqlConnector;

namespace RemControl;

public interface IRepository
{
    bool Demo { get; }
    State Load();
    void Save(State state, int expected);
}

public sealed class MySqlRepository : IRepository
{
    public const string DefaultConnectionString = "Server=localhost;Port=3306;Database=remcontrol;Uid=root;Pwd=;";

    readonly string connection;
    public bool Demo { get; }
    public string ConnectionDisplay { get; }

    public MySqlRepository(string? connectionString, bool demo)
    {
        Demo = demo;
        connection = string.IsNullOrWhiteSpace(connectionString) ? DefaultConnectionString : connectionString;
        var builder = new MySqlConnectionStringBuilder(connection);
        ConnectionDisplay = $"MySQL Server ({builder.Server}:{builder.Port} / {builder.Database})";

        using var db = Open();
        using var tx = db.BeginTransaction();
        if (Demo && Version(db, tx) == 0)
            Persist(db, tx, Samples.Create(), new State());
        tx.Commit();
    }

    MySqlConnection Open()
    {
        var db = new MySqlConnection(connection);
        try { db.Open(); return db; }
        catch { db.Dispose(); throw; }
    }

    public State Load()
    {
        using var db = Open();
        using var tx = db.BeginTransaction();
        var state = ReadState(db, tx);
        tx.Commit();
        return state;
    }

    public bool NeedsSetup() => !Demo && Load().People.Count == 0;

    public void InitializeWork(string login, string name, string password)
    {
        Workflow.Need(!Demo && login.Trim().Length > 0 && name.Trim().Length > 0 && password.Length >= 8,
            "Укажите имя, логин и пароль от 8 символов.");
        using var db = Open();
        using var tx = db.BeginTransaction();
        var state = ReadState(db, tx);
        Workflow.Need(state.People.Count == 0, "Рабочий профиль уже настроен.");
        var initial = new State { Shops = state.Shops };
        initial.People.Add(new Person { Id = 1, Login = login.Trim(), Name = name.Trim(), Role = Ref.Chief, Hash = Ref.Hash(password) });
        Persist(db, tx, initial, state);
        tx.Commit();
    }

    public void Save(State state, int expected)
    {
        using var db = Open();
        using var tx = db.BeginTransaction();
        var original = ReadState(db, tx);
        Workflow.Need(original.Version == expected, "Данные уже изменены в другом окне. Обновите список и повторите действие.");
        Persist(db, tx, state, original);
        tx.Commit();
        state.Version = expected + 1;
    }

    static MySqlCommand Command(MySqlConnection db, MySqlTransaction tx, string text)
    {
        var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = text;
        return cmd;
    }

    static int Version(MySqlConnection db, MySqlTransaction tx)
    {
        using var cmd = Command(db, tx, "SELECT Version FROM revision WHERE Id=1");
        return Convert.ToInt32(cmd.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    static State ReadState(MySqlConnection db, MySqlTransaction tx) => new()
    {
        Version = Version(db, tx),
        Shops = ReadShop(db, tx),
        People = ReadPerson(db, tx),
        Machines = ReadMachine(db, tx),
        Jobs = ReadJob(db, tx),
        Requests = ReadRequest(db, tx),
        Log = ReadEntry(db, tx)
    };

    static void Persist(MySqlConnection db, MySqlTransaction tx, State state, State original)
    {
        WriteShop(db, tx, Changed(state.Shops, original.Shops));
        WritePerson(db, tx, Changed(state.People, original.People));
        WriteMachine(db, tx, Changed(state.Machines, original.Machines));
        WriteJob(db, tx, Changed(state.Jobs, original.Jobs));
        WriteRequest(db, tx, Changed(state.Requests, original.Requests));
        WriteEntry(db, tx, Changed(state.Log, original.Log));
        using var advance = Command(db, tx, "UPDATE revision SET Version=Version+1 WHERE Id=1");
        advance.ExecuteNonQuery();
    }

    static IEnumerable<T> Changed<T>(IEnumerable<T> rows, IEnumerable<T> original) where T : Row
    {
        var old = original.ToDictionary(row => row.Id);
        return rows.Where(row => !old.TryGetValue(row.Id, out var previous) || !Equals(row, previous))
            .OrderBy(row => row.Id);
    }

    static List<T> Read<T>(MySqlConnection db, MySqlTransaction tx, string select, Func<MySqlDataReader, T> read)
    {
        using var cmd = Command(db, tx, select);
        using var reader = cmd.ExecuteReader();
        var rows = new List<T>();
        while (reader.Read()) rows.Add(read(reader));
        return rows;
    }

    static void Write(MySqlConnection db, MySqlTransaction tx, string table, string fields, IEnumerable<object?[]> rows)
    {
        var columns = fields.Split(", ");
        var parameters = columns.Select((_, index) => "@value" + index).ToArray();
        var updates = string.Join(", ", columns.Skip(1).Select(name => $"{name}=VALUES({name})"));
        using var cmd = Command(db, tx,
            $"INSERT INTO {table} ({fields}) VALUES ({string.Join(", ", parameters)}) ON DUPLICATE KEY UPDATE {updates}");
        foreach (var name in parameters) cmd.Parameters.Add(new MySqlParameter(name, DBNull.Value));
        foreach (var row in rows)
        {
            for (int i = 0; i < row.Length; i++) cmd.Parameters[i].Value = row[i] ?? DBNull.Value;
            cmd.ExecuteNonQuery();
        }
    }

    static List<Shop> ReadShop(MySqlConnection db, MySqlTransaction tx) =>
        Read(db, tx, "SELECT `Id`, `Code`, `Name`, `Description`, `Archived` FROM shops ORDER BY Id", reader => new Shop
        {
            Id = reader.GetInt32(0), Code = reader.GetString(1), Name = reader.GetString(2),
            Description = reader.GetString(3), Archived = reader.GetBoolean(4),
        });

    static void WriteShop(MySqlConnection db, MySqlTransaction tx, IEnumerable<Shop> rows) =>
        Write(db, tx, "shops", "`Id`, `Code`, `Name`, `Description`, `Archived`",
            rows.Select(row => new object?[]
            {
                row.Id, row.Code, row.Name,
                row.Description, row.Archived,
            }));

    static List<Person> ReadPerson(MySqlConnection db, MySqlTransaction tx) =>
        Read(db, tx, "SELECT `Id`, `Login`, `Name`, `Role`, `ShopId`, `Hash`, `Enabled` FROM people ORDER BY Id", reader => new Person
        {
            Id = reader.GetInt32(0), Login = reader.GetString(1), Name = reader.GetString(2),
            Role = reader.GetString(3), ShopId = reader.IsDBNull(4) ? null : reader.GetInt32(4), Hash = reader.GetString(5),
            Enabled = reader.GetBoolean(6),
        });

    static void WritePerson(MySqlConnection db, MySqlTransaction tx, IEnumerable<Person> rows) =>
        Write(db, tx, "people", "`Id`, `Login`, `Name`, `Role`, `ShopId`, `Hash`, `Enabled`",
            rows.Select(row => new object?[]
            {
                row.Id, row.Login, row.Name,
                row.Role, row.ShopId, row.Hash,
                row.Enabled,
            }));

    static List<Machine> ReadMachine(MySqlConnection db, MySqlTransaction tx) =>
        Read(db, tx, "SELECT `Id`, `Number`, `Name`, `Category`, `ShopId`, `Model`, `Serial`, `Maker`, `Year`, `Commissioned`, `Interval`, `State`, `Notes`, `Archived` FROM machines ORDER BY Id", reader => new Machine
        {
            Id = reader.GetInt32(0), Number = reader.GetString(1), Name = reader.GetString(2),
            Category = reader.GetString(3), ShopId = reader.GetInt32(4), Model = reader.GetString(5),
            Serial = reader.GetString(6), Maker = reader.GetString(7), Year = reader.IsDBNull(8) ? null : reader.GetInt32(8),
            Commissioned = reader.IsDBNull(9) ? null : reader.GetDateTime(9), Interval = reader.IsDBNull(10) ? null : reader.GetInt32(10), State = reader.GetString(11),
            Notes = reader.GetString(12), Archived = reader.GetBoolean(13),
        });

    static void WriteMachine(MySqlConnection db, MySqlTransaction tx, IEnumerable<Machine> rows) =>
        Write(db, tx, "machines", "`Id`, `Number`, `Name`, `Category`, `ShopId`, `Model`, `Serial`, `Maker`, `Year`, `Commissioned`, `Interval`, `State`, `Notes`, `Archived`",
            rows.Select(row => new object?[]
            {
                row.Id, row.Number, row.Name,
                row.Category, row.ShopId, row.Model,
                row.Serial, row.Maker, row.Year,
                row.Commissioned, row.Interval, row.State,
                row.Notes, row.Archived,
            }));

    static List<Job> ReadJob(MySqlConnection db, MySqlTransaction tx) =>
        Read(db, tx, "SELECT `Id`, `ShopId`, `MachineId`, `PersonId`, `Type`, `Status`, `Start`, `End`, `Reason`, `Plan`, `Priority`, `Stop`, `Estimate`, `Notes`, `ParentId`, `Began`, `Finished`, `Actual`, `Result`, `Problems`, `Advice`, `Parts`, `Materials`, `Downtime`, `FinalState`, `Repeat` FROM jobs ORDER BY Id", reader => new Job
        {
            Id = reader.GetInt32(0), ShopId = reader.GetInt32(1), MachineId = reader.GetInt32(2),
            PersonId = reader.GetInt32(3), Type = reader.GetString(4), Status = reader.GetString(5),
            Start = reader.GetDateTime(6), End = reader.GetDateTime(7), Reason = reader.GetString(8),
            Plan = reader.GetString(9), Priority = reader.GetString(10), Stop = reader.GetBoolean(11),
            Estimate = reader.GetString(12), Notes = reader.GetString(13), ParentId = reader.IsDBNull(14) ? null : reader.GetInt32(14),
            Began = reader.IsDBNull(15) ? null : reader.GetDateTime(15), Finished = reader.IsDBNull(16) ? null : reader.GetDateTime(16), Actual = reader.GetString(17),
            Result = reader.GetString(18), Problems = reader.GetString(19), Advice = reader.GetString(20),
            Parts = reader.GetString(21), Materials = reader.GetString(22), Downtime = reader.GetDecimal(23),
            FinalState = reader.IsDBNull(24) ? null : reader.GetString(24), Repeat = reader.GetBoolean(25),
        });

    static void WriteJob(MySqlConnection db, MySqlTransaction tx, IEnumerable<Job> rows) =>
        Write(db, tx, "jobs", "`Id`, `ShopId`, `MachineId`, `PersonId`, `Type`, `Status`, `Start`, `End`, `Reason`, `Plan`, `Priority`, `Stop`, `Estimate`, `Notes`, `ParentId`, `Began`, `Finished`, `Actual`, `Result`, `Problems`, `Advice`, `Parts`, `Materials`, `Downtime`, `FinalState`, `Repeat`",
            rows.Select(row => new object?[]
            {
                row.Id, row.ShopId, row.MachineId,
                row.PersonId, row.Type, row.Status,
                row.Start, row.End, row.Reason,
                row.Plan, row.Priority, row.Stop,
                row.Estimate, row.Notes, row.ParentId,
                row.Began, row.Finished, row.Actual,
                row.Result, row.Problems, row.Advice,
                row.Parts, row.Materials, row.Downtime,
                row.FinalState, row.Repeat,
            }));

    static List<Request> ReadRequest(MySqlConnection db, MySqlTransaction tx) =>
        Read(db, tx, "SELECT `Id`, `JobId`, `PersonId`, `Kind`, `Reason`, `Start`, `End`, `Decision` FROM requests ORDER BY Id", reader => new Request
        {
            Id = reader.GetInt32(0), JobId = reader.GetInt32(1), PersonId = reader.GetInt32(2),
            Kind = reader.GetString(3), Reason = reader.GetString(4), Start = reader.GetDateTime(5),
            End = reader.GetDateTime(6), Decision = reader.GetString(7),
        });

    static void WriteRequest(MySqlConnection db, MySqlTransaction tx, IEnumerable<Request> rows) =>
        Write(db, tx, "requests", "`Id`, `JobId`, `PersonId`, `Kind`, `Reason`, `Start`, `End`, `Decision`",
            rows.Select(row => new object?[]
            {
                row.Id, row.JobId, row.PersonId,
                row.Kind, row.Reason, row.Start,
                row.End, row.Decision,
            }));

    static List<Entry> ReadEntry(MySqlConnection db, MySqlTransaction tx) =>
        Read(db, tx, "SELECT `Id`, `Time`, `PersonId`, `Entity`, `Target`, `Action`, `Before`, `After` FROM audit ORDER BY Id", reader => new Entry
        {
            Id = reader.GetInt32(0), Time = reader.GetDateTime(1), PersonId = reader.GetInt32(2),
            Entity = reader.GetString(3), Target = reader.GetInt32(4), Action = reader.GetString(5),
            Before = reader.GetString(6), After = reader.GetString(7),
        });

    static void WriteEntry(MySqlConnection db, MySqlTransaction tx, IEnumerable<Entry> rows) =>
        Write(db, tx, "audit", "`Id`, `Time`, `PersonId`, `Entity`, `Target`, `Action`, `Before`, `After`",
            rows.Select(row => new object?[]
            {
                row.Id, row.Time, row.PersonId,
                row.Entity, row.Target, row.Action,
                row.Before, row.After,
            }));
}
