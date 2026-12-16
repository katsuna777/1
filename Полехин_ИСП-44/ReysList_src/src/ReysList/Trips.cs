using System.Data;
using MySqlConnector;

namespace ReysList;

internal sealed partial class Store
{
    private const string TripSelect = """
        SELECT r.*, d.full_name, CONCAT(v.brand,' ',v.model) vehicle_name, v.registration_number, v.inventory_number,
         w.id bill_id,w.issued_at,w.driver_name bill_driver,w.vehicle_name bill_vehicle,w.registration_number bill_reg,
         w.inventory_number bill_inventory,w.departure_point bill_from,w.destination_point bill_to,w.route_description bill_route,
         w.planned_departure bill_start,w.planned_return bill_end,
         COALESCE((SELECT odometer_end FROM trips previous WHERE previous.vehicle_id=r.vehicle_id
            AND previous.status='completed' ORDER BY previous.actual_return DESC,previous.id DESC LIMIT 1),v.initial_odometer) suggested_odometer,
         CASE WHEN r.status='in_progress' AND r.planned_return<@now THEN 1 ELSE 0 END late,
         CASE WHEN r.status='planned' AND EXISTS (SELECT 1 FROM trips x WHERE x.id<>r.id
            AND (x.vehicle_id=r.vehicle_id OR x.driver_id=r.driver_id)
            AND x.actual_departure<r.planned_return AND
            ((x.status='completed' AND x.actual_return>r.planned_departure) OR
            (x.status='in_progress' AND r.planned_departure < max(x.planned_return,@now)))) THEN 1 ELSE 0 END blocked
         FROM trips r JOIN drivers d ON d.id=r.driver_id JOIN vehicles v ON v.id=r.vehicle_id
         LEFT JOIN waybills w ON w.trip_id=r.id
         WHERE (@owner IS NULL OR r.driver_id=@owner)
        """;

    public DataTable Trips(Session s, DateTime from, DateTime through, string dateBasis = "plan", long driver = 0, long vehicle = 0)
    {
        Format.Require(from.Date <= through.Date, "Начальная дата должна быть не позже конечной.");
        using var c = Open();
        Authorize(c, null, s);
        string period = dateBasis switch
        {
            "actual" => "r.actual_return >= @from AND r.actual_return < @through",
            "schedule" => "r.planned_departure < @through AND r.planned_return > @from",
            "history" => "(CASE WHEN r.status='completed' THEN r.actual_return ELSE r.planned_departure END) >= @from AND (CASE WHEN r.status='completed' THEN r.actual_return ELSE r.planned_departure END) < @through",
            "issued" => "w.issued_at >= @from AND w.issued_at < @through",
            _ => "r.planned_departure >= @from AND r.planned_departure < @through"
        };
        return Query(c, null, TripSelect + $" AND {period} AND (@driver=0 OR r.driver_id=@driver) " +
            "AND (@vehicle=0 OR r.vehicle_id=@vehicle) ORDER BY r.planned_departure,r.id",
            ("@owner", s.DriverId), ("@now", Format.Now), ("@from", Format.Db(from.Date)),
            ("@through", Format.Db(through.Date.AddDays(1))), ("@driver", driver), ("@vehicle", vehicle));
    }

    public DataTable Current(Session s)
    {
        using var c = Open();
        Authorize(c, null, s);
        return Query(c, null, TripSelect + """
             AND r.status IN ('planned','in_progress')
             ORDER BY CASE WHEN r.status='in_progress' THEN 0 ELSE 1 END,r.planned_departure,r.id
            """, ("@owner", s.DriverId), ("@now", Format.Now));
    }

    public DataRow Trip(Session s, long id)
    {
        using var c = Open();
        return GetTrip(c, null, s, id);
    }

    private static DataRow GetTrip(MySqlConnection c, MySqlTransaction? t, Session s, long id)
    {
        Authorize(c, t, s);
        var rows = Query(c, t, TripSelect + " AND r.id=@id", ("@id", id), ("@owner", s.DriverId), ("@now", Format.Now));
        Format.Require(rows.Rows.Count == 1, "Рейс недоступен.");
        return rows.Rows[0];
    }

    public DataTable TripLog(Session s, long id)
    {
        using var c = Open();
        using var t = c.BeginTransaction(deferred: true);
        GetTrip(c, t, s, id);
        return Query(c, t, """
            SELECT l.created_at,u.display_name,l.action,l.old_values,l.new_values,l.reason
            FROM change_log l JOIN users u ON u.id=l.user_id
            JOIN trips r ON r.id=l.trip_id WHERE r.id=@id AND (@owner IS NULL OR r.driver_id=@owner)
            ORDER BY l.id DESC
            """, ("@id", id), ("@owner", s.DriverId));
    }

