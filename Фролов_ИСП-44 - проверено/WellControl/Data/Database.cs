using System.Globalization;
using MySqlConnector;
using WellControl.Models;

namespace WellControl.Data;

public sealed class Database
{
    public const string DefaultConnectionString = "Server=localhost;Port=3306;Database=well_control;Uid=root;Pwd=;";
    private readonly string connectionString;

    public string ConnectionString => connectionString;
    public string ConnectionDisplay
    {
        get
        {
            var b = new MySqlConnectionStringBuilder(connectionString);
            return $"MySQL {b.Server}:{b.Port} / {b.Database}";
        }
    }

    public Database(string? connectionString = null)
    {
        this.connectionString = string.IsNullOrWhiteSpace(connectionString)
            ? DefaultConnectionString
            : connectionString;
    }

    public async Task Initialize()
    {
        await using var db = await Open();
        var check = await db.One("SELECT COUNT(*) AS cnt FROM information_schema.tables WHERE table_schema = DATABASE() AND table_name = 'wells'");
        if (check is null || check.Int("cnt") == 0)
            throw new RuleException("База данных well_control не инициализирована. Выполните скрипт mysql_init.sql на MySQL Server.");
    }

    public async Task<DbWork> Open()
    {
        var connection = new MySqlConnection(connectionString);
        try
        {
            await connection.OpenAsync();
            return new DbWork(connection);
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    public async Task<T> Transaction<T>(Func<DbWork, Task<T>> operation)
    {
        await using var db = await Open();
        await db.Begin();
        var result = await operation(db);
        await db.Commit();
        return result;
    }

    public Task Transaction(Func<DbWork, Task> operation) =>
        Transaction(async db => { await operation(db); return true; });
}

public sealed class DbWork(MySqlConnection connection) : IAsyncDisposable
{
    private MySqlTransaction? transaction;

    public async Task Begin() => transaction = await connection.BeginTransactionAsync();
    public Task Commit() => transaction!.CommitAsync();

    private MySqlCommand Command(string sql, (string Key, object? Value)[] parameters)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var (key, value) in parameters)
            command.Parameters.AddWithValue("@" + key, value is DateTime date
                ? date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : value ?? DBNull.Value);
        return command;
    }

    public async Task<List<Row>> Query(string sql, params (string, object?)[] parameters)
    {
        using var command = Command(sql, parameters);
        await using var reader = await command.ExecuteReaderAsync();
        var result = new List<Row>();
        while (await reader.ReadAsync())
        {
            var row = new Row();
            for (var index = 0; index < reader.FieldCount; index++)
            {
                var column = reader.GetName(index);
                row.Add(column, reader.IsDBNull(index) ? null : ConvertField(column, reader.GetValue(index)));
            }
            result.Add(row);
        }
        return result;
    }

    private static object ConvertField(string column, object value)
    {
        if (column is "is_archived" or "is_active" or "maintenance_required" or "overdue")
            return Convert.ToBoolean(value, CultureInfo.InvariantCulture);
        if (column == "depth") return Convert.ToDecimal(value, CultureInfo.InvariantCulture);
        if (value is DateTime dt) return dt;
        if (column == "recommended" || column.EndsWith("_date", StringComparison.Ordinal) || column.EndsWith("_at", StringComparison.Ordinal))
            return DateTime.Parse(Convert.ToString(value, CultureInfo.InvariantCulture)!, CultureInfo.InvariantCulture);
        return value;
    }

    public async Task<Row?> One(string sql, params (string, object?)[] parameters) => (await Query(sql, parameters)).SingleOrDefault();

    public async Task<int> Execute(string sql, params (string, object?)[] parameters)
    {
        using var command = Command(sql, parameters);
        return await command.ExecuteNonQueryAsync();
    }

    public async Task<int> Insert(string sql, params (string, object?)[] parameters)
    {
        using var command = Command(sql + "; SELECT LAST_INSERT_ID();", parameters);
        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    public async ValueTask DisposeAsync()
    {
        if (transaction is not null) await transaction.DisposeAsync();
        await connection.DisposeAsync();
    }
}

public sealed class Row : Dictionary<string, object?>
{
    public Row() : base(StringComparer.OrdinalIgnoreCase) { }

    public string Text(string key) => Convert.ToString(this.GetValueOrDefault(key)) ?? "";
    public int Int(string key) => Convert.ToInt32(this.GetValueOrDefault(key));
    public int? OptionalId(string key) => this.GetValueOrDefault(key) is { } value ? Convert.ToInt32(value) : null;
    public DateTime? Date(string key) => this.GetValueOrDefault(key) as DateTime?;
    public bool Flag(string key) => Convert.ToBoolean(this.GetValueOrDefault(key));
    public string DateText(string key) => Date(key)?.ToString("dd.MM.yyyy") ?? "—";
}
