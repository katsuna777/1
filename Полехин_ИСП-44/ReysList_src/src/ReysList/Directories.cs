using System.Data;
using System.Text.RegularExpressions;
using MySqlConnector;

namespace ReysList;

internal sealed partial class Store
{
    public DataTable DirectoryRows(Session s, bool drivers)
    {
        using var c = Open();
        Authorize(c, null, s, true);
        return Query(c, null, drivers ? """
            SELECT d.*,u.login,
                CASE WHEN u.id IS NULL THEN 'Не создана' WHEN u.is_active=1 THEN 'Активна' ELSE 'Отключена' END account_state,
                (SELECT CONCAT('Р-',LPAD(r.id,6,'0')) FROM trips r WHERE r.driver_id=d.id AND r.status IN ('planned','in_progress')
                 AND (r.status='in_progress' OR r.planned_return>@now)
                 ORDER BY r.status,r.planned_departure LIMIT 1) next_trip
            FROM drivers d LEFT JOIN users u ON u.driver_id=d.id ORDER BY d.full_name
            """ : """
            SELECT v.*,COALESCE((SELECT odometer_end FROM trips
                WHERE status='completed' AND vehicle_id=v.id ORDER BY actual_return DESC,id DESC LIMIT 1),initial_odometer) last_odometer,
                (SELECT CONCAT('Р-',LPAD(id,6,'0')) FROM trips WHERE vehicle_id=v.id AND status='in_progress' LIMIT 1) current_trip,
                (SELECT CONCAT('Р-',LPAD(id,6,'0')) FROM trips WHERE vehicle_id=v.id AND status='planned' AND planned_return>@now
                 ORDER BY planned_departure LIMIT 1) next_trip
                FROM vehicles v ORDER BY registration_number
            """, ("@now", Format.Now));
    }

    public List<Choice> Options(Session s, bool drivers, bool active)
    {
        using var c = Open();
        Authorize(c, null, s, true);
        string sql = drivers ? "SELECT id,full_name name FROM drivers" :
            "SELECT id, CONCAT(registration_number,' · ',brand,' ',model) name FROM vehicles";
        return Choices(Query(c, null, sql + (active ? " WHERE is_active=1" : "") + " ORDER BY name"), "name");
    }

    public void SaveDriver(Session s, long id, string name, string number, string phone, string category, string notes, string? login = null, string? password = null)
    {
        name = name.Trim();
        number = number.Trim().ToUpperInvariant();
        Format.Require(name.Length is > 0 and <= 150 && number.Length is > 0 and <= 30, "Введите ФИО и табельный номер.");
        Format.Require(phone.Length == 0 || (Regex.IsMatch(phone, @"^\+?[0-9 ()-]{5,25}$") && phone.Count(char.IsDigit) >= 5),
            "Проверьте номер телефона.");
        Write((c, t) =>
        {
            Authorize(c, t, s, true);
            var prior = id == 0 ? null : Query(c, t, "SELECT * FROM drivers WHERE id=@id", ("@id", id)).Rows[0];
            Format.Require(Scalar(c, t, "SELECT id FROM drivers WHERE personnel_number=@number AND id<>@id",
                ("@number", number), ("@id", id)) is null, "Такой табельный номер уже используется.");
            Exec(c, t, id == 0 ? """
                INSERT INTO drivers(full_name,personnel_number,phone,license_category,notes,created_at)
                VALUES(@name,@number,@phone,@category,@notes,@now)
                """ : """
                UPDATE drivers SET full_name=@name,personnel_number=@number,phone=@phone,license_category=@category,notes=@notes WHERE id=@id;
                UPDATE users SET display_name=@name WHERE driver_id=@id
                """, ("@name", name), ("@number", number), ("@phone", phone), ("@category", category),
                ("@notes", notes), ("@now", Format.Now), ("@id", id));
            long key = id == 0 ? Convert.ToInt64(Scalar(c, t, "SELECT LAST_INSERT_ID()")) : id;
            if (login is not null && password is not null)
            {
                Format.Require(id == 0, "Используйте действие учётной записи в справочнике.");
                AddAccount(c, t, name, login, password, key);
                Log(c, t, s.Id, "users", "Создание учётной записи", driver: key);
            }
            if (login is not null && password is not null)
            {
                Format.Require(id == 0, "Используйте действие учётной записи в справочнике.");
                AddAccount(c, t, name, login, password, key);
                Log(c, t, s.Id, "users", "Создание учётной записи", driver: key);
            }
            Log(c, t, s.Id, "drivers", id == 0 ? "Водитель добавлен" : "Сведения о водителе изменены", driver: key,
                old: prior is null ? null : Describe(prior, DriverFields),
                current: Describe(Query(c, t, "SELECT * FROM drivers WHERE id=@id", ("@id", key)).Rows[0], DriverFields));
            return 0;
        });
    }

