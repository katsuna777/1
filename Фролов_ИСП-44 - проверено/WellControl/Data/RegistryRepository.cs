namespace WellControl.Data;

public sealed class RegistryRepository(Database database)
{
    public const string WellsSql = """
        SELECT w.*,s.name AS site,t.name AS type,ws.name AS status,
               last.done AS last_date, DATE_ADD(last.done, INTERVAL w.inspection_interval_days DAY) AS recommended,
               next.planned_date AS next_date,u.full_name AS specialist,next.id AS next_id,
               EXISTS(SELECT 1 FROM inspections i WHERE i.well_id=w.id AND i.open_date<CURDATE()) AS overdue
        FROM wells w
        JOIN sites s ON s.id=w.site_id JOIN well_types t ON t.id=w.type_id JOIN well_statuses ws ON ws.id=w.status_id
        LEFT JOIN (SELECT well_id,MAX(actual_date) AS done FROM inspections WHERE status_id=3 GROUP BY well_id) last ON last.well_id=w.id
        LEFT JOIN inspections next ON next.id=(
            SELECT i.id FROM inspections i WHERE i.well_id=w.id AND i.open_date IS NOT NULL
            ORDER BY i.open_date,i.id LIMIT 1)
        LEFT JOIN users u ON u.id=next.specialist_id
        """;
    public const string InspectionsSql = """
        SELECT i.*,CONCAT('OBS-', LPAD(i.id, 6, '0')) AS number,
               w.well_number AS well,w.name AS well_name,w.site_id,s.name AS site,t.name AS type,
               u.full_name AS specialist, CASE WHEN i.open_date<CURDATE() THEN 'Просрочено' ELSE st.name END AS status,
               DATEDIFF(i.planned_date, CURDATE()) AS days,
               CASE i.result WHEN 'normal' THEN 'Норма' WHEN 'remarks' THEN 'Есть замечания' END AS result_name
        FROM inspections i JOIN wells w ON w.id=i.well_id JOIN sites s ON s.id=w.site_id
        JOIN inspection_types t ON t.id=i.type_id JOIN inspection_statuses st ON st.id=i.status_id
        JOIN users u ON u.id=i.specialist_id
        """;
    public const string MaintenanceSql = """
        SELECT m.*,CONCAT('ТО-', LPAD(m.id, 6, '0')) AS number,
               w.well_number AS well,w.site_id,s.name AS site,t.name AS type,u.full_name AS employee,
               CASE m.result WHEN 'resolved' THEN 'Работы выполнены, замечания устранены'
                 WHEN 'partially_resolved' THEN 'Замечания устранены частично' ELSE 'Замечания не устранены' END AS result_name
        FROM maintenance m JOIN wells w ON w.id=m.well_id JOIN sites s ON s.id=w.site_id
        JOIN maintenance_types t ON t.id=m.type_id JOIN users u ON u.id=m.performed_by
        """;
    public const string AuditSql = """
        SELECT a.*,u.full_name AS employee FROM audit_log a JOIN users u ON u.id=a.user_id
        """;

    public async Task<List<Row>> Read(string sql, params (string, object?)[] args)
    {
        await using var db = await database.Open();
        return await db.Query(sql, args);
    }
}

