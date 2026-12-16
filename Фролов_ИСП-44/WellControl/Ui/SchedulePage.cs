using WellControl.Data;
using WellControl.Models;
using WellControl.Services;

namespace WellControl.Ui;

internal sealed partial class MainForm
{
    private async Task<Control> Schedule()
    {
        var kind=Theme.Select("Period",[new(1,"Месяц"),new(2,"Выбранный день"),new(3,"Сегодня"),new(4,"Ближайшие 7 дней"),
            new(5,"Ближайшие 30 дней"),new(6,"Просрочено")],1,160);
        var site=Theme.Filter("Site",await registry.Lookup("sites",false));
        var person=Theme.Filter("Employee",await registry.Lookup("specialists",false),selected:user.IsManager ? 0 : user.Id);
        var display=Theme.Select("Display",[new(1,"Календарь и список"),new(2,"Список")],1,150);
        var selected=DateTime.Today;
        var range=Theme.Label("",10,true);
        range.Name="EffectivePeriod";
        range.Margin=new Padding(0,3,0,6);
        var calendar=new Panel { Name="Calendar",Dock=DockStyle.Fill,Margin=new Padding(0,0,0,8),Height=149,BackColor=Color.White };
        List<Row> source=[];
        var page=new RecordsPage("График обследований","Выберите срок, участок и ответственного",InspectionColumns,
            InspectionCard,range,calendar);
        page.AddFilter("Период",kind);
        page.AddFilter("Участок",site);
        page.AddFilter("Специалист",person);
        page.AddFilter("Отображение",display);
        page.AddAction("PreviousMonth","‹ Месяц",()=>Move(-1));
        page.AddAction("NextMonth","Месяц ›",()=>Move(1));
        page.AddAction("Today","Сегодня",() => Pick(DateTime.Today,ScheduleKind.Today));
        page.AddAction("OpenScheduled","Подробнее",()=>InspectionCard(page.Selected!),allowed:_=>true);
        if (user.IsManager)
            page.AddAction("PlanForDate","Назначить обследование",()=>Run(()=>Plan(selected:selected<DateTime.Today ? DateTime.Today : selected)),true);

        void Apply()
        {
            var cycle=SchedulePeriod.Choose((ScheduleKind)Theme.Id(kind),selected,DateTime.Today);
            var matches=source.Where(r=>Chosen(r,site,"site_id") && Chosen(r,person,"specialist_id") && cycle.Includes(r)).
                OrderBy(r=>r.Date("planned_date")).ThenBy(r=>r.Int("id")).ToList();
            range.Text=(cycle.First is null ? "Просроченные обследования · " : "")+cycle.Caption;
            var draw=Theme.Id(display)==1 && cycle.First.HasValue;
            calendar.Visible=draw;
            while(calendar.Controls.Count>0) calendar.Controls[0].Dispose();
            if (draw && cycle.First is { } first)
                calendar.Controls.Add(Calendar(first,cycle.Last,selected,matches,day=>Pick(day,ScheduleKind.Day),calendar));
            page.ShowRows(matches);
        }

        void Pick(DateTime date,ScheduleKind mode)
        {
            selected=date.Date;
            var index=(int)mode-1;
            if (kind.SelectedIndex==index) Apply();
            else kind.SelectedIndex=index;
        }

        void Move(int offset) =>
            Pick(new DateTime(selected.Year,selected.Month,1).AddMonths(offset),ScheduleKind.Month);

        kind.SelectedIndexChanged+=(_,_) =>
        {
            if ((ScheduleKind)Theme.Id(kind) is ScheduleKind.Today or ScheduleKind.Week or ScheduleKind.ThirtyDays)
                selected=DateTime.Today;
            Apply();
        };
        foreach (var filter in new[] { site,person,display }) filter.SelectedIndexChanged+=(_,_)=>Apply();
        refresh=async () => { source=await registry.Inspections(); Apply(); };
        await refresh();
        return page;
    }

    private static TableLayoutPanel Calendar(DateTime first,DateTime last,DateTime selected,
        List<Row> items,Action<DateTime> open,Panel host)
    {
        var dates=items.ToLookup(r=>r.Date("planned_date"));
        var offset=((int)first.DayOfWeek+6)%7;
        var days=(last-first).Days+1;
        var weeks=(days+offset+6)/7;
        var table=new TableLayoutPanel { Dock=DockStyle.Fill,ColumnCount=7,RowCount=weeks+1,
            Padding=new Padding(3),Margin=Padding.Empty,BackColor=Color.White };
        host.Height=(int)((21+weeks*25)*host.DeviceDpi/96d);
        for (var i=0;i<7;i++) table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/7));
        for (var i=0;i<=weeks;i++) table.RowStyles.Add(new RowStyle(SizeType.Percent,100f/(weeks+1)));
        var names=new[] { "Пн","Вт","Ср","Чт","Пт","Сб","Вс" };
        for (var i=0;i<7;i++)
        {
            var title=Theme.Label(names[i],8,false,Theme.Muted);
            title.Dock=DockStyle.Fill;
            title.TextAlign=ContentAlignment.MiddleCenter;
            table.Controls.Add(title,i,0);
        }
        var tip=new ToolTip();
        table.Disposed+=(_,_)=>tip.Dispose();
        for (var number=0;number<days;number++)
        {
            var day=first.AddDays(number);
            var records=dates[day].ToList();
            var label=records.Count==0 ? day.ToString("dd.MM") : $"{day:dd.MM} · {records.Count}";
            var cell=new Button { Name=$"Day{day:yyyyMMdd}",Text=label,Dock=DockStyle.Fill,Margin=new Padding(2,1,2,1),
                ForeColor=records.Any(r=>r.Text("status")=="Просрочено") ? Theme.Error : Theme.Ink,
                BackColor=day==selected ? Theme.Soft : Color.White,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,
                Font=new Font("Segoe UI",8f),TabStop=false };
            cell.FlatAppearance.BorderColor=Theme.Line;
            cell.AccessibleName=$"{day:dd.MM.yyyy}. Обследований: {records.Count}";
            tip.SetToolTip(cell,string.Join(Environment.NewLine,records.Select(r=>$"{r.Text("well")} · {r.Text("status")}")));
            cell.Click+=(_,_)=>open(day);
            var slot=offset+number;
            table.Controls.Add(cell,slot%7,slot/7+1);
        }
        return table;
    }
}

