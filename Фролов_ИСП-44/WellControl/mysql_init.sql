DROP DATABASE IF EXISTS well_control;
CREATE DATABASE well_control CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;
USE well_control;

CREATE TABLE IF NOT EXISTS roles (
 id INT AUTO_INCREMENT PRIMARY KEY, code VARCHAR(30) COLLATE utf8mb4_unicode_ci NOT NULL UNIQUE CHECK (code IN ('manager','specialist')),
 name VARCHAR(100) NOT NULL
);
CREATE TABLE IF NOT EXISTS users (
 id INT AUTO_INCREMENT PRIMARY KEY, role_id INT NOT NULL,
 full_name VARCHAR(150) NOT NULL, login VARCHAR(50) NOT NULL UNIQUE, position VARCHAR(100) NOT NULL,
 is_active BOOLEAN NOT NULL DEFAULT TRUE, created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
 FOREIGN KEY (role_id) REFERENCES roles(id)
);
CREATE TABLE IF NOT EXISTS sites (
 id INT AUTO_INCREMENT PRIMARY KEY, code VARCHAR(30) COLLATE utf8mb4_unicode_ci NOT NULL UNIQUE,
 name VARCHAR(150) COLLATE utf8mb4_unicode_ci NOT NULL UNIQUE, location VARCHAR(255) NOT NULL, description TEXT NOT NULL,
 is_archived BOOLEAN NOT NULL DEFAULT FALSE, created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
 version INT NOT NULL DEFAULT 1
);
CREATE TABLE IF NOT EXISTS well_types (id INT AUTO_INCREMENT PRIMARY KEY, name VARCHAR(100) NOT NULL UNIQUE);
CREATE TABLE IF NOT EXISTS well_statuses (
 id INT AUTO_INCREMENT PRIMARY KEY, code VARCHAR(30) COLLATE utf8mb4_unicode_ci NOT NULL UNIQUE, name VARCHAR(100) NOT NULL
);
CREATE TABLE IF NOT EXISTS wells (
 id INT AUTO_INCREMENT PRIMARY KEY, well_number VARCHAR(50) COLLATE utf8mb4_unicode_ci NOT NULL UNIQUE,
 name VARCHAR(150) NOT NULL, site_id INT NOT NULL, type_id INT NOT NULL, status_id INT NOT NULL,
 location VARCHAR(255) NOT NULL, depth DECIMAL(10,2) NULL CHECK (depth >= 0),
 commissioning_date DATE NULL, inspection_interval_days INT NOT NULL CHECK (inspection_interval_days > 0),
 description TEXT NOT NULL, is_archived BOOLEAN NOT NULL DEFAULT FALSE,
 created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
 updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
 version INT NOT NULL DEFAULT 1,
 FOREIGN KEY (site_id) REFERENCES sites(id), FOREIGN KEY (type_id) REFERENCES well_types(id),
 FOREIGN KEY (status_id) REFERENCES well_statuses(id)
);
CREATE TABLE IF NOT EXISTS inspection_types (id INT AUTO_INCREMENT PRIMARY KEY, name VARCHAR(100) NOT NULL UNIQUE);
CREATE TABLE IF NOT EXISTS inspection_statuses (
 id INT AUTO_INCREMENT PRIMARY KEY, code VARCHAR(30) COLLATE utf8mb4_unicode_ci NOT NULL UNIQUE, name VARCHAR(100) NOT NULL
);
CREATE TABLE IF NOT EXISTS inspections (
 id INT AUTO_INCREMENT PRIMARY KEY, well_id INT NOT NULL, type_id INT NOT NULL,
 specialist_id INT NOT NULL, created_by INT NOT NULL, status_id INT NOT NULL,
 planned_date DATE NOT NULL, started_at DATETIME NULL, actual_date DATE NULL, completed_at DATETIME NULL,
 purpose TEXT NOT NULL, result TEXT CHECK (result IN ('normal','remarks')),
 condition_description TEXT, remarks TEXT, recommendations TEXT, maintenance_required BOOLEAN NOT NULL DEFAULT FALSE,
 cancellation_reason TEXT, comments TEXT NOT NULL, created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
 updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP, version INT NOT NULL DEFAULT 1,
 open_date DATE GENERATED ALWAYS AS (CASE WHEN status_id IN (1,2) THEN planned_date END) STORED,
 UNIQUE (well_id,open_date), UNIQUE (id,well_id),
 FOREIGN KEY (well_id) REFERENCES wells(id), FOREIGN KEY (type_id) REFERENCES inspection_types(id),
 FOREIGN KEY (specialist_id) REFERENCES users(id), FOREIGN KEY (created_by) REFERENCES users(id),
 FOREIGN KEY (status_id) REFERENCES inspection_statuses(id)
);
CREATE TABLE IF NOT EXISTS maintenance_types (id INT AUTO_INCREMENT PRIMARY KEY, name VARCHAR(100) NOT NULL UNIQUE);
CREATE TABLE IF NOT EXISTS maintenance (
 id INT AUTO_INCREMENT PRIMARY KEY, well_id INT NOT NULL, inspection_id INT NULL,
 type_id INT NOT NULL, performed_by INT NOT NULL, performed_date DATE NOT NULL, description TEXT NOT NULL,
 result TEXT NOT NULL CHECK (result IN ('resolved','partially_resolved','unresolved')),
 remaining_remarks TEXT NOT NULL, recommendations TEXT NOT NULL, created_by INT NOT NULL,
 created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
 updated_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP, version INT NOT NULL DEFAULT 1,
 FOREIGN KEY (well_id) REFERENCES wells(id), FOREIGN KEY (inspection_id,well_id) REFERENCES inspections(id,well_id),
 FOREIGN KEY (type_id) REFERENCES maintenance_types(id),
 FOREIGN KEY (performed_by) REFERENCES users(id), FOREIGN KEY (created_by) REFERENCES users(id)
);
CREATE TABLE IF NOT EXISTS audit_log (
 id INT AUTO_INCREMENT PRIMARY KEY, user_id INT NOT NULL, action VARCHAR(100) NOT NULL,
 entity_type VARCHAR(50) NOT NULL, entity_id INT NULL, well_id INT NULL, description TEXT NOT NULL,
 old_values TEXT NULL, new_values TEXT NULL, created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
 FOREIGN KEY (user_id) REFERENCES users(id), FOREIGN KEY (well_id) REFERENCES wells(id)
);

