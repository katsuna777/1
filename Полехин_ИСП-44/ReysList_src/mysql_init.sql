DROP DATABASE IF EXISTS reyslist;
CREATE DATABASE reyslist DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_general_ci;
USE reyslist;

CREATE TABLE drivers (
    id INT AUTO_INCREMENT PRIMARY KEY,
    full_name VARCHAR(150) NOT NULL,
    personnel_number VARCHAR(20) NOT NULL UNIQUE,
    phone VARCHAR(30),
    license_category VARCHAR(20),
    notes TEXT,
    is_active TINYINT NOT NULL DEFAULT 1 CHECK (is_active IN (0, 1)),
    created_at DATETIME NOT NULL
) ENGINE=InnoDB;

CREATE TABLE vehicles (
    id INT AUTO_INCREMENT PRIMARY KEY,
    registration_number VARCHAR(20) NOT NULL UNIQUE,
    inventory_number VARCHAR(20) NOT NULL UNIQUE,
    brand VARCHAR(50) NOT NULL,
    model VARCHAR(50) NOT NULL,
    manufacture_year INT,
    initial_odometer INT NOT NULL DEFAULT 0 CHECK (initial_odometer >= 0),
    notes TEXT,
    is_active TINYINT NOT NULL DEFAULT 1 CHECK (is_active IN (0, 1)),
    created_at DATETIME NOT NULL
) ENGINE=InnoDB;

CREATE TABLE users (
    id INT AUTO_INCREMENT PRIMARY KEY,
    login VARCHAR(50) NOT NULL UNIQUE,
    display_name VARCHAR(150) NOT NULL,
    password_hash VARCHAR(255),
    password_salt VARCHAR(255),
    password_iterations INT,
    role VARCHAR(20) NOT NULL CHECK (role IN ('dispatcher', 'driver')),
    driver_id INT UNIQUE,
    is_active TINYINT NOT NULL DEFAULT 1 CHECK (is_active IN (0, 1)),
    created_at DATETIME NOT NULL,
    demo_quick TINYINT NOT NULL DEFAULT 0 CHECK (demo_quick IN (0, 1)),
    CHECK ((role = 'dispatcher' AND driver_id IS NULL) OR (role = 'driver' AND driver_id IS NOT NULL)),
    CHECK ((password_hash IS NULL AND password_salt IS NULL AND password_iterations IS NULL) OR (password_hash IS NOT NULL AND password_salt IS NOT NULL AND password_iterations > 0)),
    FOREIGN KEY (driver_id) REFERENCES drivers (id)
) ENGINE=InnoDB;

CREATE TABLE trips (
    id INT AUTO_INCREMENT PRIMARY KEY,
    driver_id INT NOT NULL,
    vehicle_id INT NOT NULL,
    created_by INT NOT NULL,
    departure_point VARCHAR(200) NOT NULL,
    destination_point VARCHAR(200) NOT NULL,
    route_description TEXT,
    trip_purpose VARCHAR(200),
    planned_departure DATETIME NOT NULL,
    planned_return DATETIME NOT NULL,
    actual_departure DATETIME,
    actual_return DATETIME,
    odometer_start INT CHECK (odometer_start >= 0),
    odometer_end INT CHECK (odometer_end >= 0),
    fuel_added_centiliters INT CHECK (fuel_added_centiliters >= 0),
    status VARCHAR(20) NOT NULL CHECK (status IN ('planned', 'in_progress', 'completed', 'cancelled')),
    dispatcher_comment TEXT,
    driver_comment TEXT,
    cancellation_reason TEXT,
    cancelled_at DATETIME,
    cancelled_by INT,
    completed_at DATETIME,
    created_at DATETIME NOT NULL,
    updated_at DATETIME NOT NULL,
    revision INT NOT NULL DEFAULT 1 CHECK (revision > 0),
    CHECK (planned_return > planned_departure),
    CHECK (odometer_end >= odometer_start),
    CHECK (actual_return IS NULL OR (actual_departure IS NOT NULL AND actual_return > actual_departure)),
    CHECK (status NOT IN ('in_progress', 'completed') OR (actual_departure IS NOT NULL AND odometer_start IS NOT NULL)),
    CHECK (status <> 'completed' OR (actual_return IS NOT NULL AND odometer_end IS NOT NULL AND fuel_added_centiliters IS NOT NULL AND completed_at IS NOT NULL)),
    CHECK (status <> 'cancelled' OR (cancellation_reason IS NOT NULL AND LENGTH(TRIM(cancellation_reason)) > 0 AND cancelled_by IS NOT NULL AND cancelled_at IS NOT NULL)),
    FOREIGN KEY (driver_id) REFERENCES drivers (id),
    FOREIGN KEY (vehicle_id) REFERENCES vehicles (id),
    FOREIGN KEY (created_by) REFERENCES users (id),
    FOREIGN KEY (cancelled_by) REFERENCES users (id)
) ENGINE=InnoDB;

CREATE TABLE waybills (
    id INT AUTO_INCREMENT PRIMARY KEY,
    trip_id INT NOT NULL UNIQUE,
    issued_by INT NOT NULL,
    issued_at DATETIME NOT NULL,
    driver_name VARCHAR(150) NOT NULL,
    vehicle_name VARCHAR(100) NOT NULL,
    registration_number VARCHAR(20) NOT NULL,
    inventory_number VARCHAR(20) NOT NULL,
    departure_point VARCHAR(200) NOT NULL,
    destination_point VARCHAR(200) NOT NULL,
    route_description TEXT,
    planned_departure DATETIME NOT NULL,
    planned_return DATETIME NOT NULL,
    CHECK (planned_return > planned_departure),
    FOREIGN KEY (trip_id) REFERENCES trips (id),
    FOREIGN KEY (issued_by) REFERENCES users (id)
) ENGINE=InnoDB;