    private static readonly (string, string)[] DriverFields =
        [("full_name", "ФИО"), ("personnel_number", "Табельный номер"), ("phone", "Телефон"),
            ("license_category", "Категория"), ("notes", "Примечание")];
    private static readonly (string, string)[] VehicleFields =
        [("brand", "Марка"), ("model", "Модель"), ("registration_number", "Госномер"), ("inventory_number", "Инвентарный номер"),
            ("manufacture_year", "Год"), ("initial_odometer", "Начальный одометр"), ("notes", "Примечание")];

    public void SaveVehicle(Session s, long id, string reg, string inventory, string brand, string model,
        int? year, int odometer, string notes)
    {
        reg = string.Concat(reg.Where(c => !char.IsWhiteSpace(c))).ToUpperInvariant();
        const string latin = "ABEKMHOPCTYX";
        const string cyrillic = "АВЕКМНОРСТУХ";
        reg = new string(reg.Select(c => latin.Contains(c) ? cyrillic[latin.IndexOf(c)] : c).ToArray());
        if (reg.Length is 8 or 9) reg = reg.Insert(6, " ");
        inventory = inventory.Trim().ToUpperInvariant();
        Format.Require(reg.Length is > 0 and <= 20 && inventory.Length is > 0 and <= 30 &&
            !string.IsNullOrWhiteSpace(brand) && !string.IsNullOrWhiteSpace(model), "Заполните номера, марку и модель.");
        Format.Require((year is null || (year >= 1900 && year <= DateTime.Today.Year)) && odometer >= 0,
            "Проверьте год выпуска и показание одометра.");
        Write((c, t) =>
        {
            Authorize(c, t, s, true);
            var prior = id == 0 ? null : Query(c, t, "SELECT * FROM vehicles WHERE id=@id", ("@id", id)).Rows[0];
            Format.Require(Scalar(c, t, "SELECT id FROM vehicles WHERE (registration_number=@reg OR inventory_number=@inventory) AND id<>@id",
                ("@reg", reg), ("@inventory", inventory), ("@id", id)) is null, "Госномер или инвентарный номер уже используется.");
            var initial = Scalar(c, t, """
                SELECT odometer_start FROM trips WHERE vehicle_id=@id AND actual_departure IS NOT NULL
                ORDER BY actual_departure,id LIMIT 1
                """, ("@id", id));
            Format.Require(initial is null || odometer <= Convert.ToInt64(initial), "Начальный одометр выше показания первого рейса.");
            Exec(c, t, id == 0 ? """
                INSERT INTO vehicles(registration_number,inventory_number,brand,model,manufacture_year,initial_odometer,notes,created_at)
                VALUES(@reg,@inventory,@brand,@model,@year,@odo,@notes,@now)
                """ : """
                UPDATE vehicles SET registration_number=@reg,inventory_number=@inventory,brand=@brand,model=@model,
                manufacture_year=@year,initial_odometer=@odo,notes=@notes WHERE id=@id
                """, ("@reg", reg), ("@inventory", inventory), ("@brand", brand.Trim()), ("@model", model.Trim()),
                ("@year", year), ("@odo", odometer), ("@notes", notes), ("@now", Format.Now), ("@id", id));
            long key = id == 0 ? Convert.ToInt64(Scalar(c, t, "SELECT LAST_INSERT_ID()")) : id;
            Log(c, t, s.Id, "vehicles", id == 0 ? "Автомобиль добавлен" : "Сведения об автомобиле изменены", vehicle: key,
                old: prior is null ? null : Describe(prior, VehicleFields),
                current: Describe(Query(c, t, "SELECT * FROM vehicles WHERE id=@id", ("@id", key)).Rows[0], VehicleFields));
            return 0;
        });
    }

