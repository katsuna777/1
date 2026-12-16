using MySqlConnector;
using static ReysList.Store;

namespace ReysList;

internal static class DemoData
{
    internal static void Seed(MySqlConnection c, MySqlTransaction t)
    {
        Exec(c, t, """
            INSERT INTO drivers(id,full_name,personnel_number,license_category,created_at) VALUES
            (1,'Иванов Алексей Викторович','В-001','B, C',@now),
            (2,'Петров Максим Андреевич','В-002','B, C',@now),
            (3,'Сидоров Николай Олегович','В-003','B',@now);
            INSERT INTO vehicles(id,registration_number,inventory_number,brand,model,manufacture_year,initial_odometer,created_at) VALUES
            (1,'А101АА 00','АВ-001','ГАЗель','NEXT',2021,45000,@now),
            (2,'А102АА 00','АВ-002','Ford','Transit',2020,61000,@now),
            (3,'А103АА 00','АВ-003','LADA','Largus',2022,27000,@now),
            (4,'А104АА 00','АВ-004','ГАЗ','Соболь',2021,38000,@now);
            INSERT INTO users(id,login,display_name,role,created_at,demo_quick)
            VALUES(1,'demo.dispatch','Орлова Мария Сергеевна','dispatcher',@now,1);
            INSERT INTO users(login,display_name,role,driver_id,created_at,demo_quick)
            SELECT CONCAT('demo.driver',id),full_name,'driver',id,@now,1 FROM drivers;
            """, ("@now", Format.Now));

        DateTime now = DateTime.Now;
        DateTime today = now.Date;
        string[] places = ["Терминал Север", "Пункт Озёрный", "Склад Центральный", "Пункт Луч", "Терминал Восток"];
        int[] odometers = [45000, 61000, 27000, 38000];
        for (int i = 0; i < 16; i++)
        {
            int car = i % 4;
            DateTime day = today.AddDays(-20 + i);
            DateTime start = day.AddHours(i == 15 ? 22 : 8);
            DateTime end = start.AddHours(i == 15 ? 4 : 3);
            int distance = 24 + i * 7;
            Insert(i % 3 + 1, car + 1, start, end, "completed", start,
                end.AddMinutes(i == 15 || i % 4 == 2 ? 18 : -10), odometers[car],
                odometers[car] + distance, i % 3 == 0 ? 0 : 1250 + i * 25, true, i);
            odometers[car] += distance;
        }
        Insert(2, 2, now.AddHours(-2), now.AddMinutes(-30), "in_progress", now.AddHours(-2),
            null, odometers[1], null, null, true, 2);
        Insert(1, 1, today.AddHours(10), today.AddHours(12), "planned", null, null, null, null, null, true, 0);
        Insert(3, 3, today.AddHours(14), today.AddHours(17), "planned", null, null, null, null, null, false, 1);
        Insert(1, 4, today.AddDays(1).AddHours(9), today.AddDays(1).AddHours(13), "planned", null, null, null, null, null, true, 3);
        Insert(2, 3, today.AddDays(1).AddHours(10), today.AddDays(1).AddHours(14), "planned", null, null, null, null, null, true, 4);
        Insert(3, 1, today.AddDays(2).AddHours(11), today.AddDays(2).AddHours(15), "planned", null, null, null, null, null, true, 2);
        Insert(1, 1, today.AddHours(7), today.AddHours(10), "cancelled", null, null, null, null, null, true, 4);

        void Insert(int driver, int car, DateTime start, DateTime end, string state, DateTime? actual,
            DateTime? returned, int? before, int? after, int? fuel, bool bill, int index)
        {
            bool cancelled = state == "cancelled";
            string? reason = cancelled ? "Изменился график учебной доставки" : null;
            Exec(c, t, """
                INSERT INTO trips(driver_id,vehicle_id,created_by,departure_point,destination_point,route_description,trip_purpose,
                planned_departure,planned_return,actual_departure,actual_return,odometer_start,odometer_end,fuel_added_centiliters,
                status,created_at,updated_at,completed_at,cancelled_by,cancelled_at,cancellation_reason)
                VALUES(@d,@v,1,'База «Абрис»',@to,'Через районный проезд','Доставка учебной партии',
                @start,@end,@actual,@returned,@before,@after,@fuel,@state,@created,@now,@returned,@cancel,@cancelled,@reason)
                """, ("@d", driver), ("@v", car), ("@to", places[index % places.Length]), ("@start", Format.Db(start)),
                ("@end", Format.Db(end)), ("@actual", actual.HasValue ? Format.Db(actual.Value) : null),
                ("@returned", returned.HasValue ? Format.Db(returned.Value) : null), ("@before", before), ("@after", after),
                ("@fuel", fuel), ("@state", state), ("@created", Format.Db(start.AddDays(-1))), ("@now", Format.Now),
                ("@cancel", cancelled ? 1 : null), ("@cancelled", cancelled ? Format.Now : null), ("@reason", reason));
            long id = Convert.ToInt64(Scalar(c, t, "SELECT LAST_INSERT_ID()"));
            Log(c, t, 1, "trips", "Учебный рейс создан", trip: id);
            if (bill) IssueDocument(c, t, id, 1, Format.Db(start.AddDays(-1)));
        }
    }
}