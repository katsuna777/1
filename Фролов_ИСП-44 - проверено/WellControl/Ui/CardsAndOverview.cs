using WellControl.Data;
using WellControl.Services;

namespace WellControl.Ui;

internal sealed partial class MainForm
{
    private async Task<Control> Dashboard()
    {
        var wells=await registry.Wells();
        var inspections=await registry.Inspections();
        var assigned=inspections.Where(r=>(user.IsManager || r.Int("specialist_id")==user.Id) &&
            Rules.IsOpen(r.Int("status_id"))).OrderBy(r=>r.Date("planned_date")).ThenBy(r=>r.Int("id")).ToList();
        var stats=Theme.Flow();
        stats.Margin=new Padding(0,0,0,13);
        void Stat(string label,int value,Color color)
        {
            var card=new FlowLayoutPanel { BackColor=Color.White,Width=172,Height=76,FlowDirection=FlowDirection.TopDown,
                Padding=new Padding(12,7,6,6),Margin=new Padding(0,0,9,7),WrapContents=false };
            card.Controls.Add(Theme.Label(value.ToString(),21,true,color));
            card.Controls.Add(Theme.Label(label,9,false,Theme.Muted));
            stats.Controls.Add(card);
        }
        Stat(user.IsManager ? "Активные скважины" : "Мои назначения",
            user.IsManager ? wells.Count(r=>!r.Flag("is_archived")) : assigned.Count,Theme.Accent);
        Stat("Обследования сегодня",assigned.Count(r=>r.Int("days")==0),Theme.Ink);
        Stat("Просроченные",assigned.Count(r=>r.Int("days")<0),Theme.Error);
        Stat("Требуют обслуживания",wells.Count(r=>!r.Flag("is_archived") && r.Int("status_id")==Rules.RequiresMaintenance),Theme.Warning);
        var page=new RecordsPage("Обзор",DateTime.Today.ToString("dddd, d MMMM yyyy"),
            InspectionColumns,r=>InspectionCard(r),stats,Theme.Label("Открытые обследования",12,true));
        page.AddAction("TodaySchedule","Открыть график",()=>Run(()=>Navigate("Schedule")),true);
        page.AddAction("Refresh","Обновить",()=>Run(()=>Navigate("Home")));
        page.ShowRows(assigned);
        return page;
    }

    private Control Profile()
    {
        var path=new TextBox { ReadOnly=true,Text=workspace.ConnectionInfo,Dock=DockStyle.Top,Margin=new Padding(0,6,0,6) };
        var body=new Panel { Dock=DockStyle.Fill,BackColor=Color.White,Padding=new Padding(14) };
        body.Controls.Add(path);
        var labels=new FlowLayoutPanel { Dock=DockStyle.Top,FlowDirection=FlowDirection.TopDown,AutoSize=true,WrapContents=false };
        labels.Controls.Add(Theme.Label(DemoContext.ProductName,16,true));
        labels.Controls.Add(Theme.Label("Учебный проект · Даниил Фролов",11));
        labels.Controls.Add(Theme.Label($"{user.Name} · {user.RoleName}",10,false,Theme.Muted));
        labels.Controls.Add(Theme.Label("Серверная СУБД MySQL 8.0",10,true));
        body.Controls.Add(labels);
        return Theme.Stack(Theme.Label("О программе",21,true),body);
    }

    private Form Details(string title)
    {
        var dialog=new Form();
        Theme.Form(dialog,DemoContext.ProductName+" · "+title,825,620,515,400);
        dialog.StartPosition=FormStartPosition.CenterParent;
        dialog.ShowInTaskbar=false;
        dialog.Padding=new Padding(17);
        return dialog;
    }

