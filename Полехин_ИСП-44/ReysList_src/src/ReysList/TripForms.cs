using System.Data;
using System.Drawing.Printing;

namespace ReysList;

internal sealed partial class MainForm
{
    private static string TripSummary(DataRow row)
    {
        string actual = row.IsNull("actual_departure") ? "" :
            $"\nФактический выезд\n{Format.Show(row["actual_departure"])}";
        if (!row.IsNull("actual_return"))
            actual += $"\nВозвращение\n{Format.Show(row["actual_return"])}\nПробег — {row.Mileage():N0} км";
        return $"{row.Route()}\n\n{row.Str("full_name")}\n{row.Str("vehicle_name")} · {row.Str("registration_number")}\n\n" +
            $"Плановые сроки\n{Format.Show(row["planned_departure"])}\n{Format.Show(row["planned_return"])}{actual}\n\n" +
            (row.Num("bill_id") == 0 ? "Путевой лист ещё не оформлен диспетчером" : $"Путевой лист · {Format.Bill(row.Num("bill_id"))}");
    }

    private FlowLayoutPanel TripActions(DataRow row, bool compact, bool bills = false, IWin32Window? owner = null)
    {
        var flow = Ui.Flow();
        long id = row.Num("id");
        bool planned = row.Str("status") == "planned";
        bool onRoad = row.Str("status") == "in_progress";
        bool completed = row.Str("status") == "completed";
        bool hasBill = row.Num("bill_id") > 0;
        var parent = owner ?? this;

        void Add(string name, Action run, bool primary = false)
        {
            flow.Controls.Add(Ui.Button(name, () => Ui.Run(parent, run), primary));
        }

        void Change(Func<bool> operation)
        {
            if (!operation()) return;
            if (owner is Form form && form != this) form.Close();
            refresh?.Invoke();
        }

        if (owner is null) Add(compact ? "Подробнее" : "Открыть карточку", () => Card(id));
        if (hasBill)
        {
            Add("Открыть путевой лист", () => ShowBill(id, parent));
            if (bills)
            {
                Add("Предварительный просмотр", () => PrintBill(id, true, parent));
                Add("Печать", () => PrintBill(id, false, parent));
            }
        }
        if (user.Dispatcher)
        {
            if (planned && (!compact || owner is null && page is "Сводка" or "Рейсы"))
            {
                Add("Редактировать", () => Change(() => PlanEditor(store.Trip(user, id), from, parent)));
                if (!hasBill)
                    Add("Оформить путевой лист", () => Change(() =>
                    {
                        if (!Ui.Confirm(parent, "Оформить путевой лист для выбранного рейса?")) return false;
                        store.Issue(user, id, row.Num("revision"));
                        return true;
                    }), true);
                Add("Отменить рейс", () => Change(() => CancelTrip(row, parent)));
            }
            if (completed && owner is not null)
                Add("Исправить фактические данные", () => Change(() => FactEditor(row, true, true, parent)));
        }
        else if (hasBill && (planned || onRoad))
        {
            Add(onRoad ? "Зарегистрировать возвращение" : "Зарегистрировать выезд",
                () => Change(() => FactEditor(row, onRoad, false, parent)), true);
            if (planned) Add("Внести факт завершённого рейса", () => Change(() => FactEditor(row, true, false, parent)));
        }
        return flow;
    }

