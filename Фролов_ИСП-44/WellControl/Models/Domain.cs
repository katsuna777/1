namespace WellControl.Models;

public sealed record User(int Id, string Login, string Name, string Position, string Role, string RoleName)
{
    public bool IsManager => Role == "manager";
}

public sealed record Choice(int Id, string Name)
{
    public override string ToString() => Name;
}

public sealed record SiteInput(string Code, string Name, string Location, string Description);
public sealed record WellInput(string Number, string Name, int Site, int Type, int Status,
    string Location, decimal? Depth, DateTime? Commissioning, int Interval, string Description);
public sealed record PlanInput(int Well, int Type, DateTime Date, int Specialist, string Purpose, string Comments);
public sealed record ResultInput(DateTime Date, string Result, string Condition, string Remarks,
    string Recommendations, bool Maintenance, string Comments);
public sealed record MaintenanceInput(int Well, int? Inspection, int Type, int Employee, DateTime Date,
    string Description, string Result, string Remaining, string Recommendations);

public sealed class RuleException(string message) : Exception(message);

public static class Labels
{
    public static string Inspection(string? code) => code switch { "normal" => "Норма", "remarks" => "Есть замечания", _ => "—" };
    public static string Maintenance(string? code) => code switch
    {
        "resolved" => "Работы выполнены, замечания устранены",
        "partially_resolved" => "Замечания устранены частично",
        "unresolved" => "Замечания не устранены",
        _ => "—"
    };
    public static string Entity(string code) => code switch
    {
        "well" => "Скважина", "inspection" => "Обследование", "maintenance" => "Обслуживание",
        "site" => "Участок", "report" => "Отчет", "user" => "Учетная запись", _ => code
    };
}

