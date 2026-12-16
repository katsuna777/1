using WellControl.Data;
using WellControl.Services;

namespace WellControl.Ui;

internal sealed class RecordsPage : UserControl
{
    private readonly IReadOnlyList<Column> columns;
    private readonly Label summary=Theme.Label("",9,false,Theme.Muted);
    public FlowLayoutPanel Filters { get; }=Theme.Flow();
    public FlowLayoutPanel Actions { get; }=Theme.Flow();
    public DataGridView Table { get; }=Theme.Grid();
    public Row? Selected => Table.CurrentRow?.Tag as Row;

    public RecordsPage(string title,string description,IReadOnlyList<Column> columns,Action<Row>? open=null,
        params Control[] beforeTable)
    {
        this.columns=columns;
        Dock=DockStyle.Fill;
        var heading=Theme.Label(title,21,true);
        var intro=Theme.Label(description,10,false,Theme.Muted);
        intro.Margin=new Padding(0,0,0,13);
        summary.Margin=new Padding(0,3,0,7);
        Controls.Add(Theme.Stack([heading,intro,Filters,Actions,..beforeTable,summary,Table]));
        Resize+=(_,_) =>
        {
            foreach (var panel in new[] { Filters,Actions }) panel.MaximumSize=new Size(Math.Max(0,ClientSize.Width),0);
            intro.MaximumSize=new Size(Math.Max(0,ClientSize.Width),0);
        };
        if (open is null) return;
        Table.CellDoubleClick+=(_,e) => { if (e.RowIndex>=0 && Table.Rows[e.RowIndex].Tag is Row row) open(row); };
        Table.KeyDown+=(_,e) => { if (e.KeyCode==Keys.Enter && Selected is { } row) { e.SuppressKeyPress=true; open(row); } };
    }

    public void ShowRows(IEnumerable<Row> items,string? description=null)
    {
        var selection=Selected?.GetValueOrDefault("id");
        var rows=items.ToList();
        Theme.Fill(Table,columns,rows);
        if (selection is not null && Table.Rows.Cast<DataGridViewRow>().FirstOrDefault(row =>
            Equals(((Row)row.Tag!).GetValueOrDefault("id"),selection)) is { } selected)
        {
            Table.CurrentCell=selected.Cells[0];
            selected.Selected=true;
        }
        summary.Text=description ?? (rows.Count==0 ? "Записи не найдены" : $"Записей: {rows.Count}");
    }

    public Button AddAction(string id,string title,Action click,bool primary=false,Predicate<Row>? allowed=null)
    {
        var button=Theme.Button(id,title,click,primary);
        if (allowed is not null)
        {
            void Update() => button.Enabled=Selected is { } row && allowed(row);
            Table.SelectionChanged+=(_,_)=>Update();
            Table.CurrentCellChanged+=(_,_)=>Update();
            Update();
        }
        Actions.Controls.Add(button);
        return button;
    }

    public void AddFilter(string title,Control control) => Filters.Controls.Add(Theme.Field(title,control));
}

