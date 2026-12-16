using WellControl.Data;
using WellControl.Models;
using static WellControl.Services.Rules;

namespace WellControl.Services;

public sealed class RegistryService(Database database, RegistryRepository repository, SessionService session)
{
    public Task<List<Row>> Wells(int? id = null)
    {
        _ = session.Current;
        return repository.Read(RegistryRepository.WellsSql + " WHERE (@id IS NULL OR w.id=@id) ORDER BY w.well_number", ("id",id));
    }

    public Task<List<Row>> Inspections(int? well = null, int? id = null)
    {
        _ = session.Current;
        return repository.Read(RegistryRepository.InspectionsSql +
            " WHERE (@well IS NULL OR i.well_id=@well) AND (@id IS NULL OR i.id=@id) ORDER BY i.planned_date DESC,i.id DESC",
            ("well",well),("id",id));
    }

    public Task<List<Row>> Maintenance(int? well = null, int? id = null)
    {
        _ = session.Current;
        var scope = session.Current.IsManager || well is not null ? null : (int?)session.Current.Id;
        return repository.Read(RegistryRepository.MaintenanceSql +
            " WHERE (@well IS NULL OR m.well_id=@well) AND (@id IS NULL OR m.id=@id) AND (@user IS NULL OR m.performed_by=@user)" +
            " ORDER BY m.performed_date DESC,m.id DESC", ("well",well),("id",id),("user",scope));
    }

    public Task<List<Row>> Sites()
    {
        Manager(session.Current);
        return repository.Read("""
            SELECT s.*,(SELECT COUNT(*) FROM wells w WHERE w.site_id=s.id AND NOT w.is_archived) AS active_wells
            FROM sites s ORDER BY s.name
            """);
    }

    public Task<List<Row>> Audit(int? well = null, bool recent = false)
    {
        var user = session.Current;
        if (well is null && !recent) Manager(user);
        var actor = recent && !user.IsManager ? user.Id : (int?)null;
        var clause = recent ? " AND a.action IN ('Добавление скважины','Планирование','Завершение обследования','Регистрация работ','Изменение состояния')" : "";
        return repository.Read(RegistryRepository.AuditSql +
            " WHERE (@well IS NULL OR a.well_id=@well) AND (@actor IS NULL OR a.user_id=@actor)" + clause +
            " ORDER BY a.created_at DESC,a.id DESC" + (recent ? " LIMIT 5" : ""),
            ("well",well),("actor",actor));
    }

