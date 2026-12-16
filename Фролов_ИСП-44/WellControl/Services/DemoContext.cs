using System.Text.Json;
using MySqlConnector;
using WellControl.Data;
using WellControl.Models;

namespace WellControl.Services;

public sealed class SessionService
{
    private User? current;
    public User Current => current ?? throw new RuleException("Войдите в систему.");
    internal void Start(User user) => current=user;
    public void End() => current=null;
}

public sealed class DemoContext(Database database)
{
    public const string ProductName = "Контроль скважин";
    public static string DefaultDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WellControl.WinForms","Demo");
    public Database Database { get; }=database;
    public DemoContext() : this(new Database()) { }
    public DemoContext(string connectionString) : this(new Database(connectionString)) { }

    public async Task<Workspace> SignIn(bool manager)
    {
        await Database.Initialize();
        var user=await Database.Transaction(async db =>
        {
            var row=await db.One("""
                SELECT u.id,u.login,u.full_name,u.position,r.code,r.name AS role_name
                FROM users u JOIN roles r ON r.id=u.role_id WHERE r.code=@role AND u.login=@login AND u.is_active
                """,("role",manager ? "manager" : "specialist"),("login",manager ? "demo-manager" : "demo-specialist"))
                ?? throw new RuleException("Учебная учетная запись недоступна.");
            var person=new User(row.Int("id"),row.Text("login"),row.Text("full_name"),row.Text("position"),
                row.Text("code"),row.Text("role_name"));
            await AuditService.Write(db,person,"Вход","user",person.Id,"Вход в демонстрационный режим");
            return person;
        });
        var session=new SessionService();
        session.Start(user);
        return new Workspace(session,new RegistryService(Database,new RegistryRepository(Database),session),
            new ReportService(Database,session),Database.ConnectionDisplay);
    }
}

public sealed record Workspace(SessionService Session,RegistryService Registry,ReportService Reports,string ConnectionInfo);

public static class AuditService
{
    public static Task Write(DbWork db,User user,string action,string type,int? entity,string description,
        int? well=null,object? before=null,object? after=null) =>
        db.Execute("""
            INSERT INTO audit_log(user_id,action,entity_type,entity_id,well_id,description,old_values,new_values)
            VALUES(@user,@action,@type,@id,@well,@text,@before,@after)
            """,("user",user.Id),("action",action),("type",type),("id",entity),("well",well),("text",description),
            ("before",before is null ? null : JsonSerializer.Serialize(before)),
            ("after",after is null ? null : JsonSerializer.Serialize(after)));
}

public static class Errors
{
    public static string Message(Exception error) => error switch
    {
        RuleException => error.Message,
        MySqlException { Number: 1062 or 1451 or 1452 } => "Проверьте уникальные поля и связанные записи.",
        MySqlException { Number: 1042 } => "Не удалось подключиться к MySQL Server.",
        MySqlException => "Ошибка при работе с базой данных MySQL.",
        IOException or UnauthorizedAccessException => "Не удалось открыть или сохранить файл. Проверьте путь и права.",
        _ => "Операция не выполнена. Повторите попытку."
    };
}

