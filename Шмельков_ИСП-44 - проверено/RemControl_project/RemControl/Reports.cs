using System.Data;
using ClosedXML.Excel;

namespace RemControl;
public record Report(string Title, string Conditions, string Author, DataTable Rows, DateTime Created);
public static class Reporting
{
    public static readonly string[] Titles = ["Реестр производственного оборудования", "График ремонтных работ", "Выполненные ремонты", "Техническое обслуживание", "Просроченные работы", "Эффективность выполнения графика", "Состояние оборудования по цехам", "Работа механиков"];
    public static Report Build(Workflow w, int type, DateTime a, DateTime b, string shop = "", string work = "", string person = "")
    {
        Workflow.Need(w.Chief, "Отчеты доступны главному механику.");
        bool period = type is 1 or 2 or 3 or 5 or 7;
        Workflow.Need(!period || a <= b, "Начало периода позже окончания.");
        var table = new DataTable("Данные");
        void Columns(params (string, Type)[] columns)
        {
            foreach (var (name, t) in columns)
                table.Columns.Add(name, t);
        }

        var str = typeof(string);
        var num = typeof(int);
        var date = typeof(DateTime);
        var ms = w.Machines.Where(m => !m.Archived || type is not (0 or 6)).Where(m => shop == "" || w.Shops.Single(x => x.Id == m.ShopId).Name == shop).ToDictionary(x => x.Id);
        var js = w.Jobs.Where(j => ms.ContainsKey(j.MachineId) && (work == "" || work == j.Type) && (person == "" || w.People.Single(x => x.Id == j.PersonId).Name == person)).ToList();
        bool Between(DateTime? t) => t?.Date >= a.Date && t?.Date <= b.Date;
        string Shop(int id) => w.Shops.Single(s => s.Id == id).Name;
        if (type == 0)
        {
            Columns(("Номер", str), ("Оборудование", str), ("Категория", str), ("Цех", str), ("Состояние", str), ("Ближайшая работа", date));
            foreach (var m in ms.Values)
                table.Rows.Add(m.Number, m.Name, m.Category, Shop(m.ShopId), m.State, js.Where(j => m.Id == j.MachineId && j.Scheduled && j.End.Date >= DateTime.Today).Min(j => (DateTime?)j.Start));
        }
        else if (type == 6)
        {
            Columns(("Цех", str), ("Всего", num));
            foreach (var s in Ref.States)
                table.Columns.Add(s, num);
            foreach (var s in w.Shops.Where(s => shop == "" || s.Name == shop))
            {
                var machines = ms.Values.Where(m => m.ShopId == s.Id).ToList();
                table.Rows.Add(new object[] { s.Name, machines.Count }.Concat(Ref.States.Select(st => (object)machines.Count(m => m.State == st))).ToArray());
            }
        }
        else if (type == 5)
        {
            Columns(("План со сроком в периоде", num), ("В срок", num), ("С опозданием", num), ("Просрочено", num), ("Выполнение в срок", str));
            var due = js.Where(j => (j.Scheduled || j.Status == Ref.Done) && Between(j.End)).ToList();
            int on = due.Count(j => j.Finished?.Date <= j.End.Date), late = due.Count(j => j.Finished?.Date > j.End.Date), over = due.Count(j => j.Late > 0), den = on + late + over;
            table.Rows.Add(due.Count, on, late, over, den == 0 ? "Нет данных" : ((double)on / den).ToString("P1"));
        }
        else if (type == 7)
        {
            Columns(("Механик", str), ("Цех", str), ("Назначено", num), ("Завершено", num), ("С опозданием", num), ("Просрочено", num));
            foreach (var p in w.People.Where(x => x.ShopId != null && (person == "" || person == x.Name) && (shop == "" || Shop(x.ShopId!.Value) == shop)))
            {
                var list = js.Where(j => j.PersonId == p.Id && Between(j.End) && j.Status != Ref.Cancel).ToList();
                table.Rows.Add(p.Name, Shop(p.ShopId!.Value), list.Count, list.Count(x => x.Status == Ref.Done), list.Count(x => x.Finished?.Date > x.End.Date), list.Count(x => x.Late > 0));
            }
        }
        else
        {
            Columns(("Номер", str), ("Оборудование", str), ("Инвентарный номер", str), ("Цех", str), ("Вид", str), ("Статус", str), ("Плановое начало", date), ("Плановое окончание", date), ("Завершение", date), ("Просрочка, дней", num));
            foreach (var j in js.Where(j => type switch
            {
                1 => j.Scheduled && j.Start.Date <= b.Date && a.Date <= j.End.Date,
                2 => j.Status == Ref.Done && j.Type != Ref.To && Between(j.Finished),
                3 => j.Status == Ref.Done && j.Type == Ref.To && Between(j.Finished),
                4 => j.Late > 0,
                _ => false
            }))
            {
                var m = ms[j.MachineId];
                table.Rows.Add(j.Number, m.Name, m.Number, Shop(m.ShopId), j.Type, j.Status, j.Start, j.End, j.Finished, j.Late);
            }
        }

        return new(Titles[type], (period ? $"{a:dd.MM.yyyy} — {b:dd.MM.yyyy}" : "Текущее состояние") + " • " + (shop == "" ? "Все цеха" : shop) + (work == "" ? "" : " • " + work) + (person == "" ? "" : " • " + person), w.User.Name, table, DateTime.Now);
    }

    public static void Export(Workflow w, Report r, string path)
    {
        Workflow.Need(w.Chief, "Экспорт доступен главному механику.");
        using var book = new XLWorkbook();
        var sheet = book.AddWorksheet("Отчет");
        sheet.Cell("A1").Value = "РемКонтроль";
        sheet.Cell("A2").Value = r.Title;
        sheet.Cell("A3").Value = r.Conditions;
        sheet.Cell("A4").Value = r.Author + " • " + r.Created.ToString("dd.MM.yyyy HH:mm");
        sheet.Cell("A5").Value = "Количество строк: " + r.Rows.Rows.Count;
        for (int i = 0; i < r.Rows.Columns.Count; i++)
            sheet.Cell(7, i + 1).Value = r.Rows.Columns[i].ColumnName;
        int row = 8;
        foreach (DataRow item in r.Rows.Rows)
        {
            for (int i = 0; i < r.Rows.Columns.Count; i++)
            {
                var cell = sheet.Cell(row, i + 1);
                switch (item[i])
                {
                    case DateTime d:
                        cell.Value = d;
                        cell.Style.DateFormat.Format = "dd.mm.yyyy";
                        break;
                    case int n:
                        cell.Value = n;
                        break;
                    case DBNull:
                        break;
                    default:
                        cell.Value = item[i].ToString();
                        break;
                }
            }

            row++;
        }

        var range = sheet.Range(7, 1, row - 1, r.Rows.Columns.Count);
        range.SetAutoFilter();
        range.Style.Border.BottomBorder = XLBorderStyleValues.Hair;
        var header = range.FirstRow();
        header.Style.Fill.BackgroundColor = XLColor.FromHtml("#20252D");
        header.Style.Font.FontColor = XLColor.White;
        header.Style.Font.Bold = true;
        sheet.Cell("A1").Style.Font.FontSize = 19;
        sheet.Columns().AdjustToContents(7, Math.Max(7, row - 1));
        foreach (var c in sheet.ColumnsUsed())
            c.Width = Math.Clamp(c.Width + 2, 15, 54);
        sheet.SheetView.FreezeRows(7);
        book.SaveAs(path);
    }
}
