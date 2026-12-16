using WellControl.Data;
using WellControl.Models;
using WellControl.Services;

namespace WellControl.Ui;

internal sealed partial class MainForm
{
    internal static readonly Column[] WellColumns=[
        new("well_number","Номер",108),new("name","Наименование",170),new("site","Участок",152),new("type","Тип",118),
        new("status","Состояние",184),new("last_date","Последнее",105),new("next_date","Ближайшее",105),new("specialist","Ответственный",160)];
    internal static readonly Column[] InspectionColumns=[
        new("number","Номер",108),new("well","Скважина",103),new("planned_date","Плановая дата",125),
        new("status","Статус",130),new("specialist","Специалист",156),new("type","Вид",111),
        new("actual_date","Факт. дата",104),new("result_name","Результат",160),new("site","Участок",145)];
    internal static readonly Column[] WorkColumns=[
        new("number","Номер",105),new("well","Скважина",105),new("performed_date","Дата работ",111),
        new("type","Вид работ",180),new("employee","Исполнитель",153),new("result_name","Результат",240),new("site","Участок",144)];
    internal static readonly Column[] AuditColumns=[
        new("created_at","Дата и время",154),new("employee","Пользователь",152),new("action","Действие",191),
        new("entity_type","Объект",119),new("description","Описание",300)];

    private static bool Matches(Row row,string text,params string[] columns) =>
        string.IsNullOrWhiteSpace(text) || columns.Any(key=>row.Text(key).Contains(text.Trim(),StringComparison.CurrentCultureIgnoreCase));
    private static bool Chosen(Row row,ComboBox filter,string key) => Theme.Id(filter) is 0 || Theme.Id(filter)==row.Int(key);
    private static TextBox Search() => new() { Name="Search",Width=180,Margin=Padding.Empty };

    private async Task<Control> Wells()
    {
        var page=new RecordsPage("Скважины","Реестр и техническое состояние объектов",WellColumns,r=>Run(()=>WellCard(r)));
        var search=Search();
        var site=Theme.Filter("Site",await registry.Lookup("sites",false));
        var state=Theme.Filter("State",await registry.Lookup("well_statuses"),width:181);
        var archive=Theme.Select("Archive",[new(1,"Активные"),new(2,"Архив"),new(0,"Все")],1,109);
        page.AddFilter("Поиск по номеру или названию",search);
        page.AddFilter("Участок",site);
        page.AddFilter("Состояние",state);
        page.AddFilter("Записи",archive);
        List<Row> rows=[];
        void Apply() => page.ShowRows(rows.Where(r=>Matches(r,search.Text,"well_number","name","site") &&
            Chosen(r,site,"site_id") && Chosen(r,state,"status_id") &&
            (Theme.Id(archive)==0 || r.Flag("is_archived")== (Theme.Id(archive)==2))));
        search.TextChanged+=(_,_)=>Apply();
        foreach (var box in new[] { site,state,archive }) box.SelectedIndexChanged+=(_,_)=>Apply();
        if (user.IsManager)
        {
            page.AddAction("AddWell","Добавить скважину",()=>Run(()=>EditWell(null)),true);
            page.AddAction("EditWell","Редактировать",()=>Run(()=>EditWell(page.Selected)),allowed:_=>true);
            page.AddAction("ArchiveWell","В архив",()=>Run(()=>ArchiveWell(page.Selected!,true)),allowed:r=>!r.Flag("is_archived"));
            page.AddAction("RestoreWell","Восстановить",()=>Run(()=>ArchiveWell(page.Selected!,false)),allowed:r=>r.Flag("is_archived"));
        }
        page.AddAction("OpenWell","Открыть карточку",()=>Run(()=>WellCard(page.Selected!)),allowed:_=>true);
        page.AddAction("Refresh","Обновить",()=>Run(()=>Updated("Реестр обновлен")));
        refresh=async () => { rows=await registry.Wells(); Apply(); };
        await refresh();
        return page;
    }

