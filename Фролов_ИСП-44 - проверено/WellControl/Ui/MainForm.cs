using WellControl.Data;
using WellControl.Models;
using WellControl.Services;

namespace WellControl.Ui;

internal sealed partial class MainForm : Form
{
    private readonly Workspace workspace;
    private readonly User user;
    private readonly RegistryService registry;
    private readonly Panel content=new() { Dock=DockStyle.Fill,Padding=new Padding(19,15,19,15),BackColor=Theme.Ground };
    private readonly Label feedback=Theme.Label("",9);
    private readonly Dictionary<string,Button> navigation=[];
    private string current="Home";
    private Func<Task>? refresh;
    private bool busy;
    public bool ReturnToLogin { get; private set; }
    internal Exception? LastFailure { get; private set; }

    internal MainForm(Workspace workspace)
    {
        this.workspace=workspace;
        user=workspace.Session.Current;
        registry=workspace.Registry;
        Theme.Form(this,DemoContext.ProductName,1290,790,850,530);
        var root=new TableLayoutPanel { Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,202));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        var side=new Panel { BackColor=Theme.Navy,Dock=DockStyle.Fill,Padding=new Padding(11,14,11,8),Margin=Padding.Empty };
        var menu=new FlowLayoutPanel { Dock=DockStyle.Fill,AutoScroll=true,WrapContents=false,FlowDirection=FlowDirection.TopDown,Margin=Padding.Empty };
        var caption=Theme.Label(DemoContext.ProductName,14,true,Color.White);
        caption.Dock=DockStyle.Top;
        caption.Padding=new Padding(1,0,0,15);
        side.Controls.Add(menu);
        var exit=Theme.Button("Logout","Сменить роль",() => { ReturnToLogin=true; Close(); });
        exit.Dock=DockStyle.Bottom;
        side.Controls.Add(exit);
        side.Controls.Add(caption);

        void Nav(string id,string text)
        {
            var button=Theme.Button(id,text,()=>Run(()=>Navigate(id)));
            button.AutoSize=false;
            button.Width=172;
            button.Margin=new Padding(0,0,0,5);
            button.TextAlign=ContentAlignment.MiddleLeft;
            button.ForeColor=Color.White;
            button.BackColor=Theme.Navy;
            button.FlatAppearance.BorderSize=0;
            button.FlatAppearance.MouseOverBackColor=Theme.SideActive;
            menu.Controls.Add(button);
            navigation.Add(id,button);
        }

        Nav("Home","Обзор");
        Nav("Wells","Скважины");
        Nav("Inspections","Обследования");
        Nav("Maintenance","Обслуживание");
        Nav("Schedule","График");
        if (user.IsManager)
        {
            Nav("Reports","Отчеты");
            Nav("Sites","Участки");
            Nav("Audit","Журнал действий");
        }
        Nav("Profile","О программе");

        var header=new TableLayoutPanel { Dock=DockStyle.Top,Height=53,ColumnCount=2,RowCount=1,BackColor=Color.White,
            Padding=new Padding(18,9,15,5),Margin=Padding.Empty };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,45));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,55));
        var demo=Theme.Label("Демонстрационный режим",9,true,Theme.Accent);
        demo.BackColor=Theme.Soft;
        demo.Padding=new Padding(8,5,8,4);
        var person=new Label { Text=$"{user.Name} · {user.RoleName}",Dock=DockStyle.Fill,AutoEllipsis=true,
            TextAlign=ContentAlignment.MiddleRight,ForeColor=Theme.Muted,Margin=Padding.Empty };
        header.Controls.Add(demo,0,0);
        header.Controls.Add(person,1,0);
        var view=new Panel { Dock=DockStyle.Fill,Margin=Padding.Empty,BackColor=Theme.Ground };
        feedback.Dock=DockStyle.Bottom;
        feedback.Padding=new Padding(19,0,16,5);
        feedback.Visible=false;
        view.Controls.Add(content);
        view.Controls.Add(feedback);
        view.Controls.Add(header);
        root.Controls.Add(side,0,0);
        root.Controls.Add(view,1,0);
        Controls.Add(root);
        Shown+=(_,_)=>Run(()=>Navigate("Home"));
        FormClosing+=(_,e)=>e.Cancel=busy;
    }

    private async void Run(Func<Task> action)
    {
        if (busy) return;
        busy=true;
        LastFailure=null;
        UseWaitCursor=true;
        feedback.Visible=false;
        try { await action(); }
        catch(Exception ex) { LastFailure=ex; Status(Errors.Message(ex),true); }
        finally { UseWaitCursor=false; busy=false; }
    }

    private void Status(string text,bool error=false)
    {
        feedback.Text=text;
        feedback.ForeColor=error ? Theme.Error : Theme.Accent;
        feedback.Visible=true;
    }

    private async Task Navigate(string page)
    {
        current=page;
        refresh=null;
        foreach (var (id,button) in navigation) button.BackColor=id==page ? Theme.SideActive : Theme.Navy;
        var panel=page switch
        {
            "Home" => await Dashboard(),
            "Wells" => await Wells(),
            "Inspections" => await Inspections(),
            "Maintenance" => await Maintenance(),
            "Schedule" => await Schedule(),
            "Reports" => await Reports(),
            "Sites" => await Sites(),
            "Audit" => await Audit(),
            "Profile" => Profile(),
            _ => throw new ArgumentOutOfRangeException(nameof(page))
        };
        panel.Dock=DockStyle.Fill;
        while (content.Controls.Count>0) content.Controls[0].Dispose();
        content.Controls.Add(panel);
    }

    private async Task Updated(string message)
    {
        if (refresh is { } update) await update();
        else await Navigate(current);
        Status(message);
    }

    private bool Confirm(string message) => MessageBox.Show(this,message,DemoContext.ProductName,MessageBoxButtons.YesNo,
        MessageBoxIcon.Question) == DialogResult.Yes;

    internal Control View => content.Controls[0];
    internal Workspace ActiveWorkspace => workspace;
}