    private static void Revision(DataRow row, long expected, params string[] states)
    {
        Format.Require(row.Num("revision") == expected, "Данные рейса изменились. Обновите карточку и повторите действие.");
        Format.Require(states.Contains(row.Str("status")), "Действие недоступно при текущем статусе рейса.");
    }

    private static void Updated(int count) =>
        Format.Require(count == 1, "Данные рейса изменились. Обновите карточку и повторите действие.");

    private static void CheckPlan(MySqlConnection c, MySqlTransaction t, long id, long driver, long vehicle, DateTime start, DateTime end)
    {
        var rows = Query(c, t, """
            SELECT id,driver_id,vehicle_id,planned_departure,planned_return FROM trips
            WHERE id<>@id AND status IN ('planned','in_progress') AND (driver_id=@d OR vehicle_id=@v)
            AND planned_departure<@end AND planned_return>@start ORDER BY planned_departure
            """, ("@id", id), ("@d", driver), ("@v", vehicle), ("@start", Format.Db(start)), ("@end", Format.Db(end)));
        if (rows.Rows.Count == 0) return;
        var r = rows.Rows[0];
        string resource = r.Num("driver_id") == driver
            ? (r.Num("vehicle_id") == vehicle ? "Водитель и автомобиль заняты" : "Водитель занят") : "Автомобиль занят";
        throw new InvalidOperationException($"{resource}. {Format.Trip(r.Num("id"))}, " +
            $"{Format.Show(r["planned_departure"])} – {Format.Show(r["planned_return"])}.");
    }

    public long SavePlan(Session s, long id, long revision, Plan p)
    {
        Format.Require(p.From.Trim().Length > 0 && p.To.Trim().Length > 0, "Укажите оба пункта маршрута.");
        Format.Require(Format.Db(p.End).CompareTo(Format.Db(p.Start)) > 0, "Плановое возвращение должно быть позже выезда.");
        return Write((c, t) =>
        {
            Authorize(c, t, s, true);
            DataRow? old = id == 0 ? null : GetTrip(c, t, s, id);
            if (old is not null) Revision(old, revision, "planned");
            Format.Require(Scalar(c, t, "SELECT id FROM drivers WHERE id=@id AND is_active=1", ("@id", p.Driver)) is not null,
                "Выберите активного водителя.");
            Format.Require(Scalar(c, t, "SELECT id FROM vehicles WHERE id=@id AND is_active=1", ("@id", p.Vehicle)) is not null,
                "Выберите активный автомобиль.");
            CheckPlan(c, t, id, p.Driver, p.Vehicle, p.Start, p.End);
            int count = Exec(c, t, id == 0 ? """
                INSERT INTO trips(driver_id,vehicle_id,created_by,departure_point,destination_point,route_description,trip_purpose,
                 planned_departure,planned_return,status,dispatcher_comment,created_at,updated_at)
                VALUES(@d,@v,@u,@from,@to,@route,@purpose,@start,@end,'planned',@comment,@now,@now)
                """ : """
                UPDATE trips SET driver_id=@d,vehicle_id=@v,departure_point=@from,destination_point=@to,route_description=@route,
                 trip_purpose=@purpose,planned_departure=@start,planned_return=@end,dispatcher_comment=@comment,updated_at=@now,
                 revision=revision+1 WHERE id=@id AND revision=@revision AND status='planned'
                """, ("@d", p.Driver), ("@v", p.Vehicle), ("@u", s.Id), ("@from", p.From.Trim()), ("@to", p.To.Trim()),
                ("@route", p.Route.Trim()), ("@purpose", p.Purpose.Trim()), ("@comment", p.Comment.Trim()),
                ("@start", Format.Db(p.Start)), ("@end", Format.Db(p.End)), ("@now", Format.Now), ("@id", id), ("@revision", revision));
            Updated(count);
            long key = id == 0 ? Convert.ToInt64(Scalar(c, t, "SELECT LAST_INSERT_ID()")) : id;
            DataRow current = GetTrip(c, t, s, key);
            Log(c, t, s.Id, "trips", id == 0 ? "Рейс создан" : "План изменён", trip: key,
                old: old is null ? null : PlanText(old), current: PlanText(current));
            if (old is not null && old.Num("bill_id") > 0)
            {
                UpdateDocument(c, t, key);
                Log(c, t, s.Id, "waybills", "Путевой лист обновлён", trip: key, old: PlanText(old), current: PlanText(current));
            }
            else if (p.Issue) IssueDocument(c, t, key, s.Id, Format.Now);
            return key;
        });
    }

