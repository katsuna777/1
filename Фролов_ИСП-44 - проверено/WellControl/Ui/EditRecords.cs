using WellControl.Data;
using WellControl.Models;

namespace WellControl.Ui;

internal sealed partial class MainForm
{
    private async Task EditWell(Row? row)
    {
        var sites=await registry.Lookup("sites");
        var types=await registry.Lookup("well_types");
        var statuses=await registry.Lookup("well_statuses");
        using var form=new Editor(row is null ? "Добавить скважину" : "Редактировать скважину");
        var number=form.TextField("Number","Номер *",row?.Text("well_number") ?? "",50);
        var name=form.TextField("NameField","Наименование *",row?.Text("name") ?? "",150);
        var site=form.Pick("Site","Участок *",sites,row?.Int("site_id") ?? 0);
        var kind=form.Pick("Type","Тип *",types,row?.Int("type_id") ?? 0);
        var state=form.Pick("Status","Состояние *",statuses,row?.Int("status_id") ?? 1);
        var location=form.TextField("Location","Местоположение",row?.Text("location") ?? "",255);
        var depth=form.TextField("Depth","Глубина, м",row?.Text("depth") ?? "",16);
        var commissioning=form.Date("Commission","Дата ввода",row?.Date("commissioning_date"),true);
        var interval=form.TextField("Interval","Интервал обследований, дней *",row?.Text("inspection_interval_days") ?? "30",6);
        var description=form.TextField("Description","Примечание",row?.Text("description") ?? "",multiline:true);
        if (form.Run(this,() =>
        {
            if (!int.TryParse(interval.Text,out var count)) throw new RuleException("Укажите интервал целым числом дней.");
            return registry.SaveWell(row?.Int("id"),row?.Int("version") ?? 0,new WellInput(Editor.Required(number),Editor.Required(name),
                Editor.Choice(site),Editor.Choice(kind),Editor.Choice(state),location.Text,Editor.ReadDepth(depth),
                commissioning.Checked ? commissioning.Value.Date : null,count,description.Text));
        })) await Updated("Скважина сохранена");
    }

    private async Task ArchiveWell(Row row,bool archive)
    {
        if (!Confirm(archive ? "Перенести скважину в архив?" : "Восстановить скважину?")) return;
        await registry.ArchiveWell(row.Int("id"),row.Int("version"),archive);
        await Updated(archive ? "Скважина в архиве" : "Скважина восстановлена");
    }

    private async Task EditSite(Row? row)
    {
        using var form=new Editor(row is null ? "Добавить участок" : "Редактировать участок");
        var code=form.TextField("Code","Код *",row?.Text("code") ?? "",30);
        var name=form.TextField("NameField","Название *",row?.Text("name") ?? "",150);
        var location=form.TextField("Location","Местоположение",row?.Text("location") ?? "",255);
        var description=form.TextField("Description","Описание",row?.Text("description") ?? "",multiline:true);
        if (form.Run(this,()=>registry.SaveSite(row?.Int("id"),row?.Int("version") ?? 0,
            new SiteInput(Editor.Required(code),Editor.Required(name),location.Text,description.Text)))) await Updated("Участок сохранен");
    }

    private async Task ArchiveSite(Row row,bool archived)
    {
        if (!Confirm(archived ? "Архивировать участок?" : "Восстановить участок?")) return;
        await registry.ArchiveSite(row.Int("id"),row.Int("version"),archived);
        await Updated("Справочник обновлен");
    }

    private async Task Plan(int? wellId=null,DateTime? selected=null,Row? previous=null)
    {
        var wells=await registry.Lookup("wells");
        var kinds=await registry.Lookup("inspection_types");
        var staff=await registry.Lookup("specialists");
        using var form=new Editor(previous is null ? "Назначить обследование" : "Повторное обследование","Назначить");
        var well=form.Pick("Well","Скважина *",wells,previous?.Int("well_id") ?? wellId ?? 0);
        var type=form.Pick("Type","Вид обследования *",kinds,previous is null ? 1 : 3);
        var date=form.Date("Planned","Плановая дата *",selected ?? DateTime.Today);
        var person=form.Pick("Employee","Специалист *",staff,previous?.Int("specialist_id") ?? 0);
        var purpose=form.TextField("Purpose","Цель",previous is null ? "" : $"Проверка по {previous.Text("number")}",multiline:true);
        var comments=form.TextField("Comments","Предыдущие замечания или примечание",previous?.Text("remarks") ?? "",multiline:true);
        if (form.Run(this,()=>registry.Plan(new PlanInput(Editor.Choice(well),Editor.Choice(type),date.Value.Date,
            Editor.Choice(person),purpose.Text,comments.Text)))) await Updated("Обследование назначено");
    }

    private async Task Reschedule(Row row)
    {
        var staff=await registry.Lookup("specialists");
        using var form=new Editor("Перенос обследования");
        var date=form.Date("Planned","Новая плановая дата *",row.Date("planned_date"));
        var person=form.Pick("Employee","Специалист *",staff,row.Int("specialist_id"));
        var reason=form.TextField("Reason","Причина *",multiline:true);
        if (form.Run(this,()=>registry.Reschedule(row.Int("id"),row.Int("well_id"),row.Int("version"),date.Value.Date,
            Editor.Choice(person),Editor.Required(reason)))) await Updated("Обследование перенесено");
    }