CREATE TABLE change_log (
    id INT AUTO_INCREMENT PRIMARY KEY,
    user_id INT NOT NULL,
    entity_type VARCHAR(20) NOT NULL,
    trip_id INT,
    driver_id INT,
    vehicle_id INT,
    action VARCHAR(30) NOT NULL,
    description TEXT NOT NULL,
    old_values TEXT,
    new_values TEXT,
    reason TEXT,
    created_at DATETIME NOT NULL,
    FOREIGN KEY (user_id) REFERENCES users (id),
    FOREIGN KEY (trip_id) REFERENCES trips (id),
    FOREIGN KEY (driver_id) REFERENCES drivers (id),
    FOREIGN KEY (vehicle_id) REFERENCES vehicles (id)
) ENGINE=InnoDB;

CREATE INDEX trips_driver_plan ON trips (driver_id, status, planned_departure, planned_return);
CREATE INDEX trips_vehicle_plan ON trips (vehicle_id, status, planned_departure, planned_return);
CREATE INDEX trips_plan ON trips (planned_departure);
CREATE INDEX trips_actual ON trips (actual_return);
CREATE INDEX log_trip ON change_log (trip_id, id);

INSERT INTO drivers (id, full_name, personnel_number, license_category, created_at) VALUES
(1, 'Иванов Алексей Викторович', 'В-001', 'B, C', '2026-12-12 12:00:00'),
(2, 'Петров Максим Андреевич', 'В-002', 'B, C', '2026-12-12 12:00:00'),
(3, 'Сидоров Николай Олегович', 'В-003', 'B', '2026-12-12 12:00:00');

INSERT INTO vehicles (id, registration_number, inventory_number, brand, model, manufacture_year, initial_odometer, created_at) VALUES
(1, 'А101АА 00', 'АВ-001', 'ГАЗель', 'NEXT', 2021, 45000, '2026-12-12 12:00:00'),
(2, 'А102АА 00', 'АВ-002', 'Ford', 'Transit', 2020, 61000, '2026-12-12 12:00:00'),
(3, 'А103АА 00', 'АВ-003', 'LADA', 'Largus', 2022, 27000, '2026-12-12 12:00:00'),
(4, 'А104АА 00', 'АВ-004', 'ГАЗ', 'Соболь', 2021, 38000, '2026-12-12 12:00:00');

INSERT INTO users (id, login, display_name, role, driver_id, created_at, demo_quick) VALUES
(1, 'demo.dispatch', 'Орлова Мария Сергеевна', 'dispatcher', NULL, '2026-12-12 12:00:00', 1),
(2, 'demo.driver1', 'Иванов Алексей Викторович', 'driver', 1, '2026-12-12 12:00:00', 1),
(3, 'demo.driver2', 'Петров Максим Андреевич', 'driver', 2, '2026-12-12 12:00:00', 1),
(4, 'demo.driver3', 'Сидоров Николай Олегович', 'driver', 3, '2026-12-12 12:00:00', 1);