    private bool PlanEditor(DataRow? row, DateTime date, IWin32Window? owner = null)
    {
        var driver = Ui.Combo(new[] { new Choice(0, "Выберите водителя") }.Concat(store.Options(user, true, true)), 300);
        var vehicle = Ui.Combo(new[] { new Choice(0, "Выберите автомобиль") }.Concat(store.Options(user, false, true)), 300);
        Ui.Select(driver, row?.Num("driver_id") ?? 0);
        Ui.Select(vehicle, row?.Num("vehicle_id") ?? 0);
        var departure = Ui.Text(row?.Str("departure_point") ?? "", 120);
        var destination = Ui.Text(row?.Str("destination_point") ?? "", 120);
        var route = Ui.Text(row?.Str("route_description") ?? "", 500);
        var purpose = Ui.Text(row?.Str("trip_purpose") ?? "", 250);
        var note = Ui.Text(row?.Str("dispatcher_comment") ?? "", 500);
        var start = Ui.Date(row?.Time("planned_departure") ?? date.Date.AddHours(9), true);
        var end = Ui.Date(row?.Time("planned_return") ?? date.Date.AddHours(11), true);
        bool hasBill = row?.Num("bill_id") > 0;
        var issue = new CheckBox { Text = "Оформить при сохранении", AutoSize = true, Enabled = !hasBill };
        using var dialog = new Editor(row is null ? "Создание рейса" : $"Редактирование {Format.Trip(row.Num("id"))}", "Сохранить",
            () =>
            {
                if (hasBill && !Ui.Confirm(owner ?? this, "Изменения будут внесены в оформленный путевой лист. Его номер сохранится."))
                    throw new InvalidOperationException("Сохранение прервано. Проверьте изменения и повторите действие.");
                store.SavePlan(user, row?.Num("id") ?? 0, row?.Num("revision") ?? 0, new Plan(
                    Ui.Selected(driver), Ui.Selected(vehicle), departure.Text, destination.Text,
                    Ui.Minutes(start.Value), Ui.Minutes(end.Value), route.Text, purpose.Text, note.Text, issue.Checked));
            }, true);
        dialog.Field("Пункт отправления", departure);
        dialog.Field("Пункт назначения", destination);
        dialog.Field("Описание маршрута", route);
        dialog.Field("Цель поездки", purpose);
        dialog.Field("Водитель", driver);
        dialog.Field("Автомобиль", vehicle);
        dialog.Field("Плановый выезд", start);
        dialog.Field("Плановое возвращение", end);
        dialog.Field("Комментарий диспетчера", note);
        dialog.Field("Путевой лист", hasBill ? Ui.Label(Format.Bill(row!.Num("bill_id"))) : issue);
        return dialog.ShowDialog(owner ?? this) == DialogResult.OK;
    }

    private bool CancelTrip(DataRow row, IWin32Window owner)
    {
        var reason = Ui.Text(max: 500);
        using var dialog = new Editor($"Отмена {Format.Trip(row.Num("id"))}", "Подтвердить отмену", () =>
            store.Cancel(user, row.Num("id"), row.Num("revision"), reason.Text));
        dialog.Field("Причина отмены", reason);
        dialog.Field("История", Ui.Label("Рейс и оформленный документ сохранятся в истории."));
        return dialog.ShowDialog(owner) == DialogResult.OK;
    }

    private bool FactEditor(DataRow row, bool finish, bool correction, IWin32Window owner)
    {
        bool onRoad = row.Str("status") == "in_progress";
        var start = Ui.Date(row.IsNull("actual_departure") ? DateTime.Now.AddMinutes(finish ? -30 : 0) : row.Time("actual_departure"), true);
        var end = Ui.Date(row.IsNull("actual_return") ? DateTime.Now : row.Time("actual_return"), true);
        var odoStart = Ui.Integer(row.IsNull("odometer_start") ? row.Num("suggested_odometer") : row.Num("odometer_start"));
        var odoEnd = Ui.Integer(row.IsNull("odometer_end") ? (long)odoStart.Value : row.Num("odometer_end"));
        start.Enabled = odoStart.Enabled = !onRoad;
        var fuel = Ui.Text(row.IsNull("fuel_added_centiliters") ? "" : row.Fuel(), 12);
        var note = Ui.Text(row.Str("driver_comment"), 500);
        var reason = Ui.Text(max: 500);
        var mileage = Ui.Label("");
        var deviation = Ui.Label("", 10, true, Ui.Warning);
        deviation.MaximumSize = new Size(400, 0);
        void Calculate()
        {
            decimal km = odoEnd.Value - odoStart.Value;
            mileage.Text = km < 0 ? "Проверьте показания одометра" : $"{km:N0} км";
            bool early = Ui.Minutes(start.Value) < row.Time("planned_departure");
            bool late = finish && Ui.Minutes(end.Value) > row.Time("planned_return");
            deviation.Text = (early, late) switch
            {
                (true, true) => "Досрочный выезд и опоздание с возвращением",
                (true, false) => "Выезд раньше плана",
                (false, true) => "Возвращение позже плана",
                _ => "В пределах плана"
            };
        }
        Calculate();
        odoStart.ValueChanged += (_, _) => Calculate();
        odoEnd.ValueChanged += (_, _) => Calculate();
        start.ValueChanged += (_, _) => Calculate();
        end.ValueChanged += (_, _) => Calculate();
        string title = correction ? "Корректировка завершённого рейса" : finish
            ? (onRoad ? "Регистрация возвращения" : "Факт завершённого рейса") : "Регистрация выезда";
        using var dialog = new Editor(title, correction ? "Сохранить исправление" : finish ? "Завершить рейс" : "Зарегистрировать выезд", () =>
        {
            decimal liters = 0;
            if (finish)
                Format.Require(decimal.TryParse(fuel.Text.Trim().Replace('.', ','), System.Globalization.NumberStyles.AllowDecimalPoint |
                    System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.CurrentCulture, out liters),
                    "Введите количество заправленного топлива. Если заправки не было, введите 0.");
            store.SaveFact(user, row.Num("id"), row.Num("revision"), new Fact(
                onRoad ? row.Time("actual_departure") : Ui.Minutes(start.Value), finish ? Ui.Minutes(end.Value) : null,
                (int)odoStart.Value, finish ? (int)odoEnd.Value : null, finish ? liters : null, note.Text), correction ? reason.Text : null);
        }, finish);
        dialog.Field("Рейс", Ui.Label(Format.Trip(row.Num("id")) + " · " + row.Str("registration_number")));
        dialog.Field("Фактический выезд", start);
        dialog.Field("Одометр до выезда, км", odoStart);
        if (finish)
        {
            dialog.Field("Возвращение", end);
            dialog.Field("Одометр после рейса, км", odoEnd);
            dialog.Field("Пробег", mileage);
            dialog.Field("Заправлено топлива, л", fuel);
            dialog.Field("Комментарий водителя", note);
        }
        dialog.Field("Отклонение от плана", deviation);
        if (correction) dialog.Field("Причина исправления", reason);
        return dialog.ShowDialog(owner) == DialogResult.OK;
    }

