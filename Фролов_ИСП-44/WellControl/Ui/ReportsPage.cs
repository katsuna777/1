using WellControl.Models;
using WellControl.Services;

namespace WellControl.Ui;

internal sealed partial class MainForm
{
    internal Report? CurrentReport { get; private set; }

    internal Task ExportCurrent(string path) => CurrentReport is { } report
        ? workspace.Reports.Export(report,path) : throw new RuleException("Сначала сформируйте отчет.");

    private async Task<Control> Reports()
    {
        Rules.Manager(user);
        CurrentReport=null;
        var sites=await registry.Lookup("sites",false);
        var staff=await registry.Lookup("specialists",false);
        var employees=await registry.Lookup("employees",false);
        var page=new RecordsPage("Отчеты","Сформируйте выборку и сохраните ее в Excel",[]);
        var type=Theme.Select("ReportType",Enum.GetValues<ReportKind>().Select(kind=>new Choice((int)kind,ReportService.Name(kind))),width:210);
        var area=Theme.Filter("ReportSite",sites,width:145);
        var person=Theme.Filter("ReportEmployee",staff,width:159);
        DateTimePicker Date(string id,DateTime date) => new() { Name=id,Width=126,ShowCheckBox=true,Checked=true,
            Format=DateTimePickerFormat.Custom,CustomFormat="dd.MM.yyyy",Value=date,Margin=Padding.Empty };
        var from=Date("ReportFrom",new DateTime(DateTime.Today.Year,DateTime.Today.Month,1));
        var to=Date("ReportTo",DateTime.Today);
        page.AddFilter("Вид отчета",type);
        page.AddFilter("Участок",area);
        page.AddFilter("Начало",from);
        page.AddFilter("Конец",to);
        page.AddFilter("Сотрудник",person);
        var export=page.AddAction("Export","Экспорт в Excel",()=>Run(Export));
        var generate=page.AddAction("Generate","Сформировать",()=>Run(Generate),true);
        page.Actions.Controls.SetChildIndex(generate,0);
        page.AddAction("Reset","Сбросить",() =>
        {
            type.SelectedIndex=area.SelectedIndex=person.SelectedIndex=0;
            from.Checked=to.Checked=true;
            from.Value=new DateTime(DateTime.Today.Year,DateTime.Today.Month,1);
            to.Value=DateTime.Today;
            Clear();
        });
        void Clear()
        {
            CurrentReport=null;
            export.Enabled=false;
            page.ShowRows([],"Отчет еще не сформирован");
        }
        void ApplyType()
        {
            var kind=(ReportKind)Theme.Id(type);
            from.Parent!.Visible=to.Parent!.Visible=ReportService.HasPeriod(kind);
            person.Parent!.Visible=ReportService.HasEmployee(kind);
            Theme.SetChoices(person,(kind==ReportKind.Maintenance ? employees : staff).Prepend(new Choice(0,"Все")));
            Clear();
        }
        async Task Generate()
        {
            var kind=(ReportKind)Theme.Id(type);
            var report=await workspace.Reports.Generate(new ReportFilter(kind,
                from.Checked ? from.Value.Date : null,to.Checked ? to.Value.Date : null,
                Theme.Id(area) is >0 and var site ? site : null,Theme.Id(person) is >0 and var employee ? employee : null),
                Theme.Selected(area),Theme.Selected(person));
            page.ShowRows([],report.Total+" · "+report.Parameters+(report.Rows.Count==0 ? " · Записи не найдены" : ""));
            Theme.Fill(page.Table,report.Columns,report.Rows);
            CurrentReport=report;
            export.Enabled=true;
        }
        async Task Export()
        {
            if (CurrentReport is not { } report) return;
            using var dialog=new SaveFileDialog { Filter="Книга Excel (*.xlsx)|*.xlsx",DefaultExt="xlsx",AddExtension=true,
                FileName=$"{DemoContext.ProductName} — {report.Name}.xlsx",Title="Сохранить отчет" };
            if (dialog.ShowDialog(this)!=DialogResult.OK) return;
            await ExportCurrent(dialog.FileName);
            Status("Файл Excel сохранен");
        }
        type.SelectedIndexChanged+=(_,_)=>ApplyType();
        area.SelectedIndexChanged+=(_,_)=>Clear();
        person.SelectedIndexChanged+=(_,_)=>Clear();
        from.ValueChanged+=(_,_)=>Clear();
        to.ValueChanged+=(_,_)=>Clear();
        ApplyType();
        return page;
    }
}