    private static Control Facts(params (string Label,string Value)[] items)
    {
        var grid=new TableLayoutPanel { Dock=DockStyle.Top,AutoSize=true,ColumnCount=2,Padding=new Padding(9) };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,182));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        for (var index=0;index<items.Length;index++)
        {
            var (key,value)=items[index];
            var display=Theme.Label(string.IsNullOrWhiteSpace(value) ? "—" : value);
            display.Margin=new Padding(0,0,6,9);
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            grid.Controls.Add(Theme.Label(key,9,false,Theme.Muted),0,index);
            grid.Controls.Add(display,1,index);
        }
        var scroller=new Panel { Dock=DockStyle.Fill,AutoScroll=true,BackColor=Color.White };
        scroller.Controls.Add(grid);
        scroller.Resize+=(_,_) =>
        {
            foreach(var value in grid.Controls.Cast<Control>().Where(c=>grid.GetColumn(c)==1))
                value.MaximumSize=new Size(Math.Max(100,scroller.ClientSize.Width-220),0);
        };
        return scroller;
    }

    private void Detail(string title,params (string Label,string Value)[] facts)
    {
        using var dialog=Details(title);
        var close=Theme.Button("CloseCard","Закрыть",()=>dialog.Close());
        var actions=Theme.Flow();
        actions.Controls.Add(close);
        dialog.CancelButton=close;
        dialog.Controls.Add(Theme.Stack(Theme.Label(title,17,true),actions,Facts(facts)));
        dialog.ShowDialog(this);
    }

    private async Task WellCard(Row selected)
    {
        var id=selected.Int("id");
        var well=(await registry.Wells(id)).Single();
        var inspections=await registry.Inspections(id);
        var works=await registry.Maintenance(id);
        var log=await registry.Audit(id);
        using var dialog=Details(well.Text("well_number"));
        var tabs=new TabControl { Dock=DockStyle.Fill,Name="WellTabs",Padding=new Point(12,6) };
        void Add(string name,Control panel)
        {
            var tab=new TabPage(name) { Padding=new Padding(8) };
            tab.Controls.Add(panel);
            tabs.TabPages.Add(tab);
        }
        Add("Сведения",Facts(("Номер",well.Text("well_number")),("Наименование",well.Text("name")),("Участок",well.Text("site")),
            ("Тип",well.Text("type")),("Состояние",well.Text("status")),("Местоположение",well.Text("location")),
            ("Глубина, м",well.Text("depth")),("Дата ввода",well.DateText("commissioning_date")),
            ("Последнее обследование",well.DateText("last_date")),("Плановое обследование",well.DateText("next_date")),
            ("Рекомендуемый срок",well.DateText("recommended")),("Описание",well.Text("description"))));
        Add("Обследования",History(InspectionColumns,inspections,InspectionCard));
        Add("Обслуживание",History(WorkColumns,works,WorkCard));
        Add("История",History(AuditColumns,log,AuditCard));
        var buttons=Theme.Flow();
        Func<Task>? follow=null;
        if (!well.Flag("is_archived"))
        {
            if (user.IsManager)
                buttons.Controls.Add(Theme.Button("PlanFromWell","Назначить обследование",() =>
                { follow=()=>Plan(id); dialog.Close(); },true));
            buttons.Controls.Add(Theme.Button("WorkFromWell","Записать обслуживание",() =>
            { follow=()=>EditWork(null,id); dialog.Close(); }));
        }
        var close=Theme.Button("CloseCard","Закрыть",()=>dialog.Close());
        buttons.Controls.Add(close);
        dialog.CancelButton=close;
        dialog.Controls.Add(Theme.Stack(Theme.Label($"{well.Text("well_number")} · {well.Text("name")}",17,true),buttons,tabs));
        dialog.ShowDialog(this);
        if (follow is not null) await follow();
    }

    private static Control History(Column[] columns,List<Row> items,Action<Row> open)
    {
        if (items.Count==0) return Theme.Label("Записи отсутствуют",10,false,Theme.Muted);
        var table=Theme.Grid();
        Theme.Fill(table,columns,items);
        table.CellDoubleClick+=(_,e)=>{ if(e.RowIndex>=0 && table.Rows[e.RowIndex].Tag is Row row) open(row); };
        return table;
    }

    private void InspectionCard(Row r) => Detail(r.Text("number"),("Скважина",r.Text("well")),("Участок",r.Text("site")),
        ("Статус",r.Text("status")),("Вид",r.Text("type")),("Плановая дата",r.DateText("planned_date")),
        ("Фактическая дата",r.DateText("actual_date")),("Специалист",r.Text("specialist")),("Результат",r.Text("result_name")),
        ("Цель",r.Text("purpose")),("Описание",r.Text("condition_description")),("Замечания",r.Text("remarks")),
        ("Рекомендации",r.Text("recommendations")),("Причина отмены",r.Text("cancellation_reason")),("Примечание",r.Text("comments")));

    private void WorkCard(Row r) => Detail(r.Text("number"),("Скважина",r.Text("well")),("Дата",r.DateText("performed_date")),
        ("Исполнитель",r.Text("employee")),("Результат",r.Text("result_name")),("Описание",r.Text("description")),
        ("Оставшиеся замечания",r.Text("remaining_remarks")),("Рекомендации",r.Text("recommendations")));

    private void AuditCard(Row r) => Detail(r.Text("action"),("Пользователь",r.Text("employee")),
        ("Дата",r.Date("created_at")?.ToString("dd.MM.yyyy HH:mm") ?? ""),("Объект",LabelsName(r)),
        ("Описание",r.Text("description")),("До изменения",r.Text("old_values")),("После изменения",r.Text("new_values")));

    private static string LabelsName(Row r) => Models.Labels.Entity(r.Text("entity_type"));
}

