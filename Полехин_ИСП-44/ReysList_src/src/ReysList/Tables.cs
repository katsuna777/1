using System.Data;
using ClosedXML.Excel;

namespace ReysList;

internal static class Tables
{
    internal static DataTable Create(params (string Name, Type Type)[] columns)
    {
        var table = new DataTable { Locale = System.Globalization.CultureInfo.CurrentCulture };
        foreach (var column in columns) table.Columns.Add(column.Name, column.Type);
        return table;
    }

    private static object Date(DataRow r, string field) => r.IsNull(field) ? DBNull.Value : r.Time(field);
    private static object Odo(DataRow r, string field) => r.IsNull(field) ? DBNull.Value : r.Num(field);
    private static object Mileage(DataRow r) => r.IsNull("odometer_end") ? DBNull.Value : r.Mileage();
    private static object Fuel(DataRow r) => r.IsNull("fuel_added_centiliters") ? DBNull.Value : r.Num("fuel_added_centiliters") / 100m;
    private static string Car(DataRow r) => $"{r.Str("registration_number")} · {r.Str("vehicle_name")}";
    public static string State(DataRow r) => r.Num("late") > 0 ? "В рейсе · задержан" :
        r.Num("blocked") > 0 ? "Запланирован · занятость" : Format.State(r.Str("status"));

    public static Color StateColor(string value) => value switch
    {
        "В рейсе · задержан" or "Запланирован · занятость" => Ui.Warning,
        "Отменён" => Ui.Red,
        "Завершён" => Ui.Green,
        "В рейсе" => Ui.Blue,
        _ => Ui.Ink
    };

    private static (string, Type) Text(string name) => (name, typeof(string));
    private static (string, Type) Time(string name) => (name, typeof(DateTime));
    private static (string, Type) Number(string name) => (name, typeof(long));
    private static readonly (string, Type) Liters = ("Заправлено топлива, л", typeof(decimal));
    private static readonly (string, Type) Km = Number("Пробег, км");

    public static DataTable TripGrid(IEnumerable<DataRow> rows, bool bills, bool history, bool schedule)
    {
        var key = Number("id");
        var number = Text("Рейс");
        var bill = Text("Путевой лист");
        var route = Text("Маршрут");
        var driver = Text("Водитель");
        var car = Text("Автомобиль");
        var state = Text("Статус");
        var table = bills ? Create(key, bill, Time("Оформление"), number, driver, car, route, state, Km)
            : history ? Create(key, number, Time("Дата учёта"), route, driver, car, Time("Факт. выезд"), Time("Факт. возврат"),
                Km, Liters, state, bill)
            : Create(key, number, Time("План. выезд"), Time("План. возврат"), route, driver, car, state, bill, Text("Примечание"));
        foreach (var r in rows)
        {
            long id = r.Num("id");
            string trip = Format.Trip(id), doc = Format.Bill(r.Num("bill_id"));
            string name = r.Str("full_name"), reg = Car(r), s = State(r);
            if (bills) table.Rows.Add(id, doc, Date(r, "issued_at"), trip, r.Str("bill_driver"),
                $"{r.Str("bill_reg")} · {r.Str("bill_vehicle")}", $"{r.Str("bill_from")} → {r.Str("bill_to")}", s, Mileage(r));
            else if (history) table.Rows.Add(id, trip, Date(r, r.IsNull("actual_return") ? "planned_departure" : "actual_return"),
                r.Route(), name, reg, Date(r, "actual_departure"), Date(r, "actual_return"), Mileage(r), Fuel(r), s, doc);
            else table.Rows.Add(id, trip, Date(r, "planned_departure"), Date(r, "planned_return"), r.Route(), name, reg, s, doc,
                r.Time("planned_departure").Date < r.Time("planned_return").Date ? "Возвращение в другой день" :
                schedule && s.Contains("занятость") ? "Переназначьте рейс" : "");
        }
        return table;
    }

    public static DataTable Audit(DataTable rows, bool general = false)
    {
        var result = Create(Time("Дата"), Text("Пользователь"), Text("Действие"), Text("Прежние значения"),
            Text("Новые значения"), Text("Причина"));
        if (general) result.Columns.Add("Объект", typeof(string));
        foreach (DataRow r in rows.Rows)
        {
            var entry = result.Rows.Add(Date(r, "created_at"), r.Str("display_name"), r.Str("action"),
                r.Str("old_values"), r.Str("new_values"), r.Str("reason"));
            if (general) entry["Объект"] = r.Str("entity_label");
        }
        return result;
    }