    private void Card(long id)
    {
        var row = store.Trip(user, id);
        using var dialog = new Form();
        Ui.Style(dialog);
        dialog.StartPosition = FormStartPosition.CenterParent;
        dialog.Text = $"Карточка {Format.Trip(id)}";
        dialog.Size = new Size(880, 710);
        dialog.MinimumSize = new Size(520, 400);
        var layout = Ui.Stack();
        layout.AutoSize = false;
        layout.Padding = new Padding(17, 9, 17, 9);
        layout.Add(Ui.Label($"{Format.Trip(id)} · {Tables.State(row)}", 19, true));
        var tabs = new TabControl { Dock = DockStyle.Fill };
        var facts = new TabPage("Сведения о рейсе") { AutoScroll = true, BackColor = Color.White };
        var lines = Ui.Stack();
        lines.Dock = DockStyle.Top;
        lines.Padding = new Padding(12);
        lines.Add(Ui.Label(TripSummary(row)));
        lines.Add(Ui.Label($"Маршрут · {row.Str("route_description")}\nЦель · {row.Str("trip_purpose")}\n" +
            $"Комментарий диспетчера · {row.Str("dispatcher_comment")}"));
        if (!row.IsNull("odometer_start"))
            lines.Add(Ui.Label($"Одометр до выезда · {row.Num("odometer_start"):N0} км\n" +
                $"Одометр после рейса · {(row.IsNull("odometer_end") ? "—" : row.Num("odometer_end").ToString("N0"))}\n" +
                $"Заправлено топлива, л · {row.Fuel()}\nКомментарий водителя · {row.Str("driver_comment")}"));
        if (!row.IsNull("cancellation_reason")) lines.Add(Ui.Label("Причина отмены · " + row.Str("cancellation_reason"), 10, true, Ui.Red));
        facts.Controls.Add(lines);
        tabs.TabPages.Add(facts);
        var audit = new TabPage("История изменений");
        var auditGrid = Ui.Grid();
        Ui.Bind(auditGrid, Tables.Audit(store.TripLog(user, id)));
        audit.Controls.Add(auditGrid);
        tabs.TabPages.Add(audit);
        layout.Add(tabs, true);
        layout.Add(TripActions(row, false, owner: dialog));
        var close = Ui.Button("Закрыть", dialog.Close);
        layout.Add(Ui.Flow(close));
        dialog.CancelButton = close;
        dialog.Controls.Add(layout);
        dialog.ShowDialog(this);
    }

