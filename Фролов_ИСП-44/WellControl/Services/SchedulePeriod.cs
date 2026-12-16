using WellControl.Data;

namespace WellControl.Services;

internal enum ScheduleKind { Month=1, Day, Today, Week, ThirtyDays, Overdue }

internal sealed record SchedulePeriod(DateTime? First,DateTime Last,bool OpenOnly)
{
    public static SchedulePeriod Choose(ScheduleKind kind,DateTime selected,DateTime today)
    {
        selected=selected.Date;
        today=today.Date;
        var month=new DateTime(selected.Year,selected.Month,1);
        return kind switch
        {
            ScheduleKind.Month => new(month,month.AddMonths(1).AddDays(-1),false),
            ScheduleKind.Day => new(selected,selected,false),
            ScheduleKind.Today => new(today,today,true),
            ScheduleKind.Week => new(today,today.AddDays(6),true),
            ScheduleKind.ThirtyDays => new(today,today.AddDays(29),true),
            ScheduleKind.Overdue => new(null,today.AddDays(-1),true),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
    }

    public bool Includes(Row row) => row.Date("planned_date") is { } date && date.Date<=Last &&
        (First is null || date.Date>=First) && (!OpenOnly || Rules.IsOpen(row.Int("status_id")));

    public string Caption => First switch
    {
        null => $"По {Last:dd.MM.yyyy} включительно",
        var first when first==Last => Last.ToString("dd.MM.yyyy"),
        var first => $"{first:dd.MM.yyyy} — {Last:dd.MM.yyyy}"
    };
}

