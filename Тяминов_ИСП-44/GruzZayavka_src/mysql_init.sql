DROP DATABASE IF EXISTS gruz_zayavka;
CREATE DATABASE gruz_zayavka CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;
USE gruz_zayavka;

CREATE TABLE metadata (
    kind VARCHAR(16) NOT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE users (
    login VARCHAR(32) PRIMARY KEY CHECK (login IN ('manager', 'dispatcher')),
    salt VARBINARY(32),
    hash VARBINARY(64)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE Clients (
    id BIGINT AUTO_INCREMENT PRIMARY KEY,
    name VARCHAR(200) NOT NULL,
    detail VARCHAR(200) NOT NULL,
    contact VARCHAR(200),
    note TEXT,
    active TINYINT(1) NOT NULL DEFAULT 1,
    rev BIGINT NOT NULL DEFAULT 0
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE Drivers (
    id BIGINT AUTO_INCREMENT PRIMARY KEY,
    name VARCHAR(200) NOT NULL,
    detail VARCHAR(200) NOT NULL,
    contact VARCHAR(200),
    note TEXT,
    active TINYINT(1) NOT NULL DEFAULT 1,
    rev BIGINT NOT NULL DEFAULT 0
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE Cars (
    id BIGINT AUTO_INCREMENT PRIMARY KEY,
    name VARCHAR(32) NOT NULL UNIQUE,
    detail VARCHAR(200) NOT NULL,
    contact VARCHAR(200),
    note TEXT,
    active TINYINT(1) NOT NULL DEFAULT 1,
    rev BIGINT NOT NULL DEFAULT 0
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE orders (
    id BIGINT AUTO_INCREMENT PRIMARY KEY,
    client BIGINT NOT NULL,
    cargo VARCHAR(255) NOT NULL,
    origin VARCHAR(255) NOT NULL,
    destination VARCHAR(255) NOT NULL,
    plan VARCHAR(32) NOT NULL,
    mass DECIMAL(10,2) CHECK (mass > 0),
    note TEXT,
    created VARCHAR(32) NOT NULL,
    finished VARCHAR(32),
    driver BIGINT,
    car BIGINT,
    status VARCHAR(20) NOT NULL DEFAULT 'Новая' CHECK (status IN ('Новая', 'В работе', 'Выполнена')),
    rev BIGINT NOT NULL DEFAULT 0,
    token VARCHAR(64) NOT NULL UNIQUE,
    CHECK ((driver IS NULL) = (car IS NULL)),
    CHECK (status = 'Новая' OR driver IS NOT NULL),
    CHECK ((finished IS NOT NULL) = (status = 'Выполнена')),
    CONSTRAINT fk_orders_client FOREIGN KEY (client) REFERENCES Clients (id),
    CONSTRAINT fk_orders_driver FOREIGN KEY (driver) REFERENCES Drivers (id),
    CONSTRAINT fk_orders_car FOREIGN KEY (car) REFERENCES Cars (id),
    INDEX queue (status, plan),
    INDEX history (client, plan)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE events (
    id BIGINT AUTO_INCREMENT PRIMARY KEY,
    request BIGINT,
    stamp VARCHAR(32),
    login VARCHAR(32),
    action VARCHAR(100),
    previous TEXT,
    current TEXT,
    CONSTRAINT fk_events_request FOREIGN KEY (request) REFERENCES orders (id),
    CONSTRAINT fk_events_login FOREIGN KEY (login) REFERENCES users (login),
    INDEX journal (request, id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

INSERT INTO metadata (kind) VALUES ('demo');

INSERT INTO users (login) VALUES ('manager'), ('dispatcher');

INSERT INTO Clients (id, name, detail, contact, note, active, rev) VALUES
(1, 'ООО «Маяк»', '+7 000 000-00-01', 'Анна', 'Въезд через вторые ворота', 1, 0),
(2, 'ИП Сомов', '+7 000 000-00-02', 'Илья', '', 1, 0),
(3, 'ООО «Исток»', '+7 000 000-00-03', '', '', 1, 0);

INSERT INTO Drivers (id, name, detail, contact, note, active, rev) VALUES
(1, 'Орлов Пётр Олегович', '+7 000 000-00-04', '', '', 1, 0),
(2, 'Исаев Иван Юрьевич', '+7 000 000-00-05', '', '', 1, 0);

INSERT INTO Cars (id, name, detail, contact, note, active, rev) VALUES
(1, 'А001АА63', 'ГАЗ Валдай', '', '', 1, 0),
(2, 'В002ВВ63', 'КАМАЗ 4308', '', '', 1, 0);

INSERT INTO orders (id, client, cargo, origin, destination, plan, mass, note, created, finished, driver, car, status, rev, token) VALUES
(1, 1, 'Ткань', 'Самара, ул. Садовая, 10', 'Сызрань, ул. Лесная, 2', '2026-12-14 10:00', 320.00, '', '2026-12-14 09:00', '2026-12-14 15:30', 1, 1, 'Выполнена', 0, 'demo-order-0001'),
(2, 2, 'Мебель', 'Самара, ул. Садовая, 10', 'Сызрань, ул. Лесная, 2', '2026-12-15 10:00', 320.00, '', '2026-12-15 09:00', NULL, 1, 1, 'В работе', 0, 'demo-order-0002'),
(3, 1, 'Картон', 'Самара, ул. Садовая, 10', 'Сызрань, ул. Лесная, 2', '2026-12-16 10:00', 320.00, '', '2026-12-16 09:00', NULL, 2, 2, 'Новая', 0, 'demo-order-0003'),
(4, 1, 'Бумага', 'Самара, ул. Садовая, 10', 'Сызрань, ул. Лесная, 2', '2026-12-17 10:00', 320.00, '', '2026-12-16 09:15', NULL, NULL, NULL, 'Новая', 0, 'demo-order-0004');

INSERT INTO events (request, stamp, login, action, previous, current) VALUES
(1, '2026-12-14 09:00', 'manager', 'Создание', '—', 'Новая'),
(1, '2026-12-14 09:10', 'dispatcher', 'Назначение', '—', 'Орлов Пётр Олегович / А001АА63'),
(1, '2026-12-14 10:00', 'dispatcher', 'Статус', 'Новая', 'В работе'),
(1, '2026-12-14 15:30', 'dispatcher', 'Статус', 'В работе', 'Выполнена'),
(2, '2026-12-15 09:00', 'manager', 'Создание', '—', 'Новая'),
(2, '2026-12-15 09:15', 'dispatcher', 'Назначение', '—', 'Орлов Пётр Олегович / А001АА63'),
(2, '2026-12-15 10:00', 'dispatcher', 'Статус', 'Новая', 'В работе'),
(3, '2026-12-16 09:00', 'manager', 'Создание', '—', 'Новая'),
(3, '2026-12-16 09:20', 'dispatcher', 'Назначение', '—', 'Исаев Иван Юрьевич / В002ВВ63'),
(4, '2026-12-16 09:15', 'manager', 'Создание', '—', 'Новая');
