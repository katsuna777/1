using WellControl.Models;

namespace WellControl.Services;

public static class Rules
{
    public const int Planned = 1, InProgress = 2, Completed = 3, Cancelled = 4;
    public const int Unknown = 1, Good = 2, Remarks = 3, RequiresMaintenance = 4;

    public static void Require(bool condition, string message)
    {
        if (!condition) throw new RuleException(message);
    }

    public static void Required(string text, string field, int max = 8000) =>
        Require(!string.IsNullOrWhiteSpace(text) && text.Trim().Length <= max,
            $"Заполните поле «{field}» (до {max} символов).");

    public static void Length(string text, string field, int max) =>
        Require(text.Length <= max, $"Поле «{field}» допускает не более {max} символов.");

    public static void Manager(User user) => Require(user.IsManager, "Недостаточно прав для этой операции.");
    public static bool IsOpen(int status) => status is Planned or InProgress;
    public static bool IsOverdue(int status, DateTime planned, DateTime today) => IsOpen(status) && planned.Date < today.Date;

    public static void CheckVersion(int current, int expected) =>
        Require(current == expected, "Запись изменена другим пользователем. Закройте форму и обновите данные.");

    public static void Assigned(User user, int specialist) =>
        Require(!user.IsManager && user.Id == specialist, "Действие доступно назначенному специалисту.");

    public static void ValidateWell(WellInput input, DateTime today)
    {
        Required(input.Number, "Номер", 50);
        Required(input.Name, "Наименование", 150);
        Length(input.Location, "Местоположение", 255);
        Require(input.Depth is null or (>= 0 and <= 99999999.99m), "Укажите допустимую неотрицательную глубину.");
        Require(input.Commissioning is null || input.Commissioning.Value.Date <= today.Date, "Дата ввода не может быть в будущем.");
        Require(input.Interval is >= 1 and <= 365000, "Интервал должен составлять от 1 до 365 000 дней.");
    }

    public static int InspectionState(ResultInput input, DateTime today)
    {
        Require(input.Date.Date <= today.Date, "Фактическая дата не может быть в будущем.");
        Require(input.Result is "normal" or "remarks", "Выберите результат обследования.");
        if (input.Result == "remarks") Required(input.Remarks, "Замечания");
        if (input.Maintenance) Required(input.Recommendations, "Рекомендации");
        return input.Result == "normal" ? Good : input.Maintenance ? RequiresMaintenance : Remarks;
    }

    public static int MaintenanceState(MaintenanceInput input, DateTime today)
    {
        Require(input.Date.Date <= today.Date, "Дата выполнения не может быть в будущем.");
        Required(input.Description, "Описание выполненных работ");
        Require(input.Result is "resolved" or "partially_resolved" or "unresolved", "Выберите результат обслуживания.");
        if (input.Result != "resolved") Required(input.Remaining, "Оставшиеся замечания");
        return input.Result == "resolved" ? Remarks : RequiresMaintenance;
    }

    public static void DateRange(DateTime? from, DateTime? to) =>
        Require(from is null || to is null || from.Value.Date <= to.Value.Date, "Начальная дата должна быть не позже конечной.");
}

