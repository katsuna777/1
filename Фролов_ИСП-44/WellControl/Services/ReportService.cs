using System.IO;
using ClosedXML.Excel;
using WellControl.Data;
using WellControl.Models;
using static WellControl.Services.Rules;

namespace WellControl.Services;

public enum ReportKind { Wells, Completed, Overdue, Maintenance, Condition, Staff }
public sealed record Column(string Key, string Title, double Width = 130);
public sealed record ReportFilter(ReportKind Kind, DateTime? From, DateTime? To, int? Site, int? Employee);
public sealed record Report(string Name, string Parameters, DateTime Generated, string Author,
    IReadOnlyList<Column> Columns, List<Row> Rows, string Total, string Note = "");

public sealed class ReportService(Database database, SessionService session)
{
    public static string Name(ReportKind kind) => kind switch
    {
        ReportKind.Wells => "Реестр скважин", ReportKind.Completed => "Проведенные обследования",
        ReportKind.Overdue => "Просроченные обследования", ReportKind.Maintenance => "Техническое обслуживание",
        ReportKind.Condition => "Техническое состояние скважин", ReportKind.Staff => "Работа специалистов",
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    public static bool HasPeriod(ReportKind kind) => kind is not (ReportKind.Wells or ReportKind.Condition);
    public static bool HasEmployee(ReportKind kind) => HasPeriod(kind);

    public async Task<Report> Generate(ReportFilter filter, string siteName, string employeeName)
    {
        var user = session.Current;
        Manager(user);
        var period = HasPeriod(filter.Kind);
        if (period) DateRange(filter.From,filter.To);
        var p = new (string, object?)[] { ("from",period ? filter.From?.Date : null),
            ("to",period ? filter.To?.Date : null),("site",filter.Site),
            ("employee",HasEmployee(filter.Kind) ? filter.Employee : null) };
        var parameters = $"Участок: {siteName}";
        if (period)
            parameters += $" · Период: {filter.From?.ToString("dd.MM.yyyy") ?? "без начала"} — {filter.To?.ToString("dd.MM.yyyy") ?? "без окончания"}";
        if (HasEmployee(filter.Kind)) parameters += $" · Сотрудник: {employeeName}";
        var (sql,columns,note) = Definition(filter.Kind);
        return await database.Transaction(async db =>
        {
            var rows = await db.Query(sql,p);
            var total = $"Записей: {rows.Count}";
            if (filter.Kind == ReportKind.Condition) total += $" · Скважин: {rows.Sum(x => x.Int("count"))}";
            if (filter.Kind == ReportKind.Staff)
                total += $" · Назначено: {rows.Sum(x => x.Int("assigned"))} · Завершено: {rows.Sum(x => x.Int("completed"))}" +
                    $" · Просрочено: {rows.Sum(x => x.Int("overdue"))} · Работ: {rows.Sum(x => x.Int("works"))}";
            var title = Name(filter.Kind);
            await AuditService.Write(db,user,"Формирование отчета","report",null,$"{title} · {parameters} · {total}");
            return new Report(title,parameters,DateTime.Now,user.Name,columns,rows,total,note);
        });
    }

    private static (string Sql, Column[] Columns, string Note) Definition(ReportKind kind) => kind switch
    {
        ReportKind.Wells => (RegistryRepository.WellsSql + " WHERE (@site IS NULL OR w.site_id=@site) ORDER BY w.well_number",
            [new("well_number","Номер"),new("name","Наименование"),new("site","Участок"),new("type","Тип"),
             new("status","Состояние"),new("last_date","Последнее обследование"),new("next_date","Ближайшее обследование"),
             new("is_archived","В архиве")],""),
        ReportKind.Completed => (RegistryRepository.InspectionsSql + "\n" + """
             WHERE i.status_id=3 AND (@site IS NULL OR w.site_id=@site) AND (@employee IS NULL OR i.specialist_id=@employee)
             AND (@from IS NULL OR i.actual_date>=@from) AND (@to IS NULL OR i.actual_date<=@to)
             ORDER BY i.actual_date DESC,i.id DESC
             """, [new("number","Номер"),new("well","Скважина"),new("site","Участок"),new("actual_date","Фактическая дата"),
             new("specialist","Специалист",190),new("result_name","Результат"),new("remarks","Замечания",220)],""),
        ReportKind.Overdue => (RegistryRepository.InspectionsSql.Replace("AS days,","AS days, DATEDIFF(CURDATE(), i.planned_date) AS overdue_days,") + "\n" + """
             WHERE i.open_date<CURDATE() AND (@site IS NULL OR w.site_id=@site) AND (@employee IS NULL OR i.specialist_id=@employee)
             AND (@from IS NULL OR i.planned_date>=@from) AND (@to IS NULL OR i.planned_date<=@to)
             ORDER BY i.planned_date,i.id
             """, [new("number","Номер"),new("well","Скважина"),new("site","Участок"),new("planned_date","Плановая дата"),
             new("specialist","Специалист",190),new("status","Статус"),new("overdue_days","Дней просрочки")],""),
        ReportKind.Maintenance => (RegistryRepository.MaintenanceSql + "\n" + """
             WHERE (@site IS NULL OR w.site_id=@site) AND (@employee IS NULL OR m.performed_by=@employee)
             AND (@from IS NULL OR m.performed_date>=@from) AND (@to IS NULL OR m.performed_date<=@to)
             ORDER BY m.performed_date DESC,m.id DESC
             """, [new("number","Номер"),new("well","Скважина"),new("site","Участок"),new("performed_date","Дата работ"),
             new("employee","Исполнитель",200),new("type","Вид работ",180),new("result_name","Результат",240),new("description","Описание",240)],""),
        ReportKind.Condition => ("""
             SELECT s.name AS site,t.name AS status,COUNT(*) AS count
             FROM wells w JOIN sites s ON s.id=w.site_id JOIN well_statuses t ON t.id=w.status_id
             WHERE NOT w.is_archived AND (@site IS NULL OR w.site_id=@site)
             GROUP BY s.id,s.name,t.id,t.name ORDER BY s.name,t.id
             """, [new("site","Участок",235),new("status","Состояние",235),new("count","Скважин")],""),
        ReportKind.Staff => ("""
             SELECT u.full_name AS specialist,
               (SELECT COUNT(*) FROM inspections i JOIN wells w ON w.id=i.well_id
                WHERE i.specialist_id=u.id AND i.status_id<>4 AND (@site IS NULL OR w.site_id=@site)
                 AND (@from IS NULL OR i.planned_date>=@from) AND (@to IS NULL OR i.planned_date<=@to)) AS assigned,
               (SELECT COUNT(*) FROM inspections i JOIN wells w ON w.id=i.well_id
                WHERE i.specialist_id=u.id AND i.status_id=3 AND (@site IS NULL OR w.site_id=@site)
                 AND (@from IS NULL OR i.actual_date>=@from) AND (@to IS NULL OR i.actual_date<=@to)) AS completed,
               (SELECT COUNT(*) FROM inspections i JOIN wells w ON w.id=i.well_id
                WHERE i.specialist_id=u.id AND i.open_date<CURDATE() AND (@site IS NULL OR w.site_id=@site)
                 AND (@from IS NULL OR i.planned_date>=@from) AND (@to IS NULL OR i.planned_date<=@to)) AS overdue,
               (SELECT COUNT(*) FROM maintenance m JOIN wells w ON w.id=m.well_id
                WHERE m.performed_by=u.id AND (@site IS NULL OR w.site_id=@site)
                 AND (@from IS NULL OR m.performed_date>=@from) AND (@to IS NULL OR m.performed_date<=@to)) AS works
             FROM users u JOIN roles r ON r.id=u.role_id WHERE r.code='specialist' AND (@employee IS NULL OR u.id=@employee)
             ORDER BY u.full_name
             """, [new("specialist","Специалист",235),new("assigned","Назначено"),new("completed","Завершено"),
             new("overdue","Просрочено"),new("works","Работ выполнено",155)],
             "Назначено и просрочено — по плановой дате. Завершено — по фактической дате. Работы — по дате выполнения."),
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    public async Task Export(Report report, string path)
    {
        var user = session.Current;
        Manager(user);
        await Task.Run(() => ExportService.Save(report,path));
        try
        {
            await database.Transaction(db => AuditService.Write(db,user,"Экспорт отчета","report",null,
                $"{report.Name} · {report.Parameters} · {report.Total}"));
        }
        catch (Exception ex)
        {
            _=Errors.Message(ex);
            throw new RuleException("Файл Excel сохранен. Запись об экспорте не добавлена в локальный журнал.");
        }
    }
}

public static class ExportService
{
    internal static void Save(Report report, string path)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet(DemoContext.ProductName);
        sheet.Cell(1,1).Value = DemoContext.ProductName + " / " + report.Name;
        sheet.Cell(1,1).Style.Font.SetBold().Font.SetFontSize(16);
        sheet.Cell(2,1).Value = $"Сформирован {report.Generated:dd.MM.yyyy HH:mm} · {report.Author}";
        sheet.Cell(3,1).Value = report.Parameters;
        sheet.Cell(4,1).Value = report.Note;
        for (var index = 0; index < report.Columns.Count; index++)
        {
            var column = report.Columns[index];
            sheet.Cell(6,index + 1).Value = column.Title;
            sheet.Column(index + 1).Width = Math.Clamp(column.Width / 7,14,48);
            for (var rowIndex = 0; rowIndex < report.Rows.Count; rowIndex++)
            {
                var cell = sheet.Cell(rowIndex + 7,index + 1);
                var value = report.Rows[rowIndex].GetValueOrDefault(column.Key);
                switch (value)
                {
                    case DateTime date:
                        cell.Value = date;
                        cell.Style.DateFormat.Format = "dd.mm.yyyy";
                        break;
                    case bool flag: cell.Value = flag ? "Да" : "Нет"; break;
                    case byte or short or int or long or uint or ulong or float or double or decimal:
                        cell.Value = Convert.ToDouble(value);
                        break;
                    default: cell.Value = Convert.ToString(value) ?? ""; break;
                }
            }
        }
        var header = sheet.Range(6,1,6,report.Columns.Count);
        header.Style.Fill.BackgroundColor = XLColor.FromHtml("#245576");
        header.Style.Font.FontColor = XLColor.White;
        header.Style.Font.Bold = true;
        var body = sheet.Range(6,1,6 + report.Rows.Count,report.Columns.Count);
        body.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
        body.Style.Border.InsideBorderColor = XLColor.FromHtml("#E2E8F0");
        body.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        sheet.Cell(8 + report.Rows.Count,1).Value = report.Total;
        sheet.Cell(8 + report.Rows.Count,1).Style.Font.Bold = true;
        sheet.SheetView.FreezeRows(6);
        var destination=Path.GetFullPath(path);
        var temp=Path.Combine(Path.GetDirectoryName(destination)!,$".wellcontrol-{Guid.NewGuid():N}.xlsx");
        try
        {
            workbook.SaveAs(temp);
            File.Move(temp,destination,overwrite:true);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }
}