INSERT INTO trips (id, driver_id, vehicle_id, created_by, departure_point, destination_point, route_description, trip_purpose, planned_departure, planned_return, actual_departure, actual_return, odometer_start, odometer_end, fuel_added_centiliters, status, created_at, updated_at, completed_at, cancelled_by, cancelled_at, cancellation_reason) VALUES (1, 1, 1, 1, 'База «Абрис»', 'Терминал Север', 'Через районный проезд', 'Доставка учебной партии', '2026-11-22 08:00:00', '2026-11-22 11:00:00', '2026-11-22 08:00:00', '2026-11-22 10:50:00', 45000, 45024, 0, 'completed', '2026-11-21 08:00:00', '2026-12-12 12:00:00', '2026-11-22 10:50:00', NULL, NULL, NULL);
INSERT INTO change_log (user_id, entity_type, trip_id, action, description, created_at) VALUES (1, 'trips', 1, 'Учебный рейс создан', 'Учебный рейс создан · Р-000001', '2026-12-12 12:00:00');
INSERT INTO waybills (id, trip_id, issued_by, issued_at, driver_name, vehicle_name, registration_number, inventory_number, departure_point, destination_point, route_description, planned_departure, planned_return) VALUES (1, 1, 1, '2026-11-21 08:00:00', 'Иванов Алексей Викторович', 'ГАЗель NEXT', 'А101АА 00', 'АВ-001', 'База «Абрис»', 'Терминал Север', 'Через районный проезд', '2026-11-22 08:00:00', '2026-11-22 11:00:00');
INSERT INTO trips (id, driver_id, vehicle_id, created_by, departure_point, destination_point, route_description, trip_purpose, planned_departure, planned_return, actual_departure, actual_return, odometer_start, odometer_end, fuel_added_centiliters, status, created_at, updated_at, completed_at, cancelled_by, cancelled_at, cancellation_reason) VALUES (2, 2, 2, 1, 'База «Абрис»', 'Пункт Озёрный', 'Через районный проезд', 'Доставка учебной партии', '2026-11-23 08:00:00', '2026-11-23 11:00:00', '2026-11-23 08:00:00', '2026-11-23 10:50:00', 61000, 61031, 1275, 'completed', '2026-11-22 08:00:00', '2026-12-12 12:00:00', '2026-11-23 10:50:00', NULL, NULL, NULL);
INSERT INTO change_log (user_id, entity_type, trip_id, action, description, created_at) VALUES (1, 'trips', 2, 'Учебный рейс создан', 'Учебный рейс создан · Р-000002', '2026-12-12 12:00:00');
INSERT INTO waybills (id, trip_id, issued_by, issued_at, driver_name, vehicle_name, registration_number, inventory_number, departure_point, destination_point, route_description, planned_departure, planned_return) VALUES (2, 2, 1, '2026-11-22 08:00:00', 'Петров Максим Андреевич', 'Ford Transit', 'А102АА 00', 'АВ-002', 'База «Абрис»', 'Пункт Озёрный', 'Через районный проезд', '2026-11-23 08:00:00', '2026-11-23 11:00:00');
INSERT INTO trips (id, driver_id, vehicle_id, created_by, departure_point, destination_point, route_description, trip_purpose, planned_departure, planned_return, actual_departure, actual_return, odometer_start, odometer_end, fuel_added_centiliters, status, created_at, updated_at, completed_at, cancelled_by, cancelled_at, cancellation_reason) VALUES (3, 3, 3, 1, 'База «Абрис»', 'Склад Центральный', 'Через районный проезд', 'Доставка учебной партии', '2026-11-24 08:00:00', '2026-11-24 11:00:00', '2026-11-24 08:00:00', '2026-11-24 11:18:00', 27000, 27038, 1300, 'completed', '2026-11-23 08:00:00', '2026-12-12 12:00:00', '2026-11-24 11:18:00', NULL, NULL, NULL);
INSERT INTO change_log (user_id, entity_type, trip_id, action, description, created_at) VALUES (1, 'trips', 3, 'Учебный рейс создан', 'Учебный рейс создан · Р-000003', '2026-12-12 12:00:00');
INSERT INTO waybills (id, trip_id, issued_by, issued_at, driver_name, vehicle_name, registration_number, inventory_number, departure_point, destination_point, route_description, planned_departure, planned_return) VALUES (3, 3, 1, '2026-11-23 08:00:00', 'Сидоров Николай Олегович', 'LADA Largus', 'А103АА 00', 'АВ-003', 'База «Абрис»', 'Склад Центральный', 'Через районный проезд', '2026-11-24 08:00:00', '2026-11-24 11:00:00');
INSERT INTO trips (id, driver_id, vehicle_id, created_by, departure_point, destination_point, route_description, trip_purpose, planned_departure, planned_return, actual_departure, actual_return, odometer_start, odometer_end, fuel_added_centiliters, status, created_at, updated_at, completed_at, cancelled_by, cancelled_at, cancellation_reason) VALUES (4, 1, 4, 1, 'База «Абрис»', 'Пункт Луч', 'Через районный проезд', 'Доставка учебной партии', '2026-11-25 08:00:00', '2026-11-25 11:00:00', '2026-11-25 08:00:00', '2026-11-25 10:50:00', 38000, 38045, 0, 'completed', '2026-11-24 08:00:00', '2026-12-12 12:00:00', '2026-11-25 10:50:00', NULL, NULL, NULL);
INSERT INTO change_log (user_id, entity_type, trip_id, action, description, created_at) VALUES (1, 'trips', 4, 'Учебный рейс создан', 'Учебный рейс создан · Р-000004', '2026-12-12 12:00:00');
INSERT INTO waybills (id, trip_id, issued_by, issued_at, driver_name, vehicle_name, registration_number, inventory_number, departure_point, destination_point, route_description, planned_departure, planned_return) VALUES (4, 4, 1, '2026-11-24 08:00:00', 'Иванов Алексей Викторович', 'ГАЗ Соболь', 'А104АА 00', 'АВ-004', 'База «Абрис»', 'Пункт Луч', 'Через районный проезд', '2026-11-25 08:00:00', '2026-11-25 11:00:00');
INSERT INTO trips (id, driver_id, vehicle_id, created_by, departure_point, destination_point, route_description, trip_purpose, planned_departure, planned_return, actual_departure, actual_return, odometer_start, odometer_end, fuel_added_centiliters, status, created_at, updated_at, completed_at, cancelled_by, cancelled_at, cancellation_reason) VALUES (5, 2, 1, 1, 'База «Абрис»', 'Терминал Восток', 'Через районный проезд', 'Доставка учебной партии', '2026-11-26 08:00:00', '2026-11-26 11:00:00', '2026-11-26 08:00:00', '2026-11-26 10:50:00', 45024, 45076, 1350, 'completed', '2026-11-25 08:00:00', '2026-12-12 12:00:00', '2026-11-26 10:50:00', NULL, NULL, NULL);
INSERT INTO change_log (user_id, entity_type, trip_id, action, description, created_at) VALUES (1, 'trips', 5, 'Учебный рейс создан', 'Учебный рейс создан · Р-000005', '2026-12-12 12:00:00');
INSERT INTO waybills (id, trip_id, issued_by, issued_at, driver_name, vehicle_name, registration_number, inventory_number, departure_point, destination_point, route_description, planned_departure, planned_return) VALUES (5, 5, 1, '2026-11-25 08:00:00', 'Петров Максим Андреевич', 'ГАЗель NEXT', 'А101АА 00', 'АВ-001', 'База «Абрис»', 'Терминал Восток', 'Через районный проезд', '2026-11-26 08:00:00', '2026-11-26 11:00:00');
INSERT INTO trips (id, driver_id, vehicle_id, created_by, departure_point, destination_point, route_description, trip_purpose, planned_departure, planned_return, actual_departure, actual_return, odometer_start, odometer_end, fuel_added_centiliters, status, created_at, updated_at, completed_at, cancelled_by, cancelled_at, cancellation_reason) VALUES (6, 3, 2, 1, 'База «Абрис»', 'Терминал Север', 'Через районный проезд', 'Доставка учебной партии', '2026-11-27 08:00:00', '2026-11-27 11:00:00', '2026-11-27 08:00:00', '2026-11-27 10:50:00', 61031, 61090, 1375, 'completed', '2026-11-26 08:00:00', '2026-12-12 12:00:00', '2026-11-27 10:50:00', NULL, NULL, NULL);
INSERT INTO change_log (user_id, entity_type, trip_id, action, description, created_at) VALUES (1, 'trips', 6, 'Учебный рейс создан', 'Учебный рейс создан · Р-000006', '2026-12-12 12:00:00');
INSERT INTO waybills (id, trip_id, issued_by, issued_at, driver_name, vehicle_name, registration_number, inventory_number, departure_point, destination_point, route_description, planned_departure, planned_return) VALUES (6, 6, 1, '2026-11-26 08:00:00', 'Сидоров Николай Олегович', 'Ford Transit', 'А102АА 00', 'АВ-002', 'База «Абрис»', 'Терминал Север', 'Через районный проезд', '2026-11-27 08:00:00', '2026-11-27 11:00:00');
INSERT INTO trips (id, driver_id, vehicle_id, created_by, departure_point, destination_point, route_description, trip_purpose, planned_departure, planned_return, actual_departure, actual_return, odometer_start, odometer_end, fuel_added_centiliters, status, created_at, updated_at, completed_at, cancelled_by, cancelled_at, cancellation_reason) VALUES (7, 1, 3, 1, 'База «Абрис»', 'Пункт Озёрный', 'Через районный проезд', 'Доставка учебной партии', '2026-11-28 08:00:00', '2026-11-28 11:00:00', '2026-11-28 08:00:00', '2026-11-28 11:18:00', 27038, 27104, 0, 'completed', '2026-11-27 08:00:00', '2026-12-12 12:00:00', '2026-11-28 11:18:00', NULL, NULL, NULL);
INSERT INTO change_log (user_id, entity_type, trip_id, action, description, created_at) VALUES (1, 'trips', 7, 'Учебный рейс создан', 'Учебный рейс создан · Р-000007', '2026-12-12 12:00:00');
INSERT INTO waybills (id, trip_id, issued_by, issued_at, driver_name, vehicle_name, registration_number, inventory_number, departure_point, destination_point, route_description, planned_departure, planned_return) VALUES (7, 7, 1, '2026-11-27 08:00:00', 'Иванов Алексей Викторович', 'LADA Largus', 'А103АА 00', 'АВ-003', 'База «Абрис»', 'Пункт Озёрный', 'Через районный проезд', '2026-11-28 08:00:00', '2026-11-28 11:00:00');
INSERT INTO trips (id, driver_id, vehicle_id, created_by, departure_point, destination_point, route_description, trip_purpose, planned_departure, planned_return, actual_departure, actual_return, odometer_start, odometer_end, fuel_added_centiliters, status, created_at, updated_at, completed_at, cancelled_by, cancelled_at, cancellation_reason) VALUES (8, 2, 4, 1, 'База «Абрис»', 'Склад Центральный', 'Через районный проезд', 'Доставка учебной партии', '2026-11-29 08:00:00', '2026-11-29 11:00:00', '2026-11-29 08:00:00', '2026-11-29 10:50:00', 38045, 38118, 1425, 'completed', '2026-11-28 08:00:00', '2026-12-12 12:00:00', '2026-11-29 10:50:00', NULL, NULL, NULL);
INSERT INTO change_log (user_id, entity_type, trip_id, action, description, created_at) VALUES (1, 'trips', 8, 'Учебный рейс создан', 'Учебный рейс создан · Р-000008', '2026-12-12 12:00:00');
INSERT INTO waybills (id, trip_id, issued_by, issued_at, driver_name, vehicle_name, registration_number, inventory_number, departure_point, destination_point, route_description, planned_departure, planned_return) VALUES (8, 8, 1, '2026-11-28 08:00:00', 'Петров Максим Андреевич', 'ГАЗ Соболь', 'А104АА 00', 'АВ-004', 'База «Абрис»', 'Склад Центральный', 'Через районный проезд', '2026-11-29 08:00:00', '2026-11-29 11:00:00');
INSERT INTO trips (id, driver_id, vehicle_id, created_by, departure_point, destination_point, route_description, trip_purpose, planned_departure, planned_return, actual_departure, actual_return, odometer_start, odometer_end, fuel_added_centiliters, status, created_at, updated_at, completed_at, cancelled_by, cancelled_at, cancellation_reason) VALUES (9, 3, 1, 1, 'База «Абрис»', 'Пункт Луч', 'Через районный проезд', 'Доставка учебной партии', '2026-11-30 08:00:00', '2026-11-30 11:00:00', '2026-11-30 08:00:00', '2026-11-30 10:50:00', 45076, 45156, 1450, 'completed', '2026-11-29 08:00:00', '2026-12-12 12:00:00', '2026-11-30 10:50:00', NULL, NULL, NULL);
INSERT INTO change_log (user_id, entity_type, trip_id, action, description, created_at) VALUES (1, 'trips', 9, 'Учебный рейс создан', 'Учебный рейс создан · Р-000009', '2026-12-12 12:00:00');
INSERT INTO waybills (id, trip_id, issued_by, issued_at, driver_name, vehicle_name, registration_number, inventory_number, departure_point, destination_point, route_description, planned_departure, planned_return) VALUES (9, 9, 1, '2026-11-29 08:00:00', 'Сидоров Николай Олегович', 'ГАЗель NEXT', 'А101АА 00', 'АВ-001', 'База «Абрис»', 'Пункт Луч', 'Через районный проезд', '2026-11-30 08:00:00', '2026-11-30 11:00:00');
INSERT INTO trips (id, driver_id, vehicle_id, created_by, departure_point, destination_point, route_description, trip_purpose, planned_departure, planned_return, actual_departure, actual_return, odometer_start, odometer_end, fuel_added_centiliters, status, created_at, updated_at, completed_at, cancelled_by, cancelled_at, cancellation_reason) VALUES (10, 1, 2, 1, 'База «Абрис»', 'Терминал Восток', 'Через районный проезд', 'Доставка учебной партии', '2026-12-01 08:00:00', '2026-12-01 11:00:00', '2026-12-01 08:00:00', '2026-12-01 10:50:00', 61090, 61177, 0, 'completed', '2026-11-30 08:00:00', '2026-12-12 12:00:00', '2026-12-01 10:50:00', NULL, NULL, NULL);
INSERT INTO change_log (user_id, entity_type, trip_id, action, description, created_at) VALUES (1, 'trips', 10, 'Учебный рейс создан', 'Учебный рейс создан · Р-000010', '2026-12-12 12:00:00');
INSERT INTO waybills (id, trip_id, issued_by, issued_at, driver_name, vehicle_name, registration_number, inventory_number, departure_point, destination_point, route_description, planned_departure, planned_return) VALUES (10, 10, 1, '2026-11-30 08:00:00', 'Иванов Алексей Викторович', 'Ford Transit', 'А102АА 00', 'АВ-002', 'База «Абрис»', 'Терминал Восток', 'Через районный проезд', '2026-12-01 08:00:00', '2026-12-01 11:00:00');
INSERT INTO trips (id, driver_id, vehicle_id, created_by, departure_point, destination_point, route_description, trip_purpose, planned_departure, planned_return, actual_departure, actual_return, odometer_start, odometer_end, fuel_added_centiliters, status, created_at, updated_at, completed_at, cancelled_by, cancelled_at, cancellation_reason) VALUES (11, 2, 3, 1, 'База «Абрис»', 'Терминал Север', 'Через районный проезд', 'Доставка учебной партии', '2026-12-02 08:00:00', '2026-12-02 11:00:00', '2026-12-02 08:00:00', '2026-12-02 11:18:00', 27104, 27198, 1500, 'completed', '2026-12-01 08:00:00', '2026-12-12 12:00:00', '2026-12-02 11:18:00', NULL, NULL, NULL);
INSERT INTO change_log (user_id, entity_type, trip_id, action, description, created_at) VALUES (1, 'trips', 11, 'Учебный рейс создан', 'Учебный рейс создан · Р-000011', '2026-12-12 12:00:00');
INSERT INTO waybills (id, trip_id, issued_by, issued_at, driver_name, vehicle_name, registration_number, inventory_number, departure_point, destination_point, route_description, planned_departure, planned_return) VALUES (11, 11, 1, '2026-12-01 08:00:00', 'Петров Максим Андреевич', 'LADA Largus', 'А103АА 00', 'АВ-003', 'База «Абрис»', 'Терминал Север', 'Через районный проезд', '2026-12-02 08:00:00', '2026-12-02 11:00:00');
INSERT INTO trips (id, driver_id, vehicle_id, created_by, departure_point, destination_point, route_description, trip_purpose, planned_departure, planned_return, actual_departure, actual_return, odometer_start, odometer_end, fuel_added_centiliters, status, created_at, updated_at, completed_at, cancelled_by, cancelled_at, cancellation_reason) VALUES (12, 3, 4, 1, 'База «Абрис»', 'Пункт Озёрный', 'Через районный проезд', 'Доставка учебной партии', '2026-12-03 08:00:00', '2026-12-03 11:00:00', '2026-12-03 08:00:00', '2026-12-03 10:50:00', 38118, 38219, 1525, 'completed', '2026-12-02 08:00:00', '2026-12-12 12:00:00', '2026-12-03 10:50:00', NULL, NULL, NULL);
INSERT INTO change_log (user_id, entity_type, trip_id, action, description, created_at) VALUES (1, 'trips', 12, 'Учебный рейс создан', 'Учебный рейс создан · Р-000012', '2026-12-12 12:00:00');
INSERT INTO waybills (id, trip_id, issued_by, issued_at, driver_name, vehicle_name, registration_number, inventory_number, departure_point, destination_point, route_description, planned_departure, planned_return) VALUES (12, 12, 1, '2026-12-02 08:00:00', 'Сидоров Николай Олегович', 'ГАЗ Соболь', 'А104АА 00', 'АВ-004', 'База «Абрис»', 'Пункт Озёрный', 'Через районный проезд', '2026-12-03 08:00:00', '2026-12-03 11:00:00');
INSERT INTO trips (id, driver_id, vehicle_id, created_by, departure_point, destination_point, route_description, trip_purpose, planned_departure, planned_return, actual_departure, actual_return, odometer_start, odometer_end, fuel_added_centiliters, status, created_at, updated_at, completed_at, cancelled_by, cancelled_at, cancellation_reason) VALUES (13, 1, 1, 1, 'База «Абрис»', 'Склад Центральный', 'Через районный проезд', 'Доставка учебной партии', '2026-12-04 08:00:00', '2026-12-04 11:00:00', '2026-12-04 08:00:00', '2026-12-04 10:50:00', 45156, 45264, 0, 'completed', '2026-12-03 08:00:00', '2026-12-12 12:00:00', '2026-12-04 10:50:00', NULL, NULL, NULL);
INSERT INTO change_log (user_id, entity_type, trip_id, action, description, created_at) VALUES (1, 'trips', 13, 'Учебный рейс создан', 'Учебный рейс создан · Р-000013', '2026-12-12 12:00:00');
INSERT INTO waybills (id, trip_id, issued_by, issued_at, driver_name, vehicle_name, registration_number, inventory_number, departure_point, destination_point, route_description, planned_departure, planned_return) VALUES (13, 13, 1, '2026-12-03 08:00:00', 'Иванов Алексей Викторович', 'ГАЗель NEXT', 'А101АА 00', 'АВ-001', 'База «Абрис»', 'Склад Центральный', 'Через районный проезд', '2026-12-04 08:00:00', '2026-12-04 11:00:00');
INSERT INTO trips (id, driver_id, vehicle_id, created_by, departure_point, destination_point, route_description, trip_purpose, planned_departure, planned_return, actual_departure, actual_return, odometer_start, odometer_end, fuel_added_centiliters, status, created_at, updated_at, completed_at, cancelled_by, cancelled_at, cancellation_reason) VALUES (14, 2, 2, 1, 'База «Абрис»', 'Пункт Луч', 'Через районный проезд', 'Доставка учебной партии', '2026-12-05 08:00:00', '2026-12-05 11:00:00', '2026-12-05 08:00:00', '2026-12-05 10:50:00', 61177, 61292, 1575, 'completed', '2026-12-04 08:00:00', '2026-12-12 12:00:00', '2026-12-05 10:50:00', NULL, NULL, NULL);
INSERT INTO change_log (user_id, entity_type, trip_id, action, description, created_at) VALUES (1, 'trips', 14, 'Учебный рейс создан', 'Учебный рейс создан · Р-000014', '2026-12-12 12:00:00');
INSERT INTO waybills (id, trip_id, issued_by, issued_at, driver_name, vehicle_name, registration_number, inventory_number, departure_point, destination_point, route_description, planned_departure, planned_return) VALUES (14, 14, 1, '2026-12-04 08:00:00', 'Петров Максим Андреевич', 'Ford Transit', 'А102АА 00', 'АВ-002', 'База «Абрис»', 'Пункт Луч', 'Через районный проезд', '2026-12-05 08:00:00', '2026-12-05 11:00:00');
INSERT INTO trips (id, driver_id, vehicle_id, created_by, departure_point, destination_point, route_description, trip_purpose, planned_departure, planned_return, actual_departure, actual_return, odometer_start, odometer_end, fuel_added_centiliters, status, created_at, updated_at, completed_at, cancelled_by, cancelled_at, cancellation_reason) VALUES (15, 3, 3, 1, 'База «Абрис»', 'Терминал Восток', 'Через районный проезд', 'Доставка учебной партии', '2026-12-06 08:00:00', '2026-12-06 11:00:00', '2026-12-06 08:00:00', '2026-12-06 11:18:00', 27198, 27320, 1600, 'completed', '2026-12-05 08:00:00', '2026-12-12 12:00:00', '2026-12-06 11:18:00', NULL, NULL, NULL);
INSERT INTO change_log (user_id, entity_type, trip_id, action, description, created_at) VALUES (1, 'trips', 15, 'Учебный рейс создан', 'Учебный рейс создан · Р-000015', '2026-12-12 12:00:00');
INSERT INTO waybills (id, trip_id, issued_by, issued_at, driver_name, vehicle_name, registration_number, inventory_number, departure_point, destination_point, route_description, planned_departure, planned_return) VALUES (15, 15, 1, '2026-12-05 08:00:00', 'Сидоров Николай Олегович', 'LADA Largus', 'А103АА 00', 'АВ-003', 'База «Абрис»', 'Терминал Восток', 'Через районный проезд', '2026-12-06 08:00:00', '2026-12-06 11:00:00');
INSERT INTO trips (id, driver_id, vehicle_id, created_by, departure_point, destination_point, route_description, trip_purpose, planned_departure, planned_return, actual_departure, actual_return, odometer_start, odometer_end, fuel_added_centiliters, status, created_at, updated_at, completed_at, cancelled_by, cancelled_at, cancellation_reason) VALUES (16, 1, 4, 1, 'База «Абрис»', 'Терминал Север', 'Через районный проезд', 'Доставка учебной партии', '2026-12-07 22:00:00', '2026-12-08 02:00:00', '2026-12-07 22:00:00', '2026-12-08 02:18:00', 38219, 38348, 0, 'completed', '2026-12-06 22:00:00', '2026-12-12 12:00:00', '2026-12-08 02:18:00', NULL, NULL, NULL);
INSERT INTO change_log (user_id, entity_type, trip_id, action, description, created_at) VALUES (1, 'trips', 16, 'Учебный рейс создан', 'Учебный рейс создан · Р-000016', '2026-12-12 12:00:00');
INSERT INTO waybills (id, trip_id, issued_by, issued_at, driver_name, vehicle_name, registration_number, inventory_number, departure_point, destination_point, route_description, planned_departure, planned_return) VALUES (16, 16, 1, '2026-12-06 22:00:00', 'Иванов Алексей Викторович', 'ГАЗ Соболь', 'А104АА 00', 'АВ-004', 'База «Абрис»', 'Терминал Север', 'Через районный проезд', '2026-12-07 22:00:00', '2026-12-08 02:00:00');
INSERT INTO trips (id, driver_id, vehicle_id, created_by, departure_point, destination_point, route_description, trip_purpose, planned_departure, planned_return, actual_departure, actual_return, odometer_start, odometer_end, fuel_added_centiliters, status, created_at, updated_at, completed_at, cancelled_by, cancelled_at, cancellation_reason) VALUES (17, 2, 2, 1, 'База «Абрис»', 'Склад Центральный', 'Через районный проезд', 'Доставка учебной партии', '2026-12-12 10:00:00', '2026-12-12 11:30:00', '2026-12-12 10:00:00', NULL, 61292, NULL, NULL, 'in_progress', '2026-12-11 10:00:00', '2026-12-12 12:00:00', NULL, NULL, NULL, NULL);
INSERT INTO change_log (user_id, entity_type, trip_id, action, description, created_at) VALUES (1, 'trips', 17, 'Учебный рейс создан', 'Учебный рейс создан · Р-000017', '2026-12-12 12:00:00');
INSERT INTO waybills (id, trip_id, issued_by, issued_at, driver_name, vehicle_name, registration_number, inventory_number, departure_point, destination_point, route_description, planned_departure, planned_return) VALUES (17, 17, 1, '2026-12-11 10:00:00', 'Петров Максим Андреевич', 'Ford Transit', 'А102АА 00', 'АВ-002', 'База «Абрис»', 'Склад Центральный', 'Через районный проезд', '2026-12-12 10:00:00', '2026-12-12 11:30:00');
INSERT INTO trips (id, driver_id, vehicle_id, created_by, departure_point, destination_point, route_description, trip_purpose, planned_departure, planned_return, actual_departure, actual_return, odometer_start, odometer_end, fuel_added_centiliters, status, created_at, updated_at, completed_at, cancelled_by, cancelled_at, cancellation_reason) VALUES (18, 1, 1, 1, 'База «Абрис»', 'Терминал Север', 'Через районный проезд', 'Доставка учебной партии', '2026-12-12 10:00:00', '2026-12-12 12:00:00', NULL, NULL, NULL, NULL, NULL, 'planned', '2026-12-11 10:00:00', '2026-12-12 12:00:00', NULL, NULL, NULL, NULL);
INSERT INTO change_log (user_id, entity_type, trip_id, action, description, created_at) VALUES (1, 'trips', 18, 'Учебный рейс создан', 'Учебный рейс создан · Р-000018', '2026-12-12 12:00:00');
INSERT INTO waybills (id, trip_id, issued_by, issued_at, driver_name, vehicle_name, registration_number, inventory_number, departure_point, destination_point, route_description, planned_departure, planned_return) VALUES (18, 18, 1, '2026-12-11 10:00:00', 'Иванов Алексей Викторович', 'ГАЗель NEXT', 'А101АА 00', 'АВ-001', 'База «Абрис»', 'Терминал Север', 'Через районный проезд', '2026-12-12 10:00:00', '2026-12-12 12:00:00');
INSERT INTO trips (id, driver_id, vehicle_id, created_by, departure_point, destination_point, route_description, trip_purpose, planned_departure, planned_return, actual_departure, actual_return, odometer_start, odometer_end, fuel_added_centiliters, status, created_at, updated_at, completed_at, cancelled_by, cancelled_at, cancellation_reason) VALUES (19, 3, 3, 1, 'База «Абрис»', 'Пункт Озёрный', 'Через районный проезд', 'Доставка учебной партии', '2026-12-12 14:00:00', '2026-12-12 17:00:00', NULL, NULL, NULL, NULL, NULL, 'planned', '2026-12-11 14:00:00', '2026-12-12 12:00:00', NULL, NULL, NULL, NULL);
INSERT INTO change_log (user_id, entity_type, trip_id, action, description, created_at) VALUES (1, 'trips', 19, 'Учебный рейс создан', 'Учебный рейс создан · Р-000019', '2026-12-12 12:00:00');
INSERT INTO trips (id, driver_id, vehicle_id, created_by, departure_point, destination_point, route_description, trip_purpose, planned_departure, planned_return, actual_departure, actual_return, odometer_start, odometer_end, fuel_added_centiliters, status, created_at, updated_at, completed_at, cancelled_by, cancelled_at, cancellation_reason) VALUES (20, 1, 4, 1, 'База «Абрис»', 'Пункт Луч', 'Через районный проезд', 'Доставка учебной партии', '2026-12-13 09:00:00', '2026-12-13 13:00:00', NULL, NULL, NULL, NULL, NULL, 'planned', '2026-12-12 09:00:00', '2026-12-12 12:00:00', NULL, NULL, NULL, NULL);
INSERT INTO change_log (user_id, entity_type, trip_id, action, description, created_at) VALUES (1, 'trips', 20, 'Учебный рейс создан', 'Учебный рейс создан · Р-000020', '2026-12-12 12:00:00');
INSERT INTO waybills (id, trip_id, issued_by, issued_at, driver_name, vehicle_name, registration_number, inventory_number, departure_point, destination_point, route_description, planned_departure, planned_return) VALUES (19, 20, 1, '2026-12-12 09:00:00', 'Иванов Алексей Викторович', 'ГАЗ Соболь', 'А104АА 00', 'АВ-004', 'База «Абрис»', 'Пункт Луч', 'Через районный проезд', '2026-12-13 09:00:00', '2026-12-13 13:00:00');
INSERT INTO trips (id, driver_id, vehicle_id, created_by, departure_point, destination_point, route_description, trip_purpose, planned_departure, planned_return, actual_departure, actual_return, odometer_start, odometer_end, fuel_added_centiliters, status, created_at, updated_at, completed_at, cancelled_by, cancelled_at, cancellation_reason) VALUES (21, 2, 3, 1, 'База «Абрис»', 'Терминал Восток', 'Через районный проезд', 'Доставка учебной партии', '2026-12-13 10:00:00', '2026-12-13 14:00:00', NULL, NULL, NULL, NULL, NULL, 'planned', '2026-12-12 10:00:00', '2026-12-12 12:00:00', NULL, NULL, NULL, NULL);
INSERT INTO change_log (user_id, entity_type, trip_id, action, description, created_at) VALUES (1, 'trips', 21, 'Учебный рейс создан', 'Учебный рейс создан · Р-000021', '2026-12-12 12:00:00');
INSERT INTO waybills (id, trip_id, issued_by, issued_at, driver_name, vehicle_name, registration_number, inventory_number, departure_point, destination_point, route_description, planned_departure, planned_return) VALUES (20, 21, 1, '2026-12-12 10:00:00', 'Петров Максим Андреевич', 'LADA Largus', 'А103АА 00', 'АВ-003', 'База «Абрис»', 'Терминал Восток', 'Через районный проезд', '2026-12-13 10:00:00', '2026-12-13 14:00:00');
INSERT INTO trips (id, driver_id, vehicle_id, created_by, departure_point, destination_point, route_description, trip_purpose, planned_departure, planned_return, actual_departure, actual_return, odometer_start, odometer_end, fuel_added_centiliters, status, created_at, updated_at, completed_at, cancelled_by, cancelled_at, cancellation_reason) VALUES (22, 3, 1, 1, 'База «Абрис»', 'Склад Центральный', 'Через районный проезд', 'Доставка учебной партии', '2026-12-14 11:00:00', '2026-12-14 15:00:00', NULL, NULL, NULL, NULL, NULL, 'planned', '2026-12-13 11:00:00', '2026-12-12 12:00:00', NULL, NULL, NULL, NULL);
INSERT INTO change_log (user_id, entity_type, trip_id, action, description, created_at) VALUES (1, 'trips', 22, 'Учебный рейс создан', 'Учебный рейс создан · Р-000022', '2026-12-12 12:00:00');
INSERT INTO waybills (id, trip_id, issued_by, issued_at, driver_name, vehicle_name, registration_number, inventory_number, departure_point, destination_point, route_description, planned_departure, planned_return) VALUES (21, 22, 1, '2026-12-13 11:00:00', 'Сидоров Николай Олегович', 'ГАЗель NEXT', 'А101АА 00', 'АВ-001', 'База «Абрис»', 'Склад Центральный', 'Через районный проезд', '2026-12-14 11:00:00', '2026-12-14 15:00:00');
INSERT INTO trips (id, driver_id, vehicle_id, created_by, departure_point, destination_point, route_description, trip_purpose, planned_departure, planned_return, actual_departure, actual_return, odometer_start, odometer_end, fuel_added_centiliters, status, created_at, updated_at, completed_at, cancelled_by, cancelled_at, cancellation_reason) VALUES (23, 1, 1, 1, 'База «Абрис»', 'Терминал Восток', 'Через районный проезд', 'Доставка учебной партии', '2026-12-12 07:00:00', '2026-12-12 10:00:00', NULL, NULL, NULL, NULL, NULL, 'cancelled', '2026-12-11 07:00:00', '2026-12-12 12:00:00', NULL, 1, '2026-12-12 12:00:00', 'Изменился график учебной доставки');
INSERT INTO change_log (user_id, entity_type, trip_id, action, description, created_at) VALUES (1, 'trips', 23, 'Учебный рейс создан', 'Учебный рейс создан · Р-000023', '2026-12-12 12:00:00');
INSERT INTO waybills (id, trip_id, issued_by, issued_at, driver_name, vehicle_name, registration_number, inventory_number, departure_point, destination_point, route_description, planned_departure, planned_return) VALUES (22, 23, 1, '2026-12-11 07:00:00', 'Иванов Алексей Викторович', 'ГАЗель NEXT', 'А101АА 00', 'АВ-001', 'База «Абрис»', 'Терминал Восток', 'Через районный проезд', '2026-12-12 07:00:00', '2026-12-12 10:00:00');
