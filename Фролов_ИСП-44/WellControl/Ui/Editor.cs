using System.Globalization;
using WellControl.Models;
using WellControl.Services;

namespace WellControl.Ui;

internal sealed class Editor : Form
{
    private readonly TableLayoutPanel fields=new() { Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,ColumnCount=1,Margin=Padding.Empty };
    private readonly Label message=Theme.Label("",9,false,Theme.Error);
    private Func<Task>? save;
    public string ErrorText => message.Text;

    public Editor(string title,string button="Сохранить")
    {
        Theme.Form(this,DemoContext.ProductName+" · "+title,620,640,475,410);
        StartPosition=FormStartPosition.CenterParent;
        ShowInTaskbar=false;
        Padding=new Padding(19,15,19,15);
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        var scroller=new Panel { Dock=DockStyle.Fill,AutoScroll=true,BackColor=Color.White,Padding=new Padding(12),Margin=new Padding(0,0,0,8) };
        scroller.Controls.Add(fields);
        var buttons=Theme.Flow();
        var ok=Theme.Button("Save",button,async () => await Submit(),true);
        var cancel=Theme.Button("Cancel","Закрыть",()=>Close());
        AcceptButton=ok;
        CancelButton=cancel;
        cancel.DialogResult=DialogResult.Cancel;
        buttons.Controls.Add(ok);
        buttons.Controls.Add(cancel);
        var root=Theme.Stack(Theme.Label(title,17,true),Theme.Label("Обязательные поля помечены *",9,false,Theme.Muted),
            scroller,message,buttons);
        root.RowStyles[2]=new RowStyle(SizeType.Percent,100);
        root.RowStyles[4]=new RowStyle(SizeType.AutoSize);
        Controls.Add(root);
        Resize+=(_,_)=>message.MaximumSize=new Size(Math.Max(0,ClientSize.Width-Padding.Horizontal),0);
    }

    public bool Run(IWin32Window owner,Func<Task> operation)
    {
        save=operation;
        return ShowDialog(owner)==DialogResult.OK;
    }

    private async Task Submit()
    {
        if (save is null || AcceptButton is not Button button) return;
        button.Enabled=false;
        message.Text="";
        try { await save(); DialogResult=DialogResult.OK; }
        catch(Exception ex) { message.Text=Errors.Message(ex); }
        finally { button.Enabled=true; }
    }

    private T Field<T>(string caption,T field) where T:Control
    {
        fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        fields.Controls.Add(Theme.Label(caption,9,true),0,fields.RowCount++);
        field.Anchor=AnchorStyles.Left|AnchorStyles.Right;
        field.Margin=new Padding(0,0,5,10);
        field.AccessibleName=caption;
        fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        fields.Controls.Add(field,0,fields.RowCount++);
        return field;
    }

    public TextBox TextField(string id,string title,string text="",int max=8000,bool multiline=false,bool enabled=true) =>
        Field(title,new TextBox { Name=id,Text=text,MaxLength=max,Multiline=multiline,Height=multiline ? 58 : 25,
            ScrollBars=multiline ? ScrollBars.Vertical : ScrollBars.None,ReadOnly=!enabled });

    public DateTimePicker Date(string id,string title,DateTime? value,bool optional=false,bool enabled=true) =>
        Field(title,new DateTimePicker { Name=id,ShowCheckBox=optional,Value=value ?? DateTime.Today,
            Checked=value is not null || !optional,Format=DateTimePickerFormat.Custom,CustomFormat="dd.MM.yyyy",Enabled=enabled });

    public ComboBox Pick(string id,string title,IEnumerable<Choice> options,int selected=0,bool enabled=true)
    {
        var box=Theme.Select(id,options,selected);
        box.Enabled=enabled;
        return Field(title,box);
    }

    public CheckBox Check(string id,string title,bool value) => Field("",new CheckBox { Name=id,Text=title,Checked=value,AutoSize=true });

    public static string Required(TextBox box)
    {
        if (!string.IsNullOrWhiteSpace(box.Text)) return box.Text.Trim();
        box.Focus();
        throw new RuleException($"Заполните поле «{box.AccessibleName?.TrimEnd(' ','*')}».");
    }

    public static int Choice(ComboBox box)
    {
        var selected=Theme.Id(box);
        if (selected!=0) return selected;
        box.Focus();
        throw new RuleException($"Выберите значение поля «{box.AccessibleName?.TrimEnd(' ','*')}».");
    }

    public static decimal? ReadDepth(TextBox input)
    {
        if (string.IsNullOrWhiteSpace(input.Text)) return null;
        if (decimal.TryParse(input.Text,NumberStyles.AllowDecimalPoint|NumberStyles.AllowLeadingSign,
            CultureInfo.CurrentCulture,out var number) && number>=0) return number;
        input.Focus();
        throw new RuleException("Укажите допустимую неотрицательную глубину.");
    }
}