    public async Task<List<Choice>> Lookup(string kind, bool active = true)
    {
        _ = session.Current;
        var sql = kind switch
        {
            "sites" => "SELECT id,name FROM sites WHERE (NOT @active OR NOT is_archived)",
            "well_types" => "SELECT id,name FROM well_types",
            "well_statuses" => "SELECT id,name FROM well_statuses",
            "inspection_types" => "SELECT id,name FROM inspection_types",
            "maintenance_types" => "SELECT id,name FROM maintenance_types",
            "specialists" => "SELECT u.id,u.full_name AS name FROM users u JOIN roles r ON r.id=u.role_id WHERE r.code='specialist' AND (NOT @active OR u.is_active)",
            "employees" => "SELECT id,full_name AS name FROM users WHERE (NOT @active OR is_active)",
            "wells" => "SELECT id,CONCAT(well_number, ' · ', name) AS name FROM wells WHERE (NOT @active OR NOT is_archived)",
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        return (await repository.Read(sql + " ORDER BY name", ("active",active)))
            .Select(r => new Choice(r.Int("id"),r.Text("name"))).ToList();
    }

    private static async Task<Row> Locked(DbWork db, string table, int id)
    {
        return await db.One($"SELECT * FROM {table} WHERE id=@id", ("id",id))
            ?? throw new RuleException("Запись недоступна. Обновите данные.");
    }

    private static async Task<Row> ActiveWell(DbWork db, int id, bool allowArchived = false)
    {
        var well = await Locked(db,"wells",id);
        Require(allowArchived || !well.Flag("is_archived"), "Скважина находится в архиве.");
        return well;
    }

    public Task SaveSite(int? id, int version, SiteInput input)
    {
        var user = session.Current;
        Manager(user);
        Required(input.Code,"Код",30);
        Required(input.Name,"Наименование",150);
        Length(input.Location,"Местоположение",255);
        return database.Transaction(async db =>
        {
            var before = id is int key ? await Locked(db,"sites",key) : null;
            if (before is not null) CheckVersion(before.Int("version"),version);
            var p = new (string, object?)[] { ("id",id),("v",version),("code",input.Code.Trim()),("name",input.Name.Trim()),
                ("location",input.Location),("description",input.Description) };
            Require(await db.One("SELECT id FROM sites WHERE (code=@code OR name=@name) AND (@id IS NULL OR id<>@id) LIMIT 1",p)
                is null, "Участок с таким кодом или наименованием уже существует.");
            var saved = id ?? await db.Insert("""
                INSERT INTO sites(code,name,location,description) VALUES(@code,@name,@location,@description)
                """,p);
            if (id is not null)
                await db.Execute("""
                    UPDATE sites SET code=@code,name=@name,location=@location,description=@description,version=version+1
                    WHERE id=@id AND version=@v
                    """,p);
            await AuditService.Write(db,user,id is null ? "Добавление участка" : "Редактирование участка","site",saved,
                input.Name,before:before,after:input);
        });
    }

    public Task ArchiveSite(int id, int version, bool archive)
    {
        var user = session.Current;
        Manager(user);
        return database.Transaction(async db =>
        {
            var site = await Locked(db,"sites",id);
            CheckVersion(site.Int("version"),version);
            if (archive)
                Require(await db.One("SELECT id FROM wells WHERE site_id=@id AND NOT is_archived LIMIT 1",("id",id)) is null,
                    "Сначала перенесите или архивируйте активные скважины этого участка.");
            await db.Execute("UPDATE sites SET is_archived=@state,version=version+1 WHERE id=@id AND version=@v",
                ("id",id),("state",archive),("v",version));
            await AuditService.Write(db,user,archive ? "Архивирование участка" : "Восстановление участка","site",id,site.Text("name"),
                before:new { Archived = site.Flag("is_archived") },after:new { Archived = archive });
        });
    }

    public Task SaveWell(int? id, int version, WellInput input)
    {
        var user = session.Current;
        Manager(user);
        ValidateWell(input,DateTime.Today);
        return database.Transaction(async db =>
        {
            var before = id is int key ? await Locked(db,"wells",key) : null;
            if (before is not null) CheckVersion(before.Int("version"),version);
            var site = await Locked(db,"sites",input.Site);
            Require(!site.Flag("is_archived"),"Выберите активный участок.");
            var p = new (string, object?)[] { ("id",id),("v",version),("number",input.Number.Trim()),("name",input.Name.Trim()),("site",input.Site),
                ("type",input.Type),("state",input.Status),("location",input.Location),("depth",input.Depth),
                ("date",input.Commissioning?.Date),("interval",input.Interval),("description",input.Description) };
            Require(await db.One("SELECT id FROM wells WHERE well_number=@number AND (@id IS NULL OR id<>@id) LIMIT 1",p)
                is null, "Скважина с таким номером уже существует.");
            var saved = id ?? await db.Insert("""
                INSERT INTO wells(well_number,name,site_id,type_id,status_id,location,depth,commissioning_date,inspection_interval_days,description)
                VALUES(@number,@name,@site,@type,@state,@location,@depth,@date,@interval,@description)
                """,p);
            if (id is not null)
                await db.Execute("""
                    UPDATE wells SET well_number=@number,name=@name,site_id=@site,type_id=@type,status_id=@state,location=@location,
                    depth=@depth,commissioning_date=@date,inspection_interval_days=@interval,description=@description,version=version+1
                    WHERE id=@id AND version=@v
                    """,p);
            await AuditService.Write(db,user,id is null ? "Добавление скважины" : "Редактирование скважины","well",saved,
                input.Number,saved,before,input);
            if (before is not null && before.Int("status_id") != input.Status)
                await StateAudit(db,user,saved,before.Int("status_id"),input.Status);
        });
    }

    public Task ArchiveWell(int id, int version, bool archive)
    {
        var user = session.Current;
        Manager(user);
        return database.Transaction(async db =>
        {
            var well = await Locked(db,"wells",id);
            CheckVersion(well.Int("version"),version);
            if (archive)
                Require(await db.One("SELECT id FROM inspections WHERE well_id=@id AND open_date IS NOT NULL LIMIT 1",("id",id))
                    is null, "Сначала завершите или отмените незавершенные обследования.");
            else
                Require(!(await Locked(db,"sites",well.Int("site_id"))).Flag("is_archived"),"Сначала восстановите участок.");
            await db.Execute("UPDATE wells SET is_archived=@archive,version=version+1 WHERE id=@id AND version=@v",
                ("id",id),("archive",archive),("v",version));
            await AuditService.Write(db,user,archive ? "Архивирование скважины" : "Восстановление скважины","well",id,
                well.Text("well_number"),id,new { Archived = well.Flag("is_archived") },new { Archived = archive });
        });
    }

    private static Task StateAudit(DbWork db, User user, int well, int old, int next) =>
        AuditService.Write(db,user,"Изменение состояния","well",well,"Изменено техническое состояние",well,
            new { Status = old },new { Status = next });

    private static async Task UpdateState(DbWork db, User user, Row well)
    {
        var id = well.Int("id");
        var latest = await db.One("""
            SELECT state FROM (
                SELECT i.actual_date AS event_date,i.completed_at AS registered,1 AS source,i.id,
                    CASE WHEN i.result='normal' THEN 2 WHEN i.maintenance_required THEN 4 ELSE 3 END AS state,
                    (SELECT MAX(a.id) FROM audit_log a WHERE a.well_id=i.well_id AND a.entity_type='inspection'
                        AND a.entity_id=i.id AND a.action='Завершение обследования') AS audit_order
                FROM inspections i WHERE i.well_id=@id AND i.status_id=3
                UNION ALL
                SELECT m.performed_date,m.created_at,2,m.id,CASE WHEN m.result='resolved' THEN 3 ELSE 4 END,
                    (SELECT MAX(a.id) FROM audit_log a WHERE a.entity_type='maintenance'
                        AND a.entity_id=m.id AND a.action='Регистрация работ')
                FROM maintenance m WHERE m.well_id=@id
            ) events ORDER BY event_date DESC,registered DESC,COALESCE(audit_order,0) DESC,source DESC,id DESC LIMIT 1
            """,("id",id));
        var old = well.Int("status_id");
        var state = latest?.Int("state") ?? Unknown;
        if (old == state) return;
        await db.Execute("UPDATE wells SET status_id=@state,version=version+1 WHERE id=@id",("id",id),("state",state));
        await StateAudit(db,user,id,old,state);
    }

    private static async Task Specialist(DbWork db, int id) =>
        Require(await db.One("""
            SELECT u.id FROM users u JOIN roles r ON r.id=u.role_id WHERE u.id=@id AND u.is_active AND r.code='specialist'
            """,("id",id)) is not null,"Выберите активного специалиста.");

    private static async Task Slot(DbWork db, int well, DateTime date, int? except = null) =>
        Require(await db.One("""
            SELECT id FROM inspections WHERE well_id=@well AND open_date=@date AND (@id IS NULL OR id<>@id) LIMIT 1
            """,("well",well),("date",date.Date),("id",except)) is null,"На эту дату уже есть незавершенное обследование скважины.");

    public Task Plan(PlanInput input)
    {
        var user = session.Current;
        Manager(user);
        Require(input.Date.Date >= DateTime.Today,"Плановая дата не может быть в прошлом.");
        return database.Transaction(async db =>
        {
            await ActiveWell(db,input.Well);
            await Specialist(db,input.Specialist);
            await Slot(db,input.Well,input.Date);
            var id = await db.Insert("""
                INSERT INTO inspections(well_id,type_id,specialist_id,created_by,status_id,planned_date,purpose,comments)
                VALUES(@well,@type,@spec,@user,1,@date,@purpose,@comments)
                """,("well",input.Well),("type",input.Type),("spec",input.Specialist),("user",user.Id),
                ("date",input.Date.Date),("purpose",input.Purpose),("comments",input.Comments));
            await AuditService.Write(db,user,"Планирование","inspection",id,$"Обследование OBS-{id:D6} запланировано",input.Well,after:input);
        });
    }

    public Task Reschedule(int id, int well, int version, DateTime date, int specialist, string reason)
    {
        var user = session.Current;
        Manager(user);
        Require(date.Date >= DateTime.Today,"Плановая дата не может быть в прошлом.");
        Required(reason,"Причина");
        return database.Transaction(async db =>
        {
            await ActiveWell(db,well);
            var before = await Locked(db,"inspections",id);
            CheckInspection(before,well,version);
            Require(before.Int("status_id") == Planned,"Перенос доступен для запланированного обследования.");
            await Specialist(db,specialist);
            await Slot(db,well,date,id);
            await db.Execute("""
                UPDATE inspections SET planned_date=@date,specialist_id=@spec,version=version+1 WHERE id=@id AND version=@v
                """,("date",date.Date),("spec",specialist),("id",id),("v",version));
            await AuditService.Write(db,user,"Перенос обследования","inspection",id,reason,well,
                new { Date = before.Date("planned_date"), Specialist = before.Int("specialist_id") },
                new { Date = date.Date, Specialist = specialist });
        });
    }

    public Task ChangeInspection(int id, int well, int version, bool cancel, string reason = "")
    {
        var user = session.Current;
        if (cancel)
        {
            Manager(user);
            Required(reason,"Причина отмены");
        }
        return database.Transaction(async db =>
        {
            await ActiveWell(db,well);
            var before = await Locked(db,"inspections",id);
            CheckInspection(before,well,version);
            var state = before.Int("status_id");
            if (cancel) Require(IsOpen(state),"Отменить можно только незавершенное обследование.");
            else
            {
                Assigned(user,before.Int("specialist_id"));
                Require(state == Planned,"Обследование уже начато либо закрыто.");
            }
            var next = cancel ? Cancelled : InProgress;
            await db.Execute("""
                UPDATE inspections SET status_id=@next,started_at=CASE WHEN @cancel THEN started_at ELSE NOW() END,
                cancellation_reason=@reason,version=version+1 WHERE id=@id AND version=@v
                """,("next",next),("cancel",cancel),("reason",cancel ? reason : null),("id",id),("v",version));
            await AuditService.Write(db,user,cancel ? "Отмена обследования" : "Начало обследования","inspection",id,
                cancel ? reason : $"Начато обследование OBS-{id:D6}",well,new { Status = state },new { Status = next });
        });
    }

    private static void CheckInspection(Row row, int well, int version)
    {
        Require(row.Int("well_id") == well,"Обследование относится к другой скважине.");
        CheckVersion(row.Int("version"),version);
    }

    public Task SaveResult(int id, int well, int version, ResultInput input, bool correct, string reason)
    {
        var user = session.Current;
        if (correct)
        {
            Manager(user);
            Required(reason,"Причина корректировки");
        }
        InspectionState(input,DateTime.Today);
        return database.Transaction(async db =>
        {
            var wellRow = await ActiveWell(db,well,correct);
            var before = await Locked(db,"inspections",id);
            CheckInspection(before,well,version);
            if (!correct) Assigned(user,before.Int("specialist_id"));
            Require(before.Int("status_id") == (correct ? Completed : InProgress),
                correct ? "Корректировать можно завершенное обследование." : "Обследование должно быть в работе.");
            await db.Execute("""
                UPDATE inspections SET status_id=3,completed_at=COALESCE(completed_at,NOW()),actual_date=@date,
                result=@result,condition_description=@condition,remarks=@remarks,recommendations=@recommendations,
                maintenance_required=@maintenance,comments=@comments,version=version+1 WHERE id=@id AND version=@v
                """,("date",input.Date.Date),("result",input.Result),("condition",input.Condition),("remarks",input.Remarks),
                ("recommendations",input.Recommendations),("maintenance",input.Maintenance),("comments",input.Comments),("id",id),("v",version));
            await AuditService.Write(db,user,correct ? "Корректировка обследования" : "Завершение обследования","inspection",id,
                correct ? reason : $"OBS-{id:D6} · {Labels.Inspection(input.Result)}",well,before,input);
            await UpdateState(db,user,wellRow);
        });
    }

    public Task SaveMaintenance(int? id, int originalWell, int version, MaintenanceInput input, string reason)
    {
        var user = session.Current;
        MaintenanceState(input,DateTime.Today);
        if (id is not null && user.IsManager) Required(reason,"Причина корректировки");
        return database.Transaction(async db =>
        {
            var wells = new Dictionary<int, Row>();
            foreach (var key in new[] { id is null ? input.Well : originalWell, input.Well }.Distinct().Order())
                wells.Add(key,await ActiveWell(db,key,id is not null && (key == originalWell || user.IsManager)));
            var before = id is int keyId ? await Locked(db,"maintenance",keyId) : null;
            if (before is not null)
            {
                CheckVersion(before.Int("version"),version);
                Require(before.Int("well_id") == originalWell,"Запись относится к другой скважине.");
            }
            if (!user.IsManager)
            {
                Require(input.Employee == user.Id && (before is null || before.Int("performed_by") == user.Id),
                    "Специалист может изменять только собственные записи.");
                if (before is not null)
                    Require(input.Well == originalWell && input.Type == before.Int("type_id") && input.Inspection == before.OptionalId("inspection_id") &&
                        input.Date.Date == before.Date("performed_date") && input.Result == before.Text("result") &&
                        input.Remaining == before.Text("remaining_remarks"),"Доступно изменение описания и рекомендаций.");
            }
            if (input.Inspection is int inspection)
                Require(await db.One("SELECT id FROM inspections WHERE id=@id AND well_id=@well",
                    ("id",inspection),("well",input.Well)) is not null,"Обследование должно относиться к выбранной скважине.");
            Require(await db.One("SELECT id FROM users WHERE id=@id AND (is_active OR id=@previous)",
                ("id",input.Employee),("previous",before?.Int("performed_by"))) is not null,"Выберите действующего сотрудника.");
            var p = new (string, object?)[] { ("id",id),("v",version),("well",input.Well),("inspection",input.Inspection),
                ("type",input.Type),("employee",input.Employee),("date",input.Date.Date),("description",input.Description),
                ("result",input.Result),("remaining",input.Remaining),("recommendations",input.Recommendations),("creator",user.Id) };
            var saved = id ?? await db.Insert("""
                INSERT INTO maintenance(well_id,inspection_id,type_id,performed_by,performed_date,description,result,remaining_remarks,recommendations,created_by)
                VALUES(@well,@inspection,@type,@employee,@date,@description,@result,@remaining,@recommendations,@creator)
                """,p);
            if (id is not null)
                await db.Execute("""
                    UPDATE maintenance SET well_id=@well,inspection_id=@inspection,type_id=@type,performed_by=@employee,performed_date=@date,
                    description=@description,result=@result,remaining_remarks=@remaining,recommendations=@recommendations,version=version+1
                    WHERE id=@id AND version=@v
                    """,p);
            var info = id is null ? $"ТО-{saved:D6} · {Labels.Maintenance(input.Result)}" : user.IsManager ? reason : "Изменено описание работ";
            await AuditService.Write(db,user,id is null ? "Регистрация работ" : "Корректировка обслуживания","maintenance",saved,
                info,input.Well,before,input);
            if (id is not null && input.Well != originalWell)
                await AuditService.Write(db,user,"Перенос записи обслуживания","maintenance",saved,reason,originalWell,before,input);
            if (id is null || input.Well != originalWell || before!.Date("performed_date") != input.Date.Date ||
                before.Text("result") != input.Result)
                foreach (var row in wells.Values) await UpdateState(db,user,row);
        });
    }
}

