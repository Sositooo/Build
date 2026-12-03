USE [Build];
GO

-- Учебные данные для пустой базы. У всех демонстрационных аккаунтов пароль Demo2026.
IF EXISTS (SELECT 1 FROM dbo.Roles) OR EXISTS (SELECT 1 FROM dbo.MachineCategories)
    THROW 50002, N'Демонстрационные данные можно загрузить только в пустую базу.', 1;

SET XACT_ABORT ON;
BEGIN TRANSACTION;

INSERT INTO dbo.Roles (Name)
VALUES (N'Клиент'), (N'Менеджер по аренде'), (N'Бухгалтер'), (N'Администратор');

DECLARE @DemoHash varchar(40) = CONVERT(varchar(40), HASHBYTES('SHA1', 'Demo2026'), 2);
INSERT INTO dbo.Users (Login, Password, FullName, RoleId)
SELECT account.Login, @DemoHash, account.FullName, roles.Id
FROM (VALUES
    (N'demo_client', N'Иванов Иван Сергеевич', N'Клиент'),
    (N'demo_company', N'Смирнова Елена Андреевна', N'Клиент'),
    (N'demo_manager', N'Петрова Анна Олеговна', N'Менеджер по аренде'),
    (N'demo_accountant', N'Сидорова Мария Игоревна', N'Бухгалтер'),
    (N'demo_admin', N'Орлов Александр Павлович', N'Администратор')
) AS account(Login, FullName, RoleName)
JOIN dbo.Roles roles ON roles.Name = account.RoleName;

INSERT INTO dbo.MachineCategories (Name, Description)
VALUES
    (N'Экскаваторы', N'Земляные работы и подготовка площадок'),
    (N'Погрузчики', N'Погрузка и перемещение материалов'),
    (N'Подъёмная техника', N'Монтаж и обслуживание на высоте'),
    (N'Дорожная техника', N'Уплотнение покрытий и грунта');

INSERT INTO dbo.Machines (Name, Model, InventoryNumber, CategoryId, ManufactureYear,
                          DailyPrice, DepositAmount, MinRentDays, Status, Description)
SELECT equipment.Name, equipment.Model, equipment.InventoryNumber, category.Id, equipment.ManufactureYear,
       equipment.DailyPrice, equipment.Deposit, equipment.MinDays, equipment.Status, equipment.Description
FROM (VALUES
    (N'Гусеничный экскаватор', N'JCB 220X', N'EX-001', N'Экскаваторы', 2021, 18000.00, 30000.00, 1, N'Исправна', N'Разработка котлованов и траншей.'),
    (N'Мини-экскаватор', N'Kubota U35', N'EX-002', N'Экскаваторы', 2022, 8500.00, 15000.00, 2, N'Исправна', N'Работа на площадках с ограниченным доступом.'),
    (N'Фронтальный погрузчик', N'XCMG LW300', N'PL-001', N'Погрузчики', 2020, 11500.00, 20000.00, 1, N'Исправна', N'Погрузка песка, щебня и грунта.'),
    (N'Мини-погрузчик', N'Bobcat S650', N'PL-002', N'Погрузчики', 2021, 9600.00, 16000.00, 1, N'Исправна', N'Манёвренная погрузка на стройплощадке.'),
    (N'Ножничный подъёмник', N'Genie GS-3246', N'PD-001', N'Подъёмная техника', 2022, 6900.00, 10000.00, 1, N'Исправна', N'Внутренние монтажные работы.'),
    (N'Дорожный каток', N'Hamm HD 12', N'DR-001', N'Дорожная техника', 2019, 10800.00, 18000.00, 1, N'На обслуживании', N'Уплотнение асфальта и грунта.')
) AS equipment(Name, Model, InventoryNumber, CategoryName, ManufactureYear, DailyPrice, Deposit, MinDays, Status, Description)
JOIN dbo.MachineCategories category ON category.Name = equipment.CategoryName;

DECLARE @ClientUser int = (SELECT Id FROM dbo.Users WHERE Login = N'demo_client');
DECLARE @Manager int = (SELECT Id FROM dbo.Users WHERE Login = N'demo_manager');
DECLARE @Accountant int = (SELECT Id FROM dbo.Users WHERE Login = N'demo_accountant');
DECLARE @Machine int = (SELECT Id FROM dbo.Machines WHERE InventoryNumber = N'EX-001');
DECLARE @PastDate date = DATEADD(day, -7, CAST(GETDATE() AS date));

INSERT INTO dbo.Clients (UserId, FullName, ClientType, Phone, Email, DocumentData)
VALUES (@ClientUser, N'Иванов Иван Сергеевич', N'Физическое лицо', N'+7 (900) 000-00-00',
        N'demo@example.test', N'0000000000');
DECLARE @Client int = SCOPE_IDENTITY();

INSERT INTO dbo.RentalRequests (ClientId, ManagerId, CreatedAt, RentStart, RentEnd, Status)
VALUES (@Client, @Manager, DATEADD(day, -1, @PastDate), @PastDate, @PastDate, N'Одобрена');
DECLARE @Request int = SCOPE_IDENTITY();

INSERT INTO dbo.RequestItems (RequestId, MachineId, DailyPrice)
VALUES (@Request, @Machine, 18000.00);
INSERT INTO dbo.Contracts (ContractNumber, RequestId, ClientId, ManagerId, SignedAt, TotalAmount, Status)
VALUES (N'DEMO-000001', @Request, @Client, @Manager, @PastDate, 18000.00, N'Закрыт');
DECLARE @Contract int = SCOPE_IDENTITY();