    private string[] BillLines(long id)
    {
        DataRow r = store.Trip(user, id);
        Format.Require(r.Num("bill_id") != 0, "Путевой лист ещё не оформлен диспетчером.");
        return
        [
            $"ООО «Абрис» / Учебная форма",
            $"Путевой лист {Format.Bill(r.Num("bill_id"))}",
            $"Оформление — {Format.Show(r["issued_at"])}",
            $"Рейс — {Format.Trip(id)} · {Tables.State(r)}",
            $"Водитель — {r.Str("bill_driver")}",
            $"Автомобиль — {r.Str("bill_vehicle")}",
            $"Госномер — {r.Str("bill_reg")} · Инвентарный номер — {r.Str("bill_inventory")}",
            $"Маршрут — {r.Str("bill_from")} → {r.Str("bill_to")}",
            $"Описание маршрута — {r.Str("bill_route")}",
            $"План — {Format.Show(r["bill_start"])} — {Format.Show(r["bill_end"])}",
            $"Факт — {Format.Show(r["actual_departure"])} — {Format.Show(r["actual_return"])}",
            $"Одометр до выезда, км — {(r.IsNull("odometer_start") ? "—" : r.Num("odometer_start").ToString("N0"))}",
            $"Одометр после возвращения, км — {(r.IsNull("odometer_end") ? "—" : r.Num("odometer_end").ToString("N0"))}",
            $"Пробег, км — {(r.IsNull("odometer_end") ? "—" : r.Mileage().ToString("N0"))}",
            $"Заправлено топлива, л — {r.Fuel()}",
            $"Комментарий диспетчера — {r.Str("dispatcher_comment")}",
            $"Комментарий водителя — {r.Str("driver_comment")}",
            r.IsNull("cancellation_reason") ? "" : $"Причина отмены — {r.Str("cancellation_reason")}",
            "",
            "Диспетчер ___________________________",
            "Водитель ____________________________"
        ];
    }

    private void ShowBill(long id, IWin32Window owner)
    {
        string[] lines = BillLines(id);
        using var dialog = new Form();
        Ui.Style(dialog);
        dialog.StartPosition = FormStartPosition.CenterParent;
        dialog.Text = lines[1];
        dialog.Size = new Size(740, 670);
        var stack = Ui.Stack();
        stack.AutoSize = false;
        stack.Padding = new Padding(16);
        stack.Add(Ui.Label(lines[1], 19, true));
        stack.Add(new TextBox
        {
            Text = string.Join(Environment.NewLine, lines.Where((_, i) => i != 1)),
            Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, WordWrap = true, Dock = DockStyle.Fill,
            BackColor = Color.White
        }, true);
        var close = Ui.Button("Закрыть", dialog.Close);
        stack.Add(Ui.Flow(Ui.Button("Предварительный просмотр", () => Ui.Run(dialog, () => PrintBill(id, true, dialog))),
            Ui.Button("Печать", () => Ui.Run(dialog, () => PrintBill(id, false, dialog)), true), close));
        dialog.CancelButton = close;
        dialog.Controls.Add(stack);
        dialog.ShowDialog(owner);
    }

    internal PrintDocument BuildPrintDocument(long id)
    {
        string[] lines = BillLines(id);
        var document = new PrintDocument { DocumentName = lines[1] };
        int next = 0;
        document.BeginPrint += (_, _) => next = 0;
        document.PrintPage += (_, e) =>
        {
            using var font = new Font("Segoe UI", 10);
            using var heading = new Font("Segoe UI", 17, FontStyle.Bold);
            float y = e.MarginBounds.Top;
            var graphics = e.Graphics!;
            while (next < lines.Length)
            {
                var currentFont = next == 1 ? heading : font;
                string line = lines[next].Length == 0 ? " " : lines[next];
                var measured = graphics.MeasureString(line, currentFont, e.MarginBounds.Width);
                float height = measured.Height + 7;
                if (y + height > e.MarginBounds.Bottom && y > e.MarginBounds.Top) break;
                graphics.DrawString(line, currentFont, Brushes.Black,
                    new RectangleF(e.MarginBounds.Left, y, e.MarginBounds.Width, height));
                y += height;
                next++;
            }
            e.HasMorePages = next < lines.Length;
        };
        return document;
    }

    private void PrintBill(long id, bool preview, IWin32Window owner)
    {
        using var document = BuildPrintDocument(id);
        if (preview)
        {
            using var dialog = new PrintPreviewDialog { Text = "Предварительный просмотр путевого листа",
                Document = document, Width = 900, Height = 680 };
            dialog.ShowDialog(owner);
        }
        else
        {
            using var dialog = new PrintDialog { Document = document, UseEXDialog = true };
            if (dialog.ShowDialog(owner) == DialogResult.OK) document.Print();
        }
    }
}