INSERT INTO roles VALUES (1,'specialist','Специалист по надзору'),(2,'manager','Руководитель отдела');
INSERT INTO well_types VALUES (1,'Газовая'),(2,'Разведочная'),(3,'Наблюдательная'),(4,'Нагнетательная'),(5,'Другая');
INSERT INTO well_statuses VALUES (1,'unknown','Не обследована'),(2,'good','Исправна'),(3,'remarks','Есть замечания'),(4,'maintenance','Требует обслуживания');
INSERT INTO inspection_types VALUES (1,'Плановое'),(2,'Внеплановое'),(3,'Повторное'),(4,'Контрольное');
INSERT INTO inspection_statuses VALUES (1,'planned','Запланировано'),(2,'in_progress','В работе'),(3,'completed','Завершено'),(4,'cancelled','Отменено');
INSERT INTO maintenance_types VALUES (1,'Профилактическое обслуживание'),(2,'Диагностика'),(3,'Устранение замечаний'),(4,'Текущий ремонт'),(5,'Замена оборудования'),(6,'Проверка технического состояния'),(7,'Прочие работы');

INSERT INTO users(id,role_id,full_name,login,position) VALUES
 (1,2,'Анна Ветрова','demo-manager','Руководитель отдела'),
 (2,1,'Михаил Соснов','demo-specialist','Специалист по надзору'),
 (3,1,'Ирина Берегова','demo-specialist-2','Специалист по надзору');