INSERT INTO dbo.Payments (ContractId, Amount, PaymentMethod, PaidAt, IsConfirmed, AccountantId)
VALUES (@Contract, 18000.00, N'Карта', @PastDate, 1, @Accountant);
INSERT INTO dbo.HandoverActs (ContractId, MachineId, ActType, ActDate, ManagerId, ConditionState)
VALUES
    (@Contract, @Machine, N'Выдача', DATEADD(hour, 9, CAST(@PastDate AS datetime)), @Manager, N'Исправна'),
    (@Contract, @Machine, N'Возврат', DATEADD(hour, 17, CAST(@PastDate AS datetime)), @Manager, N'Исправна');

DECLARE @CompanyUser int = (SELECT Id FROM dbo.Users WHERE Login = N'demo_company');
INSERT INTO dbo.Clients (UserId, FullName, ClientType, CompanyName, Phone, Email, DocumentData)
VALUES (@CompanyUser, N'Смирнова Елена Андреевна', N'Юридическое лицо', N'ООО «ДемоСтрой»',
        N'+7 (900) 000-00-01', N'office@example.test', N'1111111111');
DECLARE @CompanyClient int = SCOPE_IDENTITY();
DECLARE @Today date = CAST(GETDATE() AS date);

-- Примеры за разные месяцы и с разными статусами для списка, диаграмм и отчёта.
DECLARE @Examples TABLE (
    Number nvarchar(30), ClientId int, InventoryNumber nvarchar(30), CreatedAt date,
    RentStart date, RentEnd date, RequestStatus nvarchar(30), ContractStatus nvarchar(30), RejectReason nvarchar(300)
);
INSERT INTO @Examples VALUES
    (N'DEMO-000002', @CompanyClient, N'PL-001', DATEADD(day, -26, @Today), DATEADD(day, -21, @Today),
     DATEADD(day, -19, @Today), N'Одобрена', N'Закрыт', NULL),
    (N'DEMO-000003', @CompanyClient, N'PD-001', DATEADD(day, -52, @Today), DATEADD(day, -48, @Today),
     DATEADD(day, -48, @Today), N'Одобрена', N'Закрыт', NULL),
    (N'DEMO-000004', @Client, N'EX-002', DATEADD(day, -74, @Today), DATEADD(day, -71, @Today),
     DATEADD(day, -70, @Today), N'Одобрена', N'Отменён', N'Клиент отменил аренду до оплаты.'),
    (N'DEMO-000005', @CompanyClient, N'PL-002', DATEADD(day, -2, @Today), DATEADD(day, 20, @Today),
     DATEADD(day, 21, @Today), N'Одобрена', N'Ожидает оплаты', NULL),
    (NULL, @Client, N'DR-001', DATEADD(day, -12, @Today), DATEADD(day, -10, @Today),
     DATEADD(day, -9, @Today), N'Отказ', NULL, N'Техника на обслуживании.'),
    (NULL, @CompanyClient, N'PD-001', @Today, DATEADD(day, 30, @Today),
     DATEADD(day, 31, @Today), N'Подана', NULL, NULL);

DECLARE @Requests TABLE (Id int, CreatedAt datetime);
INSERT INTO dbo.RentalRequests (ClientId, ManagerId, CreatedAt, RentStart, RentEnd, Status, RejectReason)
OUTPUT inserted.Id, inserted.CreatedAt INTO @Requests
SELECT ClientId, CASE WHEN RequestStatus = N'Подана' THEN NULL ELSE @Manager END, CreatedAt,
       RentStart, RentEnd, RequestStatus, RejectReason
FROM @Examples;

INSERT INTO dbo.RequestItems (RequestId, MachineId, DailyPrice)
SELECT r.Id, m.Id, m.DailyPrice
FROM @Examples e
JOIN @Requests r ON r.CreatedAt = e.CreatedAt
JOIN dbo.Machines m ON m.InventoryNumber = e.InventoryNumber;

INSERT INTO dbo.Contracts (ContractNumber, RequestId, ClientId, ManagerId, SignedAt, TotalAmount, Status)
SELECT e.Number, r.Id, e.ClientId, @Manager, e.CreatedAt,
       i.DailyPrice * (DATEDIFF(day, e.RentStart, e.RentEnd) + 1), e.ContractStatus
FROM @Examples e
JOIN @Requests r ON r.CreatedAt = e.CreatedAt
JOIN dbo.RequestItems i ON i.RequestId = r.Id
WHERE e.ContractStatus IS NOT NULL;

INSERT INTO dbo.Payments (ContractId, Amount, PaymentMethod, PaidAt, IsConfirmed, AccountantId)
SELECT c.Id, c.TotalAmount, N'Безналичный расчёт', c.SignedAt, 1, @Accountant
FROM dbo.Contracts c JOIN @Examples e ON c.ContractNumber = e.Number
WHERE c.Status = N'Закрыт';

INSERT INTO dbo.HandoverActs (ContractId, MachineId, ActType, ActDate, ManagerId, ConditionState)
SELECT c.Id, i.MachineId, a.ActType, a.ActDate, @Manager, N'Исправна'
FROM dbo.Contracts c
JOIN @Examples e ON c.ContractNumber = e.Number
JOIN dbo.RequestItems i ON i.RequestId = c.RequestId
CROSS APPLY (VALUES
    (N'Выдача', DATEADD(hour, 9, CAST(e.RentStart AS datetime))),
    (N'Возврат', DATEADD(hour, 17, CAST(e.RentEnd AS datetime)))
) AS a(ActType, ActDate)
WHERE c.Status = N'Закрыт';

COMMIT TRANSACTION;
GO
