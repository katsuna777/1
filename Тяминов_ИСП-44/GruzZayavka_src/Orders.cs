using System.Globalization;
namespace Gruz;

public record Draft(long Client, string Cargo, string Origin, string Destination, DateTime Plan, string Mass, string Note)
{
    public string Token { get; } = Guid.NewGuid().ToString();
}
public record Order(long Id, long Client, string Name, string Phone, string Contact, string Cargo, string Origin, string Destination,
    DateTime Plan, string Mass, string Note, string Created, string Finished, long Driver, long Car, string Person, string Vehicle, string Status, long Rev)
{
    public string Route => Origin + " → " + Destination;
    public string Pair => Driver == 0 ? "—" : Person + " / " + Vehicle;
    public bool Editable => Status == Database.New && Driver == 0;
}
public record Change(string Stamp, string User, string Action, string Previous, string Current);
public enum Move { Assign, Clear, Start, Finish }

public partial class Database
{
    const string SelectOrders = """
        SELECT o.id,client,k.name,k.detail,k.contact,cargo,origin,destination,plan,mass,o.note,created,finished,
        coalesce(driver,0),coalesce(car,0),d.name,a.name||' '||a.detail,status,o.rev
        FROM orders o JOIN Clients k ON k.id=client
        LEFT JOIN Drivers d ON d.id=driver LEFT JOIN Cars a ON a.id=car
        """;
    static List<Order> ReadOrders(Link c, long id = 0)
    {
        using var cmd = Command(c, SelectOrders + " WHERE @p0=0 OR o.id=@p0 ORDER BY o.id DESC", id);
        using var r = cmd.ExecuteReader();
        List<Order> result = [];
        while (r.Read())
        {
            string S(int i) => r[i].ToString();
            long N(int i) => r.GetInt64(i);
            result.Add(new(N(0), N(1), S(2), S(3), S(4), S(5), S(6), S(7), r.GetDateTime(8), S(9), S(10), S(11), S(12),
                N(13), N(14), S(15), S(16), S(17), N(18)));
        }
        return result;
    }
    public List<Order> Orders()
    {
        Require();
        using var c = Open();
        return ReadOrders(c);
    }
    public List<Change> Changes(long id)
    {
        Require();
        using var c = Open();
        using var cmd = Command(c, "SELECT stamp,login,action,previous,current FROM events WHERE request=@p0 ORDER BY id", id);
        using var r = cmd.ExecuteReader();
        List<Change> list = [];
        while (r.Read()) list.Add(new(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4)));
        return list;
    }
    static string Now() => DateTime.Now.ToString("dd.MM.yyyy HH:mm:ss");
    void Log(Link c, long id, string action, string before, string after) =>
        Run(c, "INSERT INTO events(request,stamp,login,action,previous,current) VALUES(@p0,@p1,@p2,@p3,@p4,@p5)", id, Now(), Login, action, before, after);
    static Order Current(Link c, Order old)
    {
        var row = ReadOrders(c, old.Id).SingleOrDefault();
        if (row == null || row.Rev != old.Rev) throw Stale();
        return row;
    }
    static void CheckActive(Link c, Book b, long id, string key)
    {
        if (Value(c, $"SELECT id FROM {Table(b)} WHERE active=1 AND id=@p0", id) == null)
            throw new Problem("Выберите активную запись.", key);
    }

    public long Save(Draft d, Order old = null) => Write(c =>
    {
        Require(true);
        if (old == null) CheckActive(c, Book.Clients, d.Client, "client");
        else
        {
            var row = Current(c, old);
            if (!row.Editable || row.Client != d.Client) throw new Problem("Изменения недоступны.");
        }
        var cargo = Required(d.Cargo, "cargo");
        var origin = Required(d.Origin, "origin");
        var dest = Required(d.Destination, "destination");
        double? kg = null;
        if (!string.IsNullOrWhiteSpace(d.Mass))
        {
            if (!double.TryParse(d.Mass.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double n)
                || !double.IsFinite(n) || n <= 0) throw new Problem("Введите положительную массу, например 12,5.", "mass");
            kg = n;
        }
        object[] args = [cargo, origin, dest, d.Plan.ToString("yyyy-MM-dd HH:mm"), kg, d.Note.Trim(), d.Client, Now(), d.Token, old?.Id];
        if (old != null)
        {
            Run(c, "UPDATE orders SET cargo=@p0,origin=@p1,destination=@p2,plan=@p3,mass=@p4,note=@p5,rev=rev+1 WHERE id=@p9", args);
            return old.Id;
        }
        if (Value(c, "SELECT id FROM orders WHERE token=@p0", d.Token) != null) throw Stale();
        long id = Convert.ToInt64(Value(c, "INSERT INTO orders(cargo,origin,destination,plan,mass,note,client,created,token) VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8); SELECT LAST_INSERT_ID()", args);
        Log(c, id, "Создание", "—", New);
        return id;
    });

    static void Available(Link c, Order o, bool car, long resource, bool start)
    {
        string column = car ? "car" : "driver";
        CheckActive(c, car ? Book.Cars : Book.Drivers, resource, column);
        var sql = $"SELECT id FROM orders WHERE id<>@p0 AND {column}=@p1 AND status=@p2" + (start ? "" : " AND plan=@p3");
        var found = Value(c, sql + " LIMIT 1", o.Id, resource, start ? Busy : New, o.Plan.ToString("yyyy-MM-dd HH:mm"));
        if (found != null && found != DBNull.Value && Convert.ToInt64(found) is long id)
            throw new Problem((car ? "Автомобиль" : "Водитель") + (start ? " уже в работе" : " уже назначен на это время") + $" по заявке № {id}.", column);
    }
    public void Act(Order old, Move move, long driver = 0, long car = 0) => Write(c =>
    {
        Require(false);
        var o = Current(c, old);
        if (o.Status != (move == Move.Finish ? Busy : New)) throw new Problem("Действие недоступно для этого статуса.");
        if (move is Move.Assign or Move.Clear)
        {
            if (move == Move.Assign)
            {
                Available(c, o, false, driver, false);
                Available(c, o, true, car, false);
            }
            else driver = car = 0;
            if (driver == o.Driver && car == o.Car) throw new Problem("Назначение не изменилось.");
            Run(c, "UPDATE orders SET driver=nullif(@p0,0),car=nullif(@p1,0),rev=rev+1 WHERE id=@p2", driver, car, o.Id);
            Log(c, o.Id, move == Move.Clear ? "Снятие" : "Назначение", o.Pair, ReadOrders(c, o.Id).Single().Pair);
        }
        else
        {
            if (move == Move.Start)
            {
                Available(c, o, false, o.Driver, true);
                Available(c, o, true, o.Car, true);
            }
            else if (move != Move.Finish) throw new Problem("Недоступное действие.");
            string status = move == Move.Start ? Busy : Done;
            Run(c, "UPDATE orders SET status=@p0,finished=@p1,rev=rev+1 WHERE id=@p2", status, status == Done ? Now() : null, o.Id);
            Log(c, o.Id, "Статус", o.Status, status);
        }
        return o.Id;
    });

    void Seed(Link c)
    {
        Run(c, """
        INSERT INTO users(login) VALUES('manager'),('dispatcher');
        INSERT INTO Clients VALUES
        (1,'ООО «Маяк»','+7 000 000-00-01','Анна','Въезд через вторые ворота',1,0),
        (2,'ИП Сомов','+7 000 000-00-02','Илья','',1,0),
        (3,'ООО «Исток»','+7 000 000-00-03','','',1,0);
        INSERT INTO Drivers VALUES(1,'Орлов Пётр Олегович','+7 000 000-00-04','','',1,0),
        (2,'Исаев Иван Юрьевич','+7 000 000-00-05','','',1,0);
        INSERT INTO Cars VALUES(1,'А001АА63','ГАЗ Валдай','','',1,0),(2,'В002ВВ63','КАМАЗ 4308','','',1,0);
        """);
        for (int i = 1; i <= 4; i++)
        {
            var plan = DateTime.Today.AddDays(i - 3).AddHours(10);
            Run(c, "INSERT INTO orders(client,cargo,origin,destination,plan,mass,note,created,token) VALUES(@p0,@p1,@p2,@p3,@p4,320,'',@p5,@p6)",
                i == 2 ? 2 : 1, new[] { "", "Ткань", "Мебель", "Картон", "Бумага" }[i], "Самара, ул. Садовая, 10", "Сызрань, ул. Лесная, 2", plan.ToString("yyyy-MM-dd HH:mm"), Now(), Guid.NewGuid().ToString());
            Login = "manager";
            Log(c, i, "Создание", "—", New);
            Login = "dispatcher";
            if (i < 4)
            {
                int n = i == 3 ? 2 : 1;
                Run(c, "UPDATE orders SET driver=@p0,car=@p0 WHERE id=@p1", n, i);
                Log(c, i, "Назначение", "—", ReadOrders(c, i).Single().Pair);
            }
            if (i <= 2)
            {
                Run(c, "UPDATE orders SET status=@p0 WHERE id=@p1", Busy, i);
                Log(c, i, "Статус", New, Busy);
            }
            if (i == 1)
            {
                Run(c, "UPDATE orders SET status=@p0,finished=@p1 WHERE id=1", Done, Now());
                Log(c, i, "Статус", Busy, Done);
            }
        }
        Logout();
    }
}
