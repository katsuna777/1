using System.Globalization;

namespace RemControl;
public sealed class Workflow(IRepository repo)
{
    State state = repo.Load();
    Person? user;
    Person Current => user ?? throw new InvalidOperationException("Войдите в систему.");
    public Person User => Current with
    {
        Hash = ""
    };
    public bool Chief => Current.Role == Ref.Chief;
    public bool Demo => repo.Demo;

    public void Refresh()
    {
        state = repo.Load();
        if (user != null)
            user = state.People.SingleOrDefault(x => x.Id == user.Id && x.Enabled);
    }

    internal static void Need(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    public void Login(string login, string password, bool quick = false)
    {
        user = null;
        Refresh();
        Need(!quick || Demo, "Быстрый вход доступен только в деморежиме.");
        var p = state.People.Find(x => x.Enabled && x.Login.Equals(login, StringComparison.OrdinalIgnoreCase));
        Need(p != null && (p.Role == Ref.Chief || p.Role == Ref.ShopRole && state.Shops.Any(s => s.Id == p.ShopId && !s.Archived)) && (quick ? login is "mechanic" or "chief" : password.Length != 0 && Ref.Verify(password, p.Hash)), "Неверный логин или пароль.");
        user = p;
        try
        {
            Change(() => Log("Профиль", User.Id, "Вход в систему"));
        }
        catch
        {
            user = null;
            throw;
        }
    }

    public void ReportEvent(string title, bool exported)
    {
        Manager();
        Change(() => Log("Отчет", 0, (exported ? "Экспорт • " : "Сформирован • ") + title));
    }

    public void Logout() => user = null;
    void Change(Action work)
    {
        var original = state;
        var originalUser = user;
        state = new State
        {
            Version = original.Version,
            Shops = original.Shops.Select(x => x with { }).ToList(),
            People = original.People.Select(x => x with { }).ToList(),
            Machines = original.Machines.Select(x => x with { }).ToList(),
            Jobs = original.Jobs.Select(x => x with { }).ToList(),
            Requests = original.Requests.Select(x => x with { }).ToList(),
            Log = original.Log.Select(x => x with { }).ToList()
        };
        if (originalUser != null)
            user = state.People.Single(p => p.Id == originalUser.Id);
        try
        {
            work();
            repo.Save(state, original.Version);
        }
        catch
        {
            state = original;
            user = originalUser;
            throw;
        }
    }

    static string Describe(object? value)
    {
        if (value is Job job)
            return $"{job.Number} | {job.Status} | {job.Start:dd.MM.yyyy}–{job.End:dd.MM.yyyy} | {job.Actual} | {job.Result}";
        if (value is Machine machine)
            return $"{machine.Number} | {machine.Name} | {machine.State} | Архив: {(machine.Archived ? "да" : "нет")}";
        return value is Shop shop ? $"{shop.Code} | {shop.Name} | {shop.Description}" : "";
    }

    void Log(string entity, int id, string action, object? before = null, object? after = null) =>
        state.Log.Add(new() { Id = Next(state.Log), PersonId = User.Id, Target = id, Entity = entity, Action = action, Before = Describe(before), After = Describe(after) });

    public void AddMechanic(string login, string name, string password, int shopId) => Change(() =>
    {
        Manager();
        Need(!Demo, "Учебные учетные записи уже созданы.");
        Need(Shops.Any(s => s.Id == shopId && !s.Archived), "Выберите действующий цех.");
        Need(login.Trim().Length > 0 && name.Trim().Length > 0 && password.Length >= 8, "Заполните логин, имя и пароль от 8 символов.");
        Need(!state.People.Any(p => Eq(p.Login, login)), "Такой логин уже используется.");
        state.People.Add(new Person { Id = Next(state.People), Login = login.Trim(), Name = name.Trim(), Hash = Ref.Hash(password), ShopId = shopId });
        Log("Профиль", state.People.Last().Id, "Создана учетная запись механика");
    });

    static int Next<T>(List<T> rows)
        where T : Row => rows.Select(x => x.Id).DefaultIfEmpty().Max() + 1;
    public IEnumerable<Shop> Shops => state.Shops.Where(x => Chief || x.Id == User.ShopId).Select(x => x with { });
    public IEnumerable<Person> People => state.People.Where(x => Chief || x.ShopId == User.ShopId).Select(x => x with { Hash = "" });
    public IEnumerable<Machine> Machines => state.Machines.Where(x => Chief || x.ShopId == User.ShopId).Select(x => x with { });
    public IEnumerable<Job> Jobs => state.Jobs.Where(j => Machines.Any(m => m.Id == j.MachineId)).Select(x => x with { });
    public IEnumerable<Request> Requests => state.Requests.Where(r => Jobs.Any(j => j.Id == r.JobId)).Select(x => x with { });

    public IEnumerable<Entry> Audit
    {
        get
        {
            Need(Chief, "Требуется роль главного механика.");
            return state.Log.Select(x => x with { });
        }
    }

    public IEnumerable<Entry> Trail(string entity, int id)
    {
        Need(entity == "Работа" ? Jobs.Any(x => x.Id == id) : entity == "Оборудование" && Machines.Any(x => x.Id == id), "Нет доступа.");
        return state.Log.Where(x => x.Entity == entity && x.Target == id).Select(x => x with { });
    }

    public DateTime? NextService(Machine m) => m.Interval is > 0 ? (Jobs.Where(j => j.MachineId == m.Id && j.Type == Ref.To && j.Status == Ref.Done && j.Result == Ref.Outcomes[0]).Max(j => j.Finished) ?? m.Commissioned)?.Date.AddDays(m.Interval.Value) : null;
    Machine Machine(int id)
    {
        Need(Machines.Any(m => m.Id == id), "Оборудование недоступно.");
        return state.Machines.Single(x => x.Id == id);
    }

    Job Job(int id)
    {
        var j = state.Jobs.Single(x => x.Id == id);
        Machine(j.MachineId);
        return j;
    }

    void Mechanic() => Need(!Chief, "Доступно механику цеха.");
    void Manager() => Need(Chief, "Доступно главному механику.");
    public void Password(string old, string next) => Change(() =>
    {
        Need(Ref.Verify(old, Current.Hash) && next.Length >= 8, "Проверьте текущий пароль. Новый пароль должен содержать минимум 8 символов.");
        Current.Hash = Ref.Hash(next);
        Log("Профиль", User.Id, "Изменен пароль");
    });
    public void SaveShop(Shop s) => Change(() =>
    {
        Manager();
        Need(s.Name.Trim().Length > 0 && s.Code.Trim().Length > 0 && !state.Shops.Any(x => x.Id != s.Id && (Eq(x.Name, s.Name) || Eq(x.Code, s.Code))), "Введите уникальные код и название.");
        Need(!s.Archived || (!state.Machines.Any(x => x.ShopId == s.Id && !x.Archived) && !state.People.Any(x => x.ShopId == s.Id && x.Enabled)), "В цехе есть оборудование или действующие сотрудники.");
        var old = state.Shops.Find(x => x.Id == s.Id);
        if (old != null)
            state.Shops.Remove(old);
        else
            s.Id = Next(state.Shops);
        state.Shops.Add(s with { });
        Log("Цех", s.Id, "Сохранен цех", old, s);
    });
    static bool Eq(string a, string b) => a.Trim().Equals(b.Trim(), StringComparison.OrdinalIgnoreCase);
    public int SaveMachine(Machine m)
    {
        Change(() =>
        {
            var old = m.Id == 0 ? null : Machine(m.Id);
            if (old == null)
                Mechanic();
            Need(Shops.Any(x => x.Id == m.ShopId && !x.Archived) && (old == null || old.ShopId == m.ShopId), "Выберите действующий цех.");
            Need(m.Number.Trim().Length > 0 && m.Name.Trim().Length > 0 && !state.Machines.Any(x => x.Id != m.Id && Eq(m.Number, x.Number)), "Укажите наименование и уникальный инвентарный номер.");
            Need(!(m.Year > DateTime.Today.Year || m.Year < 1 || m.Commissioned > DateTime.Today || m.Interval < 0) && Ref.Categories.Contains(m.Category) && Ref.States.Contains(m.State), "Проверьте даты, категорию и интервал ТО.");
            Need((m.State == Ref.States[2]) == state.Jobs.Any(j => j.MachineId == m.Id && j.Status == Ref.Active), "Состояние «На ремонте» определяется выполняющейся работой.");
            Need(!m.Archived || !state.Jobs.Any(j => j.MachineId == m.Id && !j.Closed), "Сначала завершите или отмените все работы.");
            if (old != null)
                state.Machines.Remove(old);
            else
                m.Id = Next(state.Machines);
            state.Machines.Add(m with { });
            Log("Оборудование", m.Id, m.Archived ? "Архивирование" : "Сохранение карточки", old, m);
        });
        return m.Id;
    }

    void Dates(DateTime a, DateTime b)
    {
        Need(a.Date >= DateTime.Today && b.Date >= a.Date, "Проверьте плановые даты. Начало должно быть сегодня или позднее.");
    }

    void Conflict(Job j, DateTime a, DateTime b) => Need(!state.Jobs.Any(x => x.Id != j.Id && x.MachineId == j.MachineId && x.Scheduled && x.Start.Date <= b.Date && a.Date <= x.End.Date), "Обнаружено пересечение сроков.");
    public int Plan(Job data, bool submit)
    {
        Change(() =>
        {
            Mechanic();
            var m = Machine(data.MachineId);
            Need(!m.Archived && People.Any(p => p.Id == data.PersonId && p.Enabled && p.ShopId == m.ShopId), "Проверьте оборудование и ответственного.");
            var old = data.Id == 0 ? null : Job(data.Id);
            Need(old == null || old.Status is Ref.Draft or Ref.Rejected, "Редактирование недоступно.");
            Dates(data.Start, data.End);
            Need(Ref.Types.Contains(data.Type) && Ref.Priorities.Contains(data.Priority), "Выберите вид и приоритет.");
            if (submit)
                Need(data.Plan.Trim().Length > 0 && data.Reason.Trim().Length > 0, "Заполните причину и описание работ.");
            if (old != null)
                state.Jobs.Remove(old);
            else
                data.Id = Next(state.Jobs);
            if (data.ParentId.HasValue)
                Need(Job(data.ParentId.Value).MachineId == m.Id, "Проверьте предыдущую работу.");
            data.Status = submit ? Ref.Pending : Ref.Draft;
            state.Jobs.Add(new Job { Id = data.Id, ShopId = m.ShopId, MachineId = m.Id, PersonId = data.PersonId, Type = data.Type, Start = data.Start.Date, End = data.End.Date, Reason = data.Reason, Plan = data.Plan, Priority = data.Priority, Stop = data.Stop, Estimate = data.Estimate, Notes = data.Notes, ParentId = data.ParentId, Status = data.Status });
            Log("Работа", data.Id, data.Status, old, data);
        });
        return data.Id;
    }

    public void Approve(int[] ids) => Change(() =>
    {
        Manager();
        Need(ids.Length > 0, "Выберите заявки.");
        foreach (int id in ids)
        {
            var j = Job(id);
            Need(j.Status == Ref.Pending && !Machine(j.MachineId).Archived, "Заявка недоступна.");
            Dates(j.Start, j.End);
            Conflict(j, j.Start, j.End);
            j.Status = Ref.Approved;
            Log("Работа", id, "Утверждено");
        }
    });
    public void Transition(int id, string target, string reason = "", string finalState = "") => Change(() =>
    {
        var j = Job(id);
        var m = Machine(j.MachineId);
        switch (target)
        {
            case Ref.Rejected:
                Manager();
                Need(j.Status == Ref.Pending && reason.Trim().Length > 0, "Укажите причину отклонения ожидающей заявки.");
                break;
            case Ref.Draft:
                Mechanic();
                Need(j.Status is Ref.Pending or Ref.Rejected, "Невозможно вернуть в черновик.");
                break;
            case Ref.Active:
                Mechanic();
                Need(j.Status == Ref.Approved && j.PersonId == User.Id && !m.Archived && !state.Jobs.Any(x => x.MachineId == m.Id && x.Status == Ref.Active) && !state.Requests.Any(x => x.JobId == id && x.Decision == Ref.Pending), "Проверьте статус, ответственного, запросы и текущий ремонт.");
                Need(j.Start <= DateTime.Now || reason.Trim().Length > 0, "Укажите причину досрочного начала.");
                j.Began = DateTime.Now;
                m.State = Ref.States[2];
                break;
            case Ref.Cancel:
                Need((Chief && j.Scheduled || !Chief && j.Status == Ref.Draft) && reason.Trim().Length > 0, "Для отмены проверьте статус и укажите причину.");
                if (j.Status == Ref.Active)
                {
                    Need(Ref.States.Contains(finalState) && finalState != Ref.States[2], "Укажите фактическое состояние.");
                    m.State = j.FinalState = finalState;
                    j.Actual = reason;
                    j.Finished = DateTime.Now;
                }

                foreach (var r in state.Requests.Where(x => x.JobId == id && x.Decision == Ref.Pending))
                    r.Decision = Ref.Cancel;
                break;
            default:
                throw new InvalidOperationException("Недопустимый переход.");
        }

        j.Status = target;
        Log("Работа", id, target + " " + reason);
    });
    public void Finish(Job data, bool usable, string correction = "") => Change(() =>
    {
        var j = Job(data.Id);
        var m = Machine(j.MachineId);
        bool edit = j.Status == Ref.Done;
        if (edit)
        {
            Manager();
            Need(correction.Trim().Length > 0, "Укажите причину исправления.");
        }
        else
        {
            Mechanic();
            Need(j.Status == Ref.Active && j.PersonId == User.Id, "Завершить работу может ответственный после начала.");
        }

        Need(data.Finished.HasValue && data.Finished >= j.Began && data.Finished <= DateTime.Now && data.Actual.Trim().Length > 0 && Ref.Outcomes.Contains(data.Result) && data.Downtime >= 0, "Проверьте фактические сроки, описание и результат.");
        Need(data.Result == Ref.Outcomes[0] || (data.Problems.Trim().Length > 0 && data.Advice.Trim().Length > 0), "Опишите оставшиеся проблемы и рекомендации.");
        var old = j with
        {
        };
        j.Finished = data.Finished;
        j.Actual = data.Actual;
        j.Result = data.Result;
        j.Problems = data.Problems;
        j.Advice = data.Advice;
        j.Parts = data.Parts;
        j.Materials = data.Materials;
        j.Downtime = data.Downtime;
        j.Repeat = data.Repeat;
        j.FinalState = data.Result == Ref.Outcomes[0] ? Ref.States[0] : data.Result == Ref.Outcomes[1] && usable ? Ref.States[1] : Ref.States[3];
        j.Status = Ref.Done;
        if (!edit)
            m.State = j.FinalState;
        Log("Работа", j.Id, edit ? "Корректировка • " + correction : Ref.Done, old, j);
    });
    public void Ask(int id, string kind, DateTime a, DateTime b, string why) => Change(() =>
    {
        Mechanic();
        var j = Job(id);
        Need(j.Status == Ref.Approved && kind is "Перенос" or "Отмена" && why.Trim().Length > 0 && !state.Requests.Any(x => x.JobId == id && x.Decision == Ref.Pending), "Проверьте статус, причину и существующие запросы.");
        if (kind == "Перенос")
            Dates(a, b);
        state.Requests.Add(new() { Id = Next(state.Requests), JobId = id, PersonId = User.Id, Kind = kind, Start = a, End = b, Reason = why });
        Log("Работа", id, "Запрос • " + kind + " • " + why);
    });
    public void Decide(int request, bool accept, string why) => Change(() =>
    {
        Manager();
        var r = state.Requests.Single(x => x.Id == request);
        var j = Job(r.JobId);
        Need(r.Decision == Ref.Pending && j.Status == Ref.Approved, "Запрос уже обработан.");
        var old = j with
        {
        };
        if (accept && r.Kind == "Перенос")
        {
            Dates(r.Start, r.End);
            Conflict(j, r.Start, r.End);
            j.Start = r.Start;
            j.End = r.End;
        }
        else if (accept)
            j.Status = Ref.Cancel;
        else
            Need(why.Trim().Length > 0, "Укажите причину отклонения.");
        r.Decision = accept ? Ref.Approved : Ref.Rejected;
        Log("Работа", j.Id, r.Kind + " • " + r.Decision + " " + why, old, j);
    });
}