    private static string PlanText(DataRow r) => $"{r.Route()}\n{r.Str("route_description")}\n" +
        $"{r.Str("full_name")} · {r.Str("registration_number")}\n" +
        $"{Format.Show(r["planned_departure"])} – {Format.Show(r["planned_return"])}\n" +
        $"Цель — {r.Str("trip_purpose")}\nКомментарий — {r.Str("dispatcher_comment")}";

    private const string DocumentValues = """
        SELECT d.full_name,CONCAT(v.brand,' ',v.model),v.registration_number,v.inventory_number,r.departure_point,
         r.destination_point,r.route_description,r.planned_departure,r.planned_return
        FROM trips r JOIN drivers d ON d.id=r.driver_id JOIN vehicles v ON v.id=r.vehicle_id WHERE r.id=@id
        """;

    internal static void IssueDocument(MySqlConnection c, MySqlTransaction t, long id, long user, string date)
    {
        Exec(c, t, """
            INSERT INTO waybills(trip_id,issued_by,issued_at,driver_name,vehicle_name,registration_number,inventory_number,
             departure_point,destination_point,route_description,planned_departure,planned_return)
            SELECT @id,@user,@date,p.* FROM (
            """ + " " + DocumentValues + ") p", ("@id", id), ("@user", user), ("@date", date));
        long bill = Convert.ToInt64(Scalar(c, t, "SELECT LAST_INSERT_ID()"));
        Log(c, t, user, "waybills", "Путевой лист оформлен", trip: id, current: Format.Bill(bill));
    }

    private static void UpdateDocument(MySqlConnection c, MySqlTransaction t, long id)
    {
        Exec(c, t, """
            UPDATE waybills SET (driver_name,vehicle_name,registration_number,inventory_number,departure_point,
            destination_point,route_description,planned_departure,planned_return)=(
            """ + " " + DocumentValues + ") WHERE trip_id=@id", ("@id", id));
    }

    public void Issue(Session s, long id, long revision)
    {
        Write((c, t) =>
        {
            Authorize(c, t, s, true);
            var row = GetTrip(c, t, s, id);
            Revision(row, revision, "planned");
            Format.Require(row.Num("bill_id") == 0, "Путевой лист уже оформлен.");
            IssueDocument(c, t, id, s.Id, Format.Now);
            Updated(Exec(c, t, "UPDATE trips SET revision=revision+1,updated_at=@now WHERE id=@id AND revision=@r",
                ("@id", id), ("@r", revision), ("@now", Format.Now)));
            return 0;
        });
    }

    public void Cancel(Session s, long id, long revision, string reason)
    {
        Format.Require(!string.IsNullOrWhiteSpace(reason), "Укажите причину отмены.");
        Write((c, t) =>
        {
            Authorize(c, t, s, true);
            var row = GetTrip(c, t, s, id);
            Revision(row, revision, "planned");
            Updated(Exec(c, t, """
                UPDATE trips SET status='cancelled',cancelled_by=@u,cancelled_at=@now,cancellation_reason=@reason,
                 revision=revision+1,updated_at=@now WHERE id=@id AND revision=@revision AND status='planned'
                """, ("@id", id), ("@revision", revision), ("@u", s.Id), ("@now", Format.Now), ("@reason", reason.Trim())));
            Log(c, t, s.Id, "trips", "Рейс отменён", trip: id, old: "Запланирован", current: "Отменён", reason: reason.Trim());
            return 0;
        });
    }