    private async Task CancelInspection(Row row)
    {
        using var form=new Editor("Отмена обследования","Подтвердить отмену");
        var reason=form.TextField("Reason","Причина отмены *",multiline:true);
        if (form.Run(this,()=>registry.ChangeInspection(row.Int("id"),row.Int("well_id"),row.Int("version"),true,Editor.Required(reason))))
            await Updated("Обследование отменено");
    }

    private async Task Begin(Row row)
    {
        await registry.ChangeInspection(row.Int("id"),row.Int("well_id"),row.Int("version"),false);
        await Updated("Обследование начато");
    }

    private async Task Result(Row row,bool correct)
    {
        using var form=new Editor(correct ? "Исправить результат" : "Завершить обследование");
        var date=form.Date("Actual","Фактическая дата *",row.Date("actual_date") ?? DateTime.Today);
        var result=form.Pick("Result","Результат *",[new(1,"Норма"),new(2,"Есть замечания")],row.Text("result")=="remarks" ? 2 : 1);
        var condition=form.TextField("Condition","Описание состояния",row.Text("condition_description"),multiline:true);
        var remarks=form.TextField("Remarks","Замечания",row.Text("remarks"),multiline:true);
        var needsWork=form.Check("RequiresWork","Требуется обслуживание",row.Flag("maintenance_required"));
        var recommendations=form.TextField("Recommendations","Рекомендации",row.Text("recommendations"),multiline:true);
        var comments=form.TextField("Comments","Примечание",row.Text("comments"),multiline:true);
        var reason=correct ? form.TextField("Reason","Причина *",multiline:true) : null;
        if (form.Run(this,()=>registry.SaveResult(row.Int("id"),row.Int("well_id"),row.Int("version"),
            new ResultInput(date.Value.Date,Theme.Id(result)==2 ? "remarks" : "normal",condition.Text,remarks.Text,
                recommendations.Text,needsWork.Checked,comments.Text),correct,reason is null ? "" : Editor.Required(reason))))
            await Updated("Результат сохранен");
    }

    private async Task EditWork(Row? row,int? defaultWell=null,int? defaultInspection=null)
    {
        var canChange=row is null || user.IsManager;
        var wells=await registry.Lookup("wells",row is null);
        var types=await registry.Lookup("maintenance_types");
        var people=user.IsManager ? await registry.Lookup("employees",row is null) : [new Choice(user.Id,user.Name)];
        var inspections=await registry.Inspections();
        using var form=new Editor(row is null ? "Зарегистрировать работы" : "Редактировать работы");
        var well=form.Pick("Well","Скважина *",wells,row?.Int("well_id") ?? defaultWell ?? 0,canChange);
        List<Choice> Linked() => inspections.Where(i=>i.Int("well_id")==Theme.Id(well)).
            Select(i=>new Choice(i.Int("id"),i.Text("number")+" · "+i.DateText("planned_date"))).Prepend(new Choice(0,"Без связи")).ToList();
        var inspection=form.Pick("Inspection","Связанное обследование",Linked(),row?.OptionalId("inspection_id") ?? defaultInspection ?? 0,canChange);
        well.SelectedIndexChanged+=(_,_)=>Theme.SetChoices(inspection,Linked());
        var date=form.Date("Performed","Дата выполнения *",row?.Date("performed_date") ?? DateTime.Today,enabled:canChange);
        var kind=form.Pick("Type","Вид работ *",types,row?.Int("type_id") ?? 0,canChange);
        var worker=form.Pick("Employee","Исполнитель *",people,row?.Int("performed_by") ?? user.Id,user.IsManager);
        var description=form.TextField("Description","Описание работ *",row?.Text("description") ?? "",multiline:true);
        string[] outcomes=["resolved","partially_resolved","unresolved"];
        var result=form.Pick("Result","Результат *",outcomes.Select((code,i)=>new Choice(i+1,Labels.Maintenance(code))),
            row is null ? 1 : Array.IndexOf(outcomes,row.Text("result"))+1,canChange);
        var remarks=form.TextField("Remarks","Оставшиеся замечания",row?.Text("remaining_remarks") ?? "",multiline:true,enabled:canChange);
        var recommendations=form.TextField("Recommendations","Рекомендации",row?.Text("recommendations") ?? "",multiline:true);
        var reason=row is not null && user.IsManager ? form.TextField("Reason","Причина изменения *",multiline:true) : null;
        if (form.Run(this,()=>registry.SaveMaintenance(row?.Int("id"),row?.Int("well_id") ?? 0,row?.Int("version") ?? 0,
            new MaintenanceInput(Editor.Choice(well),Theme.Id(inspection) is >0 and var link ? link : null,Editor.Choice(kind),
                Editor.Choice(worker),date.Value.Date,Editor.Required(description),outcomes[Theme.Id(result)-1],
                remarks.Text,recommendations.Text),reason is null ? "" : Editor.Required(reason))))
            await Updated("Работы сохранены");
    }
}

