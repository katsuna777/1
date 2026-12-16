using System.Drawing.Drawing2D;
using System.Globalization;
using WellControl.Data;
using WellControl.Models;
using WellControl.Services;

namespace WellControl.Ui;

internal static class Theme
{
    public static readonly Color Ink=ColorTranslator.FromHtml("#192B40");
    public static readonly Color Muted=ColorTranslator.FromHtml("#52667B");
    public static readonly Color Navy=ColorTranslator.FromHtml("#172B42");
    public static readonly Color SideActive=ColorTranslator.FromHtml("#294A62");
    public static readonly Color Ground=ColorTranslator.FromHtml("#EFF4F7");
    public static readonly Color Line=ColorTranslator.FromHtml("#D9E3EA");
    public static readonly Color Accent=ColorTranslator.FromHtml("#087A72");
    public static readonly Color Soft=ColorTranslator.FromHtml("#E2F3EF");
    public static readonly Color Error=ColorTranslator.FromHtml("#A72F3B");
    public static readonly Color Warning=ColorTranslator.FromHtml("#805212");

    public static void Form(Form form,string title,int width,int height,int minWidth=650,int minHeight=430)
    {
        form.Text=title;
        form.Font=new Font("Segoe UI",10f);
        form.AutoScaleDimensions=new SizeF(96,96);
        form.AutoScaleMode=AutoScaleMode.Dpi;
        form.ForeColor=Ink;
        form.BackColor=Ground;
        form.StartPosition=FormStartPosition.CenterScreen;
        form.Size=new Size(width,height);
        form.MinimumSize=new Size(minWidth,minHeight);
        form.Shown+=(_,_) =>
        {
            var area=Screen.FromControl(form).WorkingArea;
            if (form.Width<=area.Width && form.Height<=area.Height) return;
            form.Size=new Size(Math.Min(form.Width,area.Width),Math.Min(form.Height,area.Height));
            form.Location=new Point(area.Left+(area.Width-form.Width)/2,area.Top+(area.Height-form.Height)/2);
        };
    }

    public static Label Label(string value,float size=10,bool bold=false,Color? color=null) =>
        new() { Text=value,AutoSize=true,Font=new Font("Segoe UI",size,bold ? FontStyle.Bold : FontStyle.Regular),
            ForeColor=color ?? Ink,Margin=new Padding(0,0,0,5) };

    public static Button Button(string id,string label,Action? action=null,bool primary=false)
    {
        var b=new Button { Name=id,Text=label,AutoSize=true,Height=34,MinimumSize=new Size(75,34),
            Margin=new Padding(0,0,7,5),Padding=new Padding(10,0,10,0),FlatStyle=FlatStyle.Flat,
            BackColor=primary ? Accent : Color.White,ForeColor=primary ? Color.White : Ink,Cursor=Cursors.Hand };
        b.FlatAppearance.BorderColor=primary ? Accent : Line;
        b.FlatAppearance.MouseOverBackColor=primary ? ColorTranslator.FromHtml("#08645E") : Soft;
        if (action is not null) b.Click+=(_,_)=>action();
        return b;
    }

    public static FlowLayoutPanel Flow() =>
        new() { Dock=DockStyle.Fill,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,WrapContents=true,Margin=Padding.Empty };

    public static TableLayoutPanel Stack(params Control[] controls)
    {
        var table=new TableLayoutPanel { Dock=DockStyle.Fill,ColumnCount=1,RowCount=controls.Length,Margin=Padding.Empty };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        for (var index=0;index<controls.Length;index++)
        {
            table.RowStyles.Add(index==controls.Length-1 ? new RowStyle(SizeType.Percent,100) : new RowStyle(SizeType.AutoSize));
            table.Controls.Add(controls[index],0,index);
        }
        return table;
    }

    public static ComboBox Select(string name,IEnumerable<Choice> items,int id=0,int width=154)
    {
        var b=new ComboBox { Name=name,DropDownStyle=ComboBoxStyle.DropDownList,Width=width,Margin=Padding.Empty,
            DropDownWidth=Math.Max(width,215),FlatStyle=FlatStyle.Flat };
        SetChoices(b,items,id);
        return b;
    }

    public static void SetChoices(ComboBox box,IEnumerable<Choice> items,int id=0)
    {
        var choices=items.ToArray();
        box.BeginUpdate();
        box.Items.Clear();
        box.Items.AddRange(choices);
        var index=Array.FindIndex(choices,item=>item.Id==id);
        box.SelectedIndex=index>=0 ? index : choices.Length>0 ? 0 : -1;
        box.EndUpdate();
    }

    public static int Id(ComboBox selection) => (selection.SelectedItem as Choice)?.Id ?? 0;
    public static string Selected(ComboBox selection) => (selection.SelectedItem as Choice)?.Name ?? "";
    public static ComboBox Filter(string key,IEnumerable<Choice> items,string all="Все",int selected=0,int width=154) =>
        Select(key,items.Prepend(new Choice(0,all)),selected,width);

