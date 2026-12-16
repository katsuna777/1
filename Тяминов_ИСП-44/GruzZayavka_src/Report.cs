using ClosedXML.Excel;
namespace Gruz;

public static class Report
{
    public static List<Order> Filter(IEnumerable<Order> source, long client, string query, int index, DateTime? from, DateTime? to, bool queue)
    {
        var q = query.Trim();
        var rows = source.Where(o => (client == 0 || o.Client == client)
            && (o.Id.ToString().Contains(q) || o.Name.Contains(q, StringComparison.OrdinalIgnoreCase) || o.Route.Contains(q, StringComparison.OrdinalIgnoreCase))
            && (!from.HasValue || o.Plan.Date >= from.Value.Date) && (!to.HasValue || o.Plan.Date <= to.Value.Date)
            && index switch { 1 => o.Status == Database.New, 2 => o.Status == Database.Busy, 3 => o.Status == Database.Done, 4 => o.Status != Database.Done, _ => true });
        return queue ? rows.OrderBy(o => o.Editable ? 0 : o.Status == Database.New ? 1 : o.Status == Database.Busy ? 2 : 3).ThenBy(o => o.Plan).ToList()
            : rows.OrderByDescending(o => o.Plan).ToList();
    }

    public static string[] Headers = ["№", "План", "Клиент", "Маршрут", "Груз", "Статус", "Водитель", "Автомобиль"];
    public static string[] Cells(Order o) => [o.Id.ToString(), o.Plan.ToString("dd.MM.yyyy HH:mm"), o.Name, o.Route, o.Cargo, o.Status, o.Person, o.Vehicle];
    public static void Export(Database db, List<Order> rows, string path, IReadOnlyList<int> columns = null)
    {
        if (!db.Manager) throw new Problem("Выгрузка доступна менеджеру.");
        if (rows.Count == 0) throw new Problem("Нет строк для выгрузки.");
        string tmp = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path)), Guid.NewGuid() + ".xlsx");
        try
        {
            if (!Directory.Exists(Path.GetDirectoryName(tmp))) throw new Problem("Папка недоступна.");
            using var book = new XLWorkbook();
            var sheet = book.AddWorksheet("История заявок");
            columns ??= Enumerable.Range(0, Headers.Length).ToArray();
            var data = rows.Select(Cells).Prepend(Headers).ToArray();
            int[] widths = [10, 22, 32, 55, 35, 19, 32, 33];
            for (int j = 0; j < columns.Count; j++)
            {
                int column = columns[j];
                sheet.Column(j + 1).Width = widths[column];
                for (int i = 0; i < data.Length; i++)
                {
                    if (data[i][column].Length > 32767) throw new Problem("Текст превышает допустимую длину ячейки Excel.");
                    sheet.Cell(i + 1, j + 1).Value = data[i][column];
                }
            }
            sheet.RangeUsed().Style.Alignment.WrapText = true;
            sheet.Row(1).Style.Font.Bold = true;
            sheet.Row(1).Style.Fill.BackgroundColor = XLColor.FromHtml("#16324E");
            sheet.Row(1).Style.Font.FontColor = XLColor.White;
            sheet.SheetView.FreezeRows(1);
            book.SaveAs(tmp);
            File.Move(tmp, path, true);
        }
        catch (Problem) { throw; }
        catch { throw new Problem("Не удалось сохранить XLSX. Проверьте папку, права записи и закройте файл в Excel."); }
        finally
        {
            try { if (File.Exists(tmp)) File.Delete(tmp); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}

