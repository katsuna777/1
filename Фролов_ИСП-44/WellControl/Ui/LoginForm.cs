using WellControl.Services;

namespace WellControl.Ui;

internal sealed partial class LoginForm : Form
{
    public Workspace? Workspace { get; private set; }
    internal Exception? SignInFailure { get; private set; }

    public LoginForm(DemoContext context)
    {
        Theme.Form(this,DemoContext.ProductName+" · Вход",920,485,670,400);
        var layout=new TableLayoutPanel { Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,45));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,55));
        var brand=new TableLayoutPanel { Dock=DockStyle.Fill,BackColor=Theme.Navy,Padding=new Padding(30,28,30,20),RowCount=4,ColumnCount=1 };
        brand.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        brand.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        brand.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        brand.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        brand.Controls.Add(Theme.Label(DemoContext.ProductName,23,true,Color.White),0,0);
        var tagline=Theme.Label("Учет обследований и обслуживания",11,false,ColorTranslator.FromHtml("#C9D9E4"));
        brand.Controls.Add(tagline,0,1);
        var canvas=new Panel { Dock=DockStyle.Fill,Margin=new Padding(0,10,0,4) };
        canvas.Paint+=(_,e) =>
        {
            var side=Math.Max(0,Math.Min(178,Math.Min(canvas.ClientSize.Width,canvas.ClientSize.Height)-18));
            if (side>10) Theme.Mark(e.Graphics,new Rectangle((canvas.ClientSize.Width-side)/2,
                (canvas.ClientSize.Height-side)/2,side,side),ColorTranslator.FromHtml("#81C6BC"));
        };
        brand.Controls.Add(canvas,0,2);
        brand.Controls.Add(Theme.Label("Учебный проект · Даниил Фролов",9,false,ColorTranslator.FromHtml("#C9D9E4")),0,3);

        var scroll=new Panel { Dock=DockStyle.Fill,AutoScroll=true,BackColor=Color.White,Padding=new Padding(29,30,24,16),Margin=Padding.Empty };
        var body=new FlowLayoutPanel { Dock=DockStyle.Top,FlowDirection=FlowDirection.TopDown,WrapContents=false,
            AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Margin=Padding.Empty };
        body.Controls.Add(Theme.Label("Демонстрационный режим",18,true));
        var help=Theme.Label("Выберите роль. Учебные данные сохраняются на этом компьютере.",10,false,Theme.Muted);
        help.Margin=new Padding(0,7,0,16);
        body.Controls.Add(help);
        var error=Theme.Label("",10,false,Theme.Error);
        var manager=Theme.Button("ManagerLogin","Войти как руководитель",primary:true);
        var specialist=Theme.Button("SpecialistLogin","Войти как специалист");
        manager.Click+=async (_,_)=>await Enter(true);
        specialist.Click+=async (_,_)=>await Enter(false);
        foreach (var button in new[] { manager,specialist })
        {
            button.Margin=new Padding(0,0,0,9);
            body.Controls.Add(button);
        }
        body.Controls.Add(error);
        scroll.Controls.Add(body);
        scroll.Resize+=(_,_) => SizeContent();
        SizeContent();

        void SizeContent()
        {
            var width=Math.Max(170,scroll.ClientSize.Width-scroll.Padding.Horizontal-20);
            foreach (var item in body.Controls.OfType<Label>()) item.MaximumSize=new Size(width,0);
            manager.MinimumSize=new Size(width,38);
            specialist.MinimumSize=new Size(width,38);
        }

        async Task Enter(bool isManager)
        {
            manager.Enabled=specialist.Enabled=false;
            error.Text="";
            SignInFailure=null;
            try
            {
                Workspace=await context.SignIn(isManager);
                DialogResult=DialogResult.OK;
            }
            catch(Exception ex) { SignInFailure=ex; error.Text=Errors.Message(ex); }
            finally { manager.Enabled=specialist.Enabled=true; }
        }

        layout.Controls.Add(brand,0,0);
        layout.Controls.Add(scroll,1,0);
        Controls.Add(layout);
    }
}