    private static string Describe(DataRow row, (string Field, string Label)[] fields) =>
        string.Join(Environment.NewLine, fields.Select(field => $"{field.Label} — {row.Str(field.Field)}"));

    public void SetActive(Session s, bool driver, long id, bool active)
    {
        string table = driver ? "drivers" : "vehicles";
        string field = driver ? "driver_id" : "vehicle_id";
        Write((c, t) =>
        {
            Authorize(c, t, s, true);
            if (!active)
            {
                var trips = Query(c, t, $"SELECT id FROM trips WHERE {field}=@id AND status IN ('planned','in_progress')",
                    ("@id", id));
                Format.Require(trips.Rows.Count == 0, "Есть незакрытые назначения. Обработайте рейсы: " +
                    string.Join(", ", trips.Rows.Cast<DataRow>().Select(r => Format.Trip(r.Num("id")))));
            }
            Format.Require(Exec(c, t, $"UPDATE {table} SET is_active=@a WHERE id=@id AND is_active<>@a",
                ("@a", active ? 1 : 0), ("@id", id)) == 1, "Обновите список. Состояние записи изменилось.");
            if (driver) Exec(c, t, "UPDATE users SET is_active=@a WHERE driver_id=@id", ("@a", active ? 1 : 0), ("@id", id));
            Log(c, t, s.Id, table, active ? "Восстановление записи" : "Деактивация записи",
                driver: driver ? id : null, vehicle: driver ? null : id, old: active ? "Неактивна" : "Активна",
                current: active ? "Активна" : "Неактивна");
            return 0;
        });
    }

    public void DriverAccount(Session s, long id, string login, string password, bool reset)
    {
        Write((c, t) =>
        {
            Authorize(c, t, s, true);
            var driver = Query(c, t, "SELECT full_name FROM drivers WHERE id=@id AND is_active=1", ("@id", id));
            Format.Require(driver.Rows.Count == 1, "Выберите активного водителя.");
            var user = Scalar(c, t, "SELECT id FROM users WHERE driver_id=@id", ("@id", id));
            if (reset)
            {
                Format.Require(user is not null, "У водителя пока нет учётной записи.");
                SetPassword(c, t, Convert.ToInt64(user), password);
            }
            else
            {
                Format.Require(user is null, "Учётная запись уже создана.");
                AddAccount(c, t, driver.Rows[0].Str("full_name"), login, password, id);
            }
            Log(c, t, s.Id, "users", reset ? "Сброс пароля водителя" : "Создание учётной записи", driver: id);
            return 0;
        });
    }

    public List<Choice> MyVehicles(Session s)
    {
        using var c = Open();
        Authorize(c, null, s);
        return Choices(Query(c, null, """
            SELECT DISTINCT v.id,CONCAT(v.registration_number,' · ',v.brand,' ',v.model) name
            FROM vehicles v JOIN trips r ON r.vehicle_id=v.id WHERE r.driver_id=@driver ORDER BY name
            """, ("@driver", s.DriverId)), "name");
    }

    public DataTable AuditRows(Session s, DateTime first, DateTime last)
    {
        using var c = Open();
        Authorize(c, null, s, true);
        return Query(c, null, """
            SELECT l.created_at,u.display_name,l.action,l.old_values,l.new_values,l.reason,l.entity_type,
             CASE WHEN l.trip_id IS NOT NULL THEN CONCAT('Р-',LPAD(l.trip_id,6,'0'))
              WHEN l.driver_id IS NOT NULL THEN CONCAT('Водитель · ',l.driver_id)
              WHEN l.vehicle_id IS NOT NULL THEN CONCAT('Автомобиль · ',l.vehicle_id) ELSE 'Учётная запись' END entity_label
            FROM change_log l JOIN users u ON u.id=l.user_id
            WHERE l.created_at >= @first AND l.created_at < @last ORDER BY l.id DESC
            """, ("@first", Format.Db(first.Date)), ("@last", Format.Db(last.Date.AddDays(1))));
    }
}