    private async Task<Control> Inspections()
    {
        var page=new RecordsPage("Обследования","Назначения, ход и результаты обследований",InspectionColumns,r=>InspectionCard(r));
        var search=Search();
        var staff=Theme.Filter("Employee",await registry.Lookup("specialists",false),selected:user.IsManager ? 0 : user.Id);
        var statuses=Theme.Filter("Status",[new(1,"Запланировано"),new(2,"В работе"),new(3,"Завершено"),new(4,"Отменено"),new(5,"Просрочено")]);
        page.AddFilter("Поиск по скважине или номеру",search);
        page.AddFilter("Специалист",staff);
        page.AddFilter("Статус",statuses);
        List<Row> rows=[];
        void Apply() => page.ShowRows(rows.Where(r=>Matches(r,search.Text,"number","well","well_name") &&
            Chosen(r,staff,"specialist_id") && (Theme.Id(statuses)==5 ? r.Text("status")=="Просрочено" : Chosen(r,statuses,"status_id"))));
        search.TextChanged+=(_,_)=>Apply();
        staff.SelectedIndexChanged+=(_,_)=>Apply();
        statuses.SelectedIndexChanged+=(_,_)=>Apply();
        if (user.IsManager)
        {
            page.AddAction("Plan","Назначить обследование",()=>Run(()=>Plan()),true);
            page.AddAction("Reschedule","Перенести",()=>Run(()=>Reschedule(page.Selected!)),allowed:r=>r.Int("status_id")==Rules.Planned);
            page.AddAction("CancelInspection","Отменить",()=>Run(()=>CancelInspection(page.Selected!)),allowed:r=>Rules.IsOpen(r.Int("status_id")));
            page.AddAction("Repeat","Повторное",()=>Run(()=>Plan(previous:page.Selected)),allowed:r=>r.Int("status_id")==Rules.Completed);
            page.AddAction("Correct","Исправить результат",()=>Run(()=>Result(page.Selected!,true)),allowed:r=>r.Int("status_id")==Rules.Completed);
        }
        else
        {
            bool Own(Row r,int state) => r.Int("specialist_id")==user.Id && r.Int("status_id")==state;
            page.AddAction("Begin","Начать",()=>Run(()=>Begin(page.Selected!)),true,r=>Own(r,Rules.Planned));
            page.AddAction("Complete","Завершить",()=>Run(()=>Result(page.Selected!,false)),true,r=>Own(r,Rules.InProgress));
        }
        page.AddAction("OpenInspection","Подробнее",()=>InspectionCard(page.Selected!),allowed:_=>true);
        page.AddAction("Refresh","Обновить",()=>Run(()=>Updated("Список обновлен")));
        refresh=async () => { rows=await registry.Inspections(); Apply(); };
        await refresh();
        return page;
    }

    private async Task<Control> Maintenance()
    {
        var page=new RecordsPage("Техническое обслуживание","Выполненные работы и оставшиеся замечания",WorkColumns,WorkCard);
        var search=Search();
        var site=Theme.Filter("Site",await registry.Lookup("sites",false));
        page.AddFilter("Поиск по скважине или описанию",search);
        page.AddFilter("Участок",site);
        List<Row> rows=[];
        void Apply() => page.ShowRows(rows.Where(r=>Chosen(r,site,"site_id") && Matches(r,search.Text,"well","number","description")));
        search.TextChanged+=(_,_)=>Apply();
        site.SelectedIndexChanged+=(_,_)=>Apply();
        page.AddAction("AddWork","Добавить выполненные работы",()=>Run(()=>EditWork(null)),true);
        page.AddAction("EditWork","Редактировать",()=>Run(()=>EditWork(page.Selected)),allowed:r=>user.IsManager || r.Int("performed_by")==user.Id);
        page.AddAction("OpenWork","Подробнее",()=>WorkCard(page.Selected!),allowed:_=>true);
        page.AddAction("Refresh","Обновить",()=>Run(()=>Updated("Журнал обновлен")));
        refresh=async () => { rows=await registry.Maintenance(); Apply(); };
        await refresh();
        return page;
    }

    private async Task<Control> Sites()
    {
        var page=new RecordsPage("Участки","Справочник территориальных участков",
            [new("code","Код",115),new("name","Название",200),new("location","Местоположение",200),
             new("description","Описание",220),new("active_wells","Активных скважин",155),new("is_archived","Архив",90)],
            r=>Run(()=>EditSite(r)));
        var search=Search();
        page.AddFilter("Найти участок",search);
        List<Row> rows=[];
        void Apply() => page.ShowRows(rows.Where(r=>Matches(r,search.Text,"code","name","location")));
        search.TextChanged+=(_,_)=>Apply();
        page.AddAction("AddSite","Добавить участок",()=>Run(()=>EditSite(null)),true);
        page.AddAction("EditSite","Редактировать",()=>Run(()=>EditSite(page.Selected)),allowed:_=>true);
        page.AddAction("ArchiveSite","В архив",()=>Run(()=>ArchiveSite(page.Selected!,true)),allowed:r=>!r.Flag("is_archived"));
        page.AddAction("RestoreSite","Восстановить",()=>Run(()=>ArchiveSite(page.Selected!,false)),allowed:r=>r.Flag("is_archived"));
        refresh=async () => { rows=await registry.Sites(); Apply(); };
        await refresh();
        return page;
    }

    private async Task<Control> Audit()
    {
        var page=new RecordsPage("Журнал действий","Изменения, выполненные пользователями",AuditColumns,AuditCard);
        var search=Search();
        page.AddFilter("Пользователь или действие",search);
        List<Row> rows=[];
        void Apply() => page.ShowRows(rows.Where(r=>Matches(r,search.Text,"employee","action","description")));
        search.TextChanged+=(_,_)=>Apply();
        page.AddAction("OpenAudit","Подробнее",()=>AuditCard(page.Selected!),allowed:_=>true);
        refresh=async () => { rows=await registry.Audit(); Apply(); };
        await refresh();
        return page;
    }
}