    public static DataTable Directory(DataRow[] rows, bool driver)
    {
        var result = driver
            ? Create(Number("id"), Text("ФИО"), Text("Табельный номер"), Text("Телефон"), Text("Категория"), Text("Логин"), Text("Учётная запись"), Text("Активность"), Text("Занятость"))
            : Create(Number("id"), Text("Госномер"), Text("Инвентарный номер"), Text("Автомобиль"), Number("Год выпуска"),
                Number("Начальный одометр, км"), Number("Последний одометр, км"), Text("Доступность"), Text("Ближайший рейс"));
        foreach (var r in rows)
        {
            string active = r.Num("is_active") != 0 ? "Активна" : "Неактивна";
            if (driver) result.Rows.Add(r.Num("id"), r.Str("full_name"), r.Str("personnel_number"), r.Str("phone"),
                r.Str("license_category"), r.Str("login"), r.Str("account_state"), active, r.Str("next_trip"));
            else result.Rows.Add(r.Num("id"), r.Str("registration_number"), r.Str("inventory_number"),
                $"{r.Str("brand")} {r.Str("model")}", Odo(r, "manufacture_year"),
                r.Num("initial_odometer"), r.Num("last_odometer"),
                r.Num("is_active") == 0 ? "Недоступен" : !r.IsNull("current_trip") ? "В рейсе" :
                !r.IsNull("next_trip") ? "Назначен" : "Свободен",
                r.IsNull("current_trip") ? r.Str("next_trip") : r.Str("current_trip"));
        }
        return result;
    }

    public static readonly string[] Reports =
        ["Реестр рейсов", "Рейсы по водителям", "Рейсы по автомобилям", "Пробег и заправки", "Соблюдение графика"];

    public static (DataTable Table, string Summary) Report(int kind, DataRow[] rows)
    {
        if (kind == 0)
        {
            var result = Create(Text("Номер"), Text("Водитель"), Text("Автомобиль"), Text("Маршрут"), Time("План. выезд"),
                Time("План. возврат"), Time("Факт. выезд"), Time("Факт. возврат"), Text("Статус"), Text("Путевой лист"));
            foreach (var r in rows)
                result.Rows.Add(Format.Trip(r.Num("id")), r.Str("full_name"), Car(r), r.Route(), Date(r, "planned_departure"),
                    Date(r, "planned_return"), Date(r, "actual_departure"), Date(r, "actual_return"), State(r), Format.Bill(r.Num("bill_id")));
            int finished = rows.Count(r => r.Str("status") == "completed");
            int cancelled = rows.Count(r => r.Str("status") == "cancelled");
            return (result, $"Рейсов · {rows.Length}     Завершено · {finished}     Отменено · {cancelled}     Незавершённых · {rows.Length - finished - cancelled}");
        }
        rows = rows.Where(r => r.Str("status") == "completed").ToArray();
        if (kind is 1 or 2)
        {
            var result = kind == 1
                ? Create(Text("ФИО"), Number("Завершённых рейсов"), Km, Liters, ("Продолжительность, ч", typeof(decimal)))
                : Create(Text("Автомобиль"), Text("Госномер"), Number("Завершённых рейсов"), Km, Liters, ("Продолжительность, ч", typeof(decimal)));
            foreach (var group in rows.GroupBy(r => r.Num(kind == 1 ? "driver_id" : "vehicle_id")))
            {
                var r = group.First();
                long km = group.Sum(x => x.Mileage());
                decimal fuel = group.Sum(x => x.Num("fuel_added_centiliters")) / 100m;
                decimal hours = Math.Round((decimal)group.Sum(x => (x.Time("actual_return") - x.Time("actual_departure")).TotalHours), 2);
                if (kind == 1) result.Rows.Add(r.Str("full_name"), (long)group.Count(), km, fuel, hours);
                else result.Rows.Add(r.Str("vehicle_name"), r.Str("registration_number"), (long)group.Count(), km, fuel, hours);
            }
            return (result, $"Групп · {result.Rows.Count}     Завершено рейсов · {rows.Length}");
        }
        if (kind == 3)
        {
            var result = Create(Text("Номер"), Time("Возвращение"), Text("Водитель"), Text("Автомобиль"),
                Number("Одометр до, км"), Number("Одометр после, км"), Km, Liters);
            foreach (var r in rows) result.Rows.Add(Format.Trip(r.Num("id")), Date(r, "actual_return"), r.Str("full_name"), Car(r),
                Odo(r, "odometer_start"), Odo(r, "odometer_end"), Mileage(r), Fuel(r));
            return (result, $"Завершено · {rows.Length}     Пробег · {rows.Sum(r => r.Mileage()):N0} км     " +
                $"Заправлено топлива · {rows.Sum(r => r.Num("fuel_added_centiliters")) / 100m:0.##} л");
        }
        var punctual = Create(Text("Номер"), Text("Водитель"), Text("Автомобиль"), Time("План. возврат"),
            Time("Факт. возврат"), ("Отклонение, мин", typeof(decimal)), Text("Результат"));
        int onTime = 0;
        foreach (var r in rows)
        {
            var offset = r.Time("actual_return") - r.Time("planned_return");
            bool good = offset <= TimeSpan.Zero;
            if (good) onTime++;
            punctual.Rows.Add(Format.Trip(r.Num("id")), r.Str("full_name"), Car(r), Date(r, "planned_return"),
                Date(r, "actual_return"), Math.Round((decimal)offset.TotalMinutes, 2), good ? "В срок" : "С опозданием");
        }
        return (punctual, rows.Length == 0 ? "Нет данных" :
            $"Завершено · {rows.Length}     В срок · {onTime}     С опозданием · {rows.Length - onTime}     Доля в срок · {(decimal)onTime / rows.Length:P1}");
    }

