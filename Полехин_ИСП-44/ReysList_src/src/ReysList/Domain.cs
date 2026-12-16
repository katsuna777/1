using System.Globalization;
using System.Data;

namespace ReysList;

internal sealed record Session(long Id, string Name, long? DriverId)
{
    public bool Dispatcher => DriverId is null;
}

internal sealed record Plan(long Driver, long Vehicle, string From, string To, DateTime Start, DateTime End,
    string Route, string Purpose, string Comment, bool Issue);
internal sealed record Fact(DateTime Start, DateTime? End, int OdometerStart, int? OdometerEnd, decimal? Fuel, string Comment);
internal sealed record Choice(long Id, string Name)
{
    public override string ToString() => Name;
}

internal static class Format
{
    public const string Date = "dd.MM.yyyy HH:mm";
    public static string Db(DateTime value) => value.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
    public static string Now => Db(DateTime.Now);
    public static string Show(object? value) => value is DateTime dt ? dt.ToString(Date)
        : value is string text && DateTime.TryParseExact(text, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime date) ? date.ToString(Date) : "—";
    public static DateTime Time(this DataRow row, string field) => row[field] is DateTime dt ? dt
        : DateTime.ParseExact(row.Str(field), "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
    public static string Str(this DataRow row, string field) => Convert.ToString(row[field]) ?? "";
    public static long Num(this DataRow row, string field) => row.IsNull(field) ? 0 : Convert.ToInt64(row[field]);
    public static string Trip(long id) => $"Р-{id:000000}";
    public static string Bill(long id) => id == 0 ? "—" : $"ПЛ-{id:000000}";
    public static string State(string value) => value switch
    {
        "planned" => "Запланирован",
        "in_progress" => "В рейсе",
        "completed" => "Завершён",
        "cancelled" => "Отменён",
        _ => value
    };
    public static string Route(this DataRow r) => $"{r.Str("departure_point")} → {r.Str("destination_point")}";
    public static string Fuel(this DataRow r) => r.IsNull("fuel_added_centiliters") ? "—" :
        (r.Num("fuel_added_centiliters") / 100m).ToString("0.##");
    public static long Mileage(this DataRow r) => r.Num("odometer_end") - r.Num("odometer_start");

    public static void Require(bool good, string message)
    {
        if (!good) throw new InvalidOperationException(message);
    }
}