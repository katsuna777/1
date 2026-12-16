namespace RemControl;

public static class Samples
{
    public static State Create()
    {
        var s = new State();
        string[] shops = ["Механическая обработка", "Сборочное производство", "Инструментальное производство", "Вспомогательное оборудование"], names = ["Алексей Воронов", "Ирина Клёнова", "Максим Луговой", "Нина Сомова"];
        for (int i = 0; i < 4; i++)
        {
            s.Shops.Add(new() { Id = i + 1, Code = "Ц-" + (i + 1), Name = shops[i] });
            s.People.Add(new() { Id = i + 1, Name = names[i], ShopId = i + 1, Login = i == 0 ? "mechanic" : "mechanic" + (i + 1), Hash = Ref.Hash("Demo1234!") });
        }

        s.People.Add(new() { Id = 5, Login = "chief", Name = "Олег Берестов", Role = Ref.Chief, Hash = Ref.Hash("Demo1234!") });
        string[] machines = ["Токарно-винторезный станок", "Вертикально-фрезерный станок", "Радиально-сверлильный станок", "Плоскошлифовальный станок", "Обрабатывающий центр", "Гидравлический пресс", "Винтовой компрессор", "Подъемная установка", "Сварочный аппарат", "Балансировочный стенд"];
        for (int i = 0; i < 48; i++)
        {
            s.Machines.Add(new() { Id = i + 1, ShopId = i % 4 + 1, Number = $"ОБ-{i + 1:D4}", Name = machines[i % 10], Category = Ref.Categories[i % 10], Model = $"М-{i % 10 + 1}К", Serial = $"УЧ-{1000 + i}", Maker = "Учебный машзавод", Year = 2015 + i % 8, Commissioned = DateTime.Today.AddYears(-3), Interval = 90, State = Ref.States[i % 17 == 0 ? 3 : i % 7 == 0 ? 1 : 0] });
        }

        for (int i = 0; i < 144; i++)
        {
            var m = s.Machines[i % 48];
            var d = DateTime.Today.AddDays(i < 96 ? -179 + (i * 177 / 95) : i < 108 ? i - 108 : i % 18);
            var status = i < 96 ? Ref.Done : i < 102 ? Ref.Active : i < 108 ? Ref.Approved : i < 124 ? Ref.Pending : i < 130 ? Ref.Rejected : i < 136 ? Ref.Draft : Ref.Approved;
            var j = new Job
            {
                Id = i + 1,
                MachineId = m.Id,
                ShopId = m.ShopId,
                PersonId = m.ShopId,
                Type = Ref.Types[(i + i / 4) % 4],
                Status = status,
                Start = d,
                End = d.AddDays(1),
                Plan = i % 4 == 3 ? "Проверить узлы, очистить и смазать направляющие" : "Проверить привод и заменить изношенные элементы",
                Reason = i % 4 == 3 ? "Регламентное обслуживание" : "Повышенная вибрация привода",
                Stop = true,
                Priority = Ref.Priorities[i % 3]
            };
            if (status is Ref.Active or Ref.Done)
                j.Began = d.AddHours(9);
            if (status == Ref.Active)
                m.State = Ref.States[2];
            if (status == Ref.Done)
            {
                j.Finished = d.AddDays(i % 8 == 0 ? 2 : 1).AddHours(12);
                j.Actual = "Узлы проверены, контрольный запуск выполнен.";
                j.Result = Ref.Outcomes[0];
                j.FinalState = Ref.States[0];
            }

            s.Jobs.Add(j);
            s.Log.Add(new() { Id = i + 1, Entity = "Работа", Target = j.Id, Time = j.Finished ?? (d > DateTime.Today ? DateTime.Today : d), PersonId = status == Ref.Rejected ? 5 : j.PersonId, Action = status == Ref.Rejected ? "Отклонено • уточните объем работ" : status });
        }

        return s;
    }
}