INSERT INTO sites(id,code,name,location,description) VALUES
 (1,'УЧ-А','Северный участок','Учебный сектор А','Вымышленный участок'),
 (2,'УЧ-Б','Долинный участок','Учебный сектор Б','Вымышленный участок'),
 (3,'УЧ-В','Лесной участок','Учебный сектор В','Вымышленный участок');

INSERT INTO wells(id,well_number,name,site_id,type_id,status_id,location,depth,commissioning_date,inspection_interval_days,description,is_archived)
WITH RECURSIVE seq(n) AS (SELECT 1 UNION ALL SELECT n+1 FROM seq WHERE n<20)
SELECT n,CONCAT('УЧ-',LPAD(n,3,'0')),CONCAT('Учебная скважина ',LPAD(n,2,'0')),1+(n-1)%3,1+(n-1)%5,
       CASE WHEN n<=7 THEN 2 WHEN n=8 THEN 3 WHEN n=9 THEN 4 ELSE 1 END,
       CONCAT('Учебный сектор ',1+(n-1)%3),1000+n*83.5,DATE_SUB(CURDATE(),INTERVAL 2 YEAR),30,
       'Вымышленный объект для демонстрации',n=20 FROM seq;

INSERT INTO inspections(id,well_id,type_id,specialist_id,created_by,status_id,planned_date,actual_date,completed_at,
 purpose,result,condition_description,remarks,recommendations,maintenance_required,comments)
WITH RECURSIVE seq(n) AS (SELECT 1 UNION ALL SELECT n+1 FROM seq WHERE n<9)
SELECT n,n,1,2+(n%2),1,3,DATE_SUB(CURDATE(),INTERVAL n*9 DAY),DATE_SUB(CURDATE(),INTERVAL n*9 DAY),
 DATE_SUB(NOW(),INTERVAL n*9 DAY),'Плановый осмотр',
 CASE WHEN n<=7 THEN 'normal' ELSE 'remarks' END,'Осмотр выполнен',
 CASE WHEN n>=8 THEN 'Требуется проверка соединения' ELSE '' END,
 CASE WHEN n=9 THEN 'Проверить уплотнение' ELSE '' END,n=9,'Учебные данные' FROM seq;

INSERT INTO inspections(id,well_id,type_id,specialist_id,created_by,status_id,planned_date,started_at,purpose,comments)
WITH RECURSIVE seq(n) AS (SELECT 10 UNION ALL SELECT n+1 FROM seq WHERE n<17)
SELECT n,n,1,2+((n+1)%2),1,CASE WHEN n=11 THEN 2 ELSE 1 END,
 DATE_ADD(CURDATE(),INTERVAL (CASE n WHEN 10 THEN -4 WHEN 11 THEN -1 WHEN 12 THEN 0
 WHEN 13 THEN 1 WHEN 14 THEN 6 WHEN 15 THEN 7 WHEN 16 THEN 29 ELSE 30 END) DAY),
 CASE WHEN n=11 THEN DATE_SUB(NOW(),INTERVAL 1 DAY) END,'Оценка технического состояния','Учебные данные' FROM seq;

INSERT INTO maintenance(well_id,inspection_id,type_id,performed_by,performed_date,description,result,remaining_remarks,recommendations,created_by,created_at)
VALUES(8,8,3,2,DATE_SUB(CURDATE(),INTERVAL 65 DAY),'Выполнена регулировка и устранено замечание','resolved','','Назначить контрольный осмотр',2,DATE_SUB(NOW(),INTERVAL 65 DAY));

INSERT INTO audit_log(user_id,action,entity_type,entity_id,well_id,description,created_at)
SELECT specialist_id,'Завершение обследования','inspection',id,well_id,'Учебный осмотр',completed_at
FROM inspections WHERE status_id=3;
INSERT INTO audit_log(user_id,action,entity_type,entity_id,well_id,description,created_at)
SELECT created_by,'Регистрация работ','maintenance',id,well_id,'Учебное обслуживание',created_at FROM maintenance;