    public static void Excel(string path, string name, string filters, string totals, DataTable data,
        IEnumerable<DataRow> order, DateTime? generated = null)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Отчёт");
        sheet.Cell(1, 1).Value = "РейсЛист · " + name;
        sheet.Cell(1, 1).Style.Font.Bold = true;
        sheet.Cell(1, 1).Style.Font.FontSize = 16;
        sheet.Cell(2, 1).Value = filters;
        sheet.Cell(3, 1).Value = $"Сформирован {generated ?? DateTime.Now:dd.MM.yyyy HH:mm}";
        sheet.Cell(4, 1).Value = totals;
        for (int i = 0; i < data.Columns.Count; i++) sheet.Cell(6, i + 1).Value = data.Columns[i].ColumnName;
        int n = 7;
        foreach (DataRow row in order)
        {
            for (int i = 0; i < data.Columns.Count; i++)
            {
                var cell = sheet.Cell(n, i + 1);
                switch (row[i])
                {
                    case DateTime date:
                        cell.Value = date;
                        cell.Style.DateFormat.Format = "dd.mm.yyyy hh:mm";
                        break;
                    case long number: cell.Value = number; cell.Style.NumberFormat.Format = "0"; break;
                    case decimal amount: cell.Value = amount; cell.Style.NumberFormat.Format = "0.##"; break;
                    case string value: cell.Value = value; break;
                }
            }
            n++;
        }
        var headings = sheet.Range(6, 1, 6, data.Columns.Count);
        headings.Style.Font.Bold = true;
        headings.Style.Font.FontColor = XLColor.White;
        headings.Style.Fill.BackgroundColor = XLColor.FromHtml("#4F46C8");
        sheet.Range(6, 1, Math.Max(6, n - 1), data.Columns.Count).SetAutoFilter();
                var reportRange = sheet.Range(6, 1, Math.Max(6, n - 1), data.Columns.Count);
        reportRange.Style.Alignment.WrapText = true;
        reportRange.Style.Border.InsideBorder = XLBorderStyleValues.Hair;
        reportRange.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        sheet.SheetView.FreezeRows(6);
        for (int i = 1; i <= data.Columns.Count; i++)
        {
            sheet.Column(i).AdjustToContents(6, Math.Max(6, n - 1));
            sheet.Column(i).Width = Math.Clamp(sheet.Column(i).Width + 2, 12, 45);
        }
                if (n > 7) sheet.Rows(7, n - 1).AdjustToContents();
        for (int row = 1; row <= 4; row++) sheet.Range(row, 1, row, data.Columns.Count).Merge();
        sheet.Cell(n + 1, 1).Value = totals;
        sheet.Range(n + 1, 1, n + 1, data.Columns.Count).Merge().Style.Font.Bold = true;
        string tmp = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, $".reyslist-{Guid.NewGuid():N}.xlsx");
        try { workbook.SaveAs(tmp); File.Move(tmp, path, overwrite: true); }
        finally { if (File.Exists(tmp)) File.Delete(tmp); }
    }
}