    public void SaveFact(Session s, long id, long revision, Fact f, string? correction = null)
    {
        bool correcting = correction is not null;
        Format.Require(correcting ? s.Dispatcher && !string.IsNullOrWhiteSpace(correction) : !s.Dispatcher,
            "Действие недоступно. Для корректировки требуется причина.");
        Write((c, t) =>
        {
            var row = GetTrip(c, t, s, id);
            Revision(row, revision, correcting ? ["completed"] : ["planned", "in_progress"]);
            string before = row.Str("status");
            bool finishing = f.End.HasValue;
            Format.Require(row.Num("bill_id") > 0, "Диспетчер должен оформить путевой лист.");
            Format.Require((before == "planned" || finishing) && f.Start <= DateTime.Now && f.OdometerStart >= 0,
                "Проверьте время выезда и показание одометра.");
            if (before == "in_progress")
                Format.Require(Format.Db(f.Start) == row.Str("actual_departure") && f.OdometerStart == row.Num("odometer_start"),
                    "Зарегистрированные данные выезда менять нельзя.");
            if (finishing)
            {
                Format.Require(f.End!.Value <= DateTime.Now &&
                    string.CompareOrdinal(Format.Db(f.End.Value), Format.Db(f.Start)) > 0,
                    "Возвращение должно быть позже выезда и не в будущем.");
                Format.Require(f.OdometerEnd.HasValue && f.OdometerEnd >= f.OdometerStart, "Конечный одометр меньше начального или не заполнен.");
                Format.Require(f.Fuel is >= 0 and <= 1000000 && decimal.Round(f.Fuel.Value, 2) == f.Fuel.Value,
                    "Введите количество заправленного топлива с точностью до сотых, включая 0.");
            }

            long driver = row.Num("driver_id"), vehicle = row.Num("vehicle_id");
            if (before == "planned")
                CheckPlan(c, t, id, driver, vehicle, row.Time("planned_departure"), row.Time("planned_return"));
            CheckFact(c, t, id, driver, vehicle, f);
            string state = finishing ? "completed" : "in_progress";
            Updated(Exec(c, t, """
                UPDATE trips SET status=@next,actual_departure=@start,actual_return=@end,odometer_start=@before,odometer_end=@after,
                 fuel_added_centiliters=@fuel,driver_comment=@comment,completed_at=CASE WHEN @next='completed' THEN COALESCE(completed_at,@now) END,
                 updated_at=@now,revision=revision+1 WHERE id=@id AND revision=@revision AND status=@prior AND (@owner IS NULL OR driver_id=@owner)
                """, ("@next", state), ("@start", Format.Db(f.Start)), ("@end", finishing ? Format.Db(f.End!.Value) : null),
                ("@before", f.OdometerStart), ("@after", f.OdometerEnd), ("@fuel", f.Fuel is decimal fuel ? (long)(fuel * 100) : null),
                ("@comment", f.Comment.Trim()), ("@now", Format.Now), ("@id", id), ("@revision", revision), ("@prior", before), ("@owner", s.DriverId)));
            Log(c, t, s.Id, "trips", correcting ? "Фактические данные исправлены" : finishing ? "Рейс завершён" : "Выезд зарегистрирован",
                trip: id, old: FactText(row), current: FactText(GetTrip(c, t, s, id)), reason: correction?.Trim());
            return 0;
        });
    }

    private static string FactText(DataRow r) =>
        $"{Format.State(r.Str("status"))}\n{Format.Show(r["actual_departure"])} – {Format.Show(r["actual_return"])}\n" +
        $"Одометр — {r.Str("odometer_start")} / {r.Str("odometer_end")}\nЗаправлено — {r.Fuel()} л\n{r.Str("driver_comment")}";

    private static void CheckFact(MySqlConnection c, MySqlTransaction t, long id, long driver, long vehicle, Fact f)
    {
        string start = Format.Db(f.Start);
        string? end = f.End.HasValue ? Format.Db(f.End.Value) : null;
        var conflict = Scalar(c, t, """
            SELECT id FROM trips WHERE id<>@id AND (driver_id=@d OR vehicle_id=@v) AND
             ((status='completed' AND actual_return>@start AND (@end IS NULL OR actual_departure<@end)) OR
              (status='in_progress' AND (@end IS NULL OR actual_departure<@end))) ORDER BY actual_departure LIMIT 1
            """, ("@id", id), ("@d", driver), ("@v", vehicle), ("@start", start), ("@end", end));
        Format.Require(conflict is null, $"Фактический период пересекается с рейсом {Format.Trip(Convert.ToInt64(conflict))}.");
        long previous = Convert.ToInt64(Scalar(c, t, """
            SELECT COALESCE((SELECT odometer_end FROM trips WHERE id<>@id AND vehicle_id=@v AND status='completed'
            AND actual_return<=@start ORDER BY actual_return DESC,id DESC LIMIT 1),initial_odometer)
            FROM vehicles WHERE id=@v
            """, ("@id", id), ("@v", vehicle), ("@start", start)));
        Format.Require(f.OdometerStart >= previous, $"Начальный одометр не может быть меньше {previous:N0} км по данным автомобиля.");
        if (end is null) return;
        var next = Scalar(c, t, """
            SELECT odometer_start FROM trips WHERE id<>@id AND vehicle_id=@v AND status IN ('completed','in_progress')
             AND actual_departure>=@end ORDER BY actual_departure,id LIMIT 1
            """, ("@id", id), ("@v", vehicle), ("@end", end));
        Format.Require(next is null || f.OdometerEnd <= Convert.ToInt64(next),
            $"Конечный одометр больше начального показания следующего рейса ({next} км).");
    }
}