    public static Control Field(string title,Control input)
    {
        var wrapper=new FlowLayoutPanel { AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,WrapContents=false,
            FlowDirection=FlowDirection.TopDown,Margin=new Padding(0,0,11,8) };
        wrapper.Controls.Add(Label(title,9,true,Muted));
        wrapper.Controls.Add(input);
        input.AccessibleName=title;
        return wrapper;
    }

    public static DataGridView Grid()
    {
        var grid=new DataGridView { Dock=DockStyle.Fill,Margin=Padding.Empty,ReadOnly=true,AllowUserToAddRows=false,
            AllowUserToDeleteRows=false,AllowUserToResizeRows=false,RowHeadersVisible=false,MultiSelect=false,
            BorderStyle=BorderStyle.FixedSingle,BackgroundColor=Color.White,GridColor=Line,
            EnableHeadersVisualStyles=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,
            CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal,ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.AutoSize,
            AutoSizeRowsMode=DataGridViewAutoSizeRowsMode.None,ShowCellToolTips=true };
        grid.RowTemplate.Height=32;
        grid.ColumnHeadersDefaultCellStyle=new DataGridViewCellStyle { BackColor=Ground,ForeColor=Muted,
            Font=new Font("Segoe UI",9,FontStyle.Bold),Padding=new Padding(5,5,5,5) };
        grid.DefaultCellStyle=new DataGridViewCellStyle { BackColor=Color.White,ForeColor=Ink,
            SelectionBackColor=Soft,SelectionForeColor=Ink,Padding=new Padding(5,0,5,0),NullValue="—" };
        grid.AlternatingRowsDefaultCellStyle.BackColor=ColorTranslator.FromHtml("#F9FBFC");
        grid.CellToolTipTextNeeded+=(_,e) =>
        {
            if (e.RowIndex>=0 && e.ColumnIndex>=0)
                e.ToolTipText=Display(grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value);
        };
        return grid;
    }

    public static string Display(object? item) => item switch
    {
        null => "—",
        DateTime date => date.ToString("dd.MM.yyyy",CultureInfo.CurrentCulture),
        bool flag => flag ? "Да" : "Нет",
        _ => Convert.ToString(item,CultureInfo.CurrentCulture) ?? ""
    };

    public static void Fill(DataGridView grid,IEnumerable<Column> columns,IEnumerable<Row> rows)
    {
        grid.SuspendLayout();
        grid.Rows.Clear();
        grid.Columns.Clear();
        var scale=grid.DeviceDpi/96d;
        foreach (var column in columns)
        {
            grid.Columns.Add(new DataGridViewTextBoxColumn { Name=column.Key,HeaderText=column.Title,
                ToolTipText=column.Title,Width=(int)(column.Width*scale),MinimumWidth=64,
                SortMode=DataGridViewColumnSortMode.Automatic,DefaultCellStyle=new DataGridViewCellStyle
                { Format=column.Key=="created_at" ? "dd.MM.yyyy HH:mm" : "dd.MM.yyyy" } });
        }
        foreach (var row in rows)
        {
            var cells=grid.Columns.Cast<DataGridViewColumn>().Select(c =>
            {
                var value=row.GetValueOrDefault(c.Name);
                return value is bool ? Display(value) : c.Name=="entity_type" ? Labels.Entity(row.Text(c.Name)) : value;
            }).ToArray();
            var view=grid.Rows[grid.Rows.Add(cells)];
            view.Tag=row;
            for (var i=0;i<view.Cells.Count;i++)
            {
                view.Cells[i].ToolTipText=Display(view.Cells[i].Value);
                if (grid.Columns[i].Name=="status")
                {
                    var color=StatusColor(row.Text("status"));
                    view.Cells[i].Style.ForeColor=color;
                    view.Cells[i].Style.SelectionForeColor=color;
                }
                if (cells[i] is not DateTime) view.Cells[i].Style.Format="";
            }
        }
        grid.ClearSelection();
        grid.CurrentCell=null;
        grid.ResumeLayout();
    }

    public static Color StatusColor(string status) => status switch
    {
        "Просрочено" or "Требует обслуживания" => Error,
        "В работе" or "Есть замечания" => Warning,
        "Исправна" or "Завершено" => Accent,
        _ => Ink
    };

    public static void Mark(Graphics surface,Rectangle bounds,Color color)
    {
        surface.SmoothingMode=SmoothingMode.AntiAlias;
        using var pen=new Pen(color,Math.Max(2,bounds.Width/30f)) { StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round };
        PointF P(float x,float y) => new(bounds.Left+bounds.Width*x/100,bounds.Top+bounds.Height*y/100);
        surface.DrawLines(pen,[P(9,88),P(42,8),P(73,88),P(9,88),P(64,68),P(23,56),P(56,44),P(31,35)]);
        surface.DrawLines(pen,[P(64,35),P(75,49),P(93,20)]);
    }
}

