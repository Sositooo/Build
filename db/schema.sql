USE [master];
GO
IF DB_ID(N'Build') IS NULL
    CREATE DATABASE [Build];
GO
USE [Build];
GO

-- Схема для новой базы. Если в целевой базе уже есть таблицы, выполнение остановится.
IF EXISTS (SELECT 1 FROM sys.tables WHERE is_ms_shipped = 0)
    THROW 50001, N'В базе Build уже есть таблицы. Для установки используйте пустую базу.', 1;

SET XACT_ABORT ON;
BEGIN TRANSACTION;

CREATE TABLE [dbo].[Clients] (
    [Id] [int] IDENTITY(1,1) NOT NULL,
    [UserId] [int] NULL,
    [FullName] [nvarchar](100) NOT NULL,
    [ClientType] [nvarchar](30) NOT NULL,
    [CompanyName] [nvarchar](150) NULL,
    [Phone] [nvarchar](20) NOT NULL,
    [Email] [nvarchar](100) NULL,
    [DocumentData] [nvarchar](100) NOT NULL,
    [Address] [nvarchar](200) NULL,
    PRIMARY KEY CLUSTERED ([Id] ASC)
);

CREATE TABLE [dbo].[Contracts] (
    [Id] [int] IDENTITY(1,1) NOT NULL,
    [ContractNumber] [nvarchar](30) NOT NULL,
    [RequestId] [int] NOT NULL,
    [ClientId] [int] NOT NULL,
    [ManagerId] [int] NOT NULL,
    [SignedAt] [datetime] NOT NULL,
    [TotalAmount] [decimal](12, 2) NOT NULL,
    [Status] [nvarchar](30) NOT NULL,
    PRIMARY KEY CLUSTERED ([Id] ASC),
    UNIQUE NONCLUSTERED ([RequestId] ASC),
    UNIQUE NONCLUSTERED ([ContractNumber] ASC)
);

CREATE TABLE [dbo].[HandoverActs] (
    [Id] [int] IDENTITY(1,1) NOT NULL,
    [ContractId] [int] NOT NULL,
    [MachineId] [int] NOT NULL,
    [ActType] [nvarchar](20) NOT NULL,
    [ActDate] [datetime] NOT NULL,
    [ManagerId] [int] NOT NULL,
    [ConditionState] [nvarchar](30) NOT NULL,
    [Notes] [nvarchar](300) NULL,
    [ExtraCharge] [decimal](12, 2) NOT NULL,
    PRIMARY KEY CLUSTERED ([Id] ASC)
);

CREATE TABLE [dbo].[MachineCategories] (
    [Id] [int] IDENTITY(1,1) NOT NULL,
    [Name] [nvarchar](100) NOT NULL,
    [Description] [nvarchar](300) NULL,
    PRIMARY KEY CLUSTERED ([Id] ASC),
    UNIQUE NONCLUSTERED ([Name] ASC)
);

CREATE TABLE [dbo].[Machines] (
    [Id] [int] IDENTITY(1,1) NOT NULL,
    [Name] [nvarchar](150) NOT NULL,
    [Model] [nvarchar](100) NOT NULL,
    [InventoryNumber] [nvarchar](30) NOT NULL,
    [CategoryId] [int] NOT NULL,
    [ManufactureYear] [int] NULL,
    [DailyPrice] [decimal](12, 2) NOT NULL,
    [DepositAmount] [decimal](12, 2) NOT NULL,
    [MinRentDays] [int] NOT NULL,
    [Status] [nvarchar](30) NOT NULL,
    [Description] [nvarchar](300) NULL,
    [PhotoUrl] [nvarchar](500) NULL,
    PRIMARY KEY CLUSTERED ([Id] ASC),
    UNIQUE NONCLUSTERED ([InventoryNumber] ASC)
);

CREATE TABLE [dbo].[Payments] (
    [Id] [int] IDENTITY(1,1) NOT NULL,
    [ContractId] [int] NOT NULL,
    [Amount] [decimal](12, 2) NOT NULL,
    [PaymentMethod] [nvarchar](30) NOT NULL,
    [PaidAt] [datetime] NOT NULL,
    [IsConfirmed] [bit] NOT NULL,
    [AccountantId] [int] NULL,
    PRIMARY KEY CLUSTERED ([Id] ASC),
    UNIQUE NONCLUSTERED ([ContractId] ASC)
);

CREATE TABLE [dbo].[RentalRequests] (
    [Id] [int] IDENTITY(1,1) NOT NULL,
    [ClientId] [int] NOT NULL,
    [ManagerId] [int] NULL,
    [CreatedAt] [datetime] NOT NULL,
    [RentStart] [date] NOT NULL,
    [RentEnd] [date] NOT NULL,
    [DeliveryAddress] [nvarchar](200) NULL,
    [Status] [nvarchar](30) NOT NULL,
    [RejectReason] [nvarchar](300) NULL,
    PRIMARY KEY CLUSTERED ([Id] ASC)
);

CREATE TABLE [dbo].[RequestItems] (
    [Id] [int] IDENTITY(1,1) NOT NULL,
    [RequestId] [int] NOT NULL,
    [MachineId] [int] NOT NULL,
    [DailyPrice] [decimal](12, 2) NOT NULL,
    PRIMARY KEY CLUSTERED ([Id] ASC),
    CONSTRAINT [UQ_RequestItems] UNIQUE NONCLUSTERED ([RequestId] ASC, [MachineId] ASC)
);

CREATE TABLE [dbo].[Roles] (
    [Id] [int] IDENTITY(1,1) NOT NULL,
    [Name] [nvarchar](50) NOT NULL,
    PRIMARY KEY CLUSTERED ([Id] ASC),
    UNIQUE NONCLUSTERED ([Name] ASC)
);

CREATE TABLE [dbo].[Users] (
    [Id] [int] IDENTITY(1,1) NOT NULL,
    [Login] [nvarchar](50) NOT NULL,
    [Password] [nvarchar](50) NOT NULL,
    [FullName] [nvarchar](100) NOT NULL,
    [RoleId] [int] NOT NULL,
    PRIMARY KEY CLUSTERED ([Id] ASC),
    UNIQUE NONCLUSTERED ([Login] ASC)
);

ALTER TABLE [dbo].[Contracts] ADD  DEFAULT (getdate()) FOR [SignedAt];
ALTER TABLE [dbo].[Contracts] ADD  DEFAULT (N'Ожидает оплаты') FOR [Status];
ALTER TABLE [dbo].[HandoverActs] ADD  DEFAULT (getdate()) FOR [ActDate];
ALTER TABLE [dbo].[HandoverActs] ADD  DEFAULT ((0)) FOR [ExtraCharge];
ALTER TABLE [dbo].[Machines] ADD  DEFAULT ((0)) FOR [DepositAmount];
ALTER TABLE [dbo].[Machines] ADD  DEFAULT ((1)) FOR [MinRentDays];
ALTER TABLE [dbo].[Machines] ADD  DEFAULT (N'Исправна') FOR [Status];
ALTER TABLE [dbo].[Payments] ADD  DEFAULT (getdate()) FOR [PaidAt];
ALTER TABLE [dbo].[Payments] ADD  DEFAULT ((0)) FOR [IsConfirmed];
ALTER TABLE [dbo].[RentalRequests] ADD  DEFAULT (getdate()) FOR [CreatedAt];
ALTER TABLE [dbo].[RentalRequests] ADD  DEFAULT (N'Черновик') FOR [Status];
ALTER TABLE [dbo].[Clients]  WITH CHECK ADD FOREIGN KEY([UserId])
REFERENCES [dbo].[Users] ([Id]);
ALTER TABLE [dbo].[Contracts]  WITH CHECK ADD FOREIGN KEY([ClientId])
REFERENCES [dbo].[Clients] ([Id]);
ALTER TABLE [dbo].[Contracts]  WITH CHECK ADD FOREIGN KEY([ManagerId])
REFERENCES [dbo].[Users] ([Id]);
ALTER TABLE [dbo].[Contracts]  WITH CHECK ADD FOREIGN KEY([RequestId])
REFERENCES [dbo].[RentalRequests] ([Id]);
ALTER TABLE [dbo].[HandoverActs]  WITH CHECK ADD FOREIGN KEY([ContractId])
REFERENCES [dbo].[Contracts] ([Id]);
ALTER TABLE [dbo].[HandoverActs]  WITH CHECK ADD FOREIGN KEY([MachineId])
REFERENCES [dbo].[Machines] ([Id]);
ALTER TABLE [dbo].[HandoverActs]  WITH CHECK ADD FOREIGN KEY([ManagerId])
REFERENCES [dbo].[Users] ([Id]);
ALTER TABLE [dbo].[Machines]  WITH CHECK ADD FOREIGN KEY([CategoryId])
REFERENCES [dbo].[MachineCategories] ([Id]);
ALTER TABLE [dbo].[Payments]  WITH CHECK ADD FOREIGN KEY([AccountantId])
REFERENCES [dbo].[Users] ([Id]);
ALTER TABLE [dbo].[Payments]  WITH CHECK ADD FOREIGN KEY([ContractId])
REFERENCES [dbo].[Contracts] ([Id]);
ALTER TABLE [dbo].[RentalRequests]  WITH CHECK ADD FOREIGN KEY([ClientId])
REFERENCES [dbo].[Clients] ([Id]);
ALTER TABLE [dbo].[RentalRequests]  WITH CHECK ADD FOREIGN KEY([ManagerId])
REFERENCES [dbo].[Users] ([Id]);
ALTER TABLE [dbo].[RequestItems]  WITH CHECK ADD FOREIGN KEY([MachineId])
REFERENCES [dbo].[Machines] ([Id]);
ALTER TABLE [dbo].[RequestItems]  WITH CHECK ADD FOREIGN KEY([RequestId])
REFERENCES [dbo].[RentalRequests] ([Id]);
ALTER TABLE [dbo].[Users]  WITH CHECK ADD FOREIGN KEY([RoleId])
REFERENCES [dbo].[Roles] ([Id]);
ALTER TABLE [dbo].[Clients]  WITH CHECK ADD CHECK  (([ClientType]=N'Юридическое лицо' OR [ClientType]=N'Физическое лицо'));
ALTER TABLE [dbo].[Contracts]  WITH CHECK ADD CHECK  (([Status]=N'Отменён' OR [Status]=N'Закрыт' OR [Status]=N'Выдан' OR [Status]=N'Оформлен' OR [Status]=N'Ожидает оплаты'));
ALTER TABLE [dbo].[Contracts]  WITH CHECK ADD CHECK  (([TotalAmount]>=(0)));
ALTER TABLE [dbo].[HandoverActs]  WITH CHECK ADD CHECK  (([ActType]=N'Возврат' OR [ActType]=N'Выдача'));
ALTER TABLE [dbo].[HandoverActs]  WITH CHECK ADD CHECK  (([ConditionState]=N'Повреждена' OR [ConditionState]=N'Требует ремонта' OR [ConditionState]=N'Исправна'));
ALTER TABLE [dbo].[HandoverActs]  WITH CHECK ADD CHECK  (([ExtraCharge]>=(0)));
ALTER TABLE [dbo].[Machines]  WITH CHECK ADD CHECK  (([DailyPrice]>(0)));
ALTER TABLE [dbo].[Machines]  WITH CHECK ADD CHECK  (([DepositAmount]>=(0)));
ALTER TABLE [dbo].[Machines]  WITH CHECK ADD CHECK  (([MinRentDays]>=(1)));
ALTER TABLE [dbo].[Machines]  WITH CHECK ADD CHECK  (([Status]=N'Списана' OR [Status]=N'На обслуживании' OR [Status]=N'Исправна'));
ALTER TABLE [dbo].[Payments]  WITH CHECK ADD CHECK  (([Amount]>(0)));
ALTER TABLE [dbo].[Payments]  WITH CHECK ADD CHECK  (([PaymentMethod]=N'Безналичный расчёт' OR [PaymentMethod]=N'Наличные' OR [PaymentMethod]=N'Карта'));
ALTER TABLE [dbo].[RentalRequests]  WITH CHECK ADD CHECK  (([Status]=N'Отказ' OR [Status]=N'Одобрена' OR [Status]=N'Подана' OR [Status]=N'Черновик'));
ALTER TABLE [dbo].[RentalRequests]  WITH CHECK ADD  CONSTRAINT [CK_RentalRequests_Dates] CHECK  (([RentEnd]>=[RentStart]));

-- Дополнительные правила целостности для аренды.
ALTER TABLE dbo.RequestItems ADD CONSTRAINT CK_RequestItems_DailyPrice CHECK (DailyPrice > 0);
ALTER TABLE dbo.Clients ADD CONSTRAINT CK_Clients_CompanyName
    CHECK (ClientType <> N'Юридическое лицо' OR NULLIF(LTRIM(RTRIM(CompanyName)), N'') IS NOT NULL);
ALTER TABLE dbo.HandoverActs ADD CONSTRAINT UQ_HandoverActs_ContractMachineType
    UNIQUE (ContractId, MachineId, ActType);
ALTER TABLE dbo.RentalRequests ADD CONSTRAINT UQ_RentalRequests_IdClient UNIQUE (Id, ClientId);
ALTER TABLE dbo.Contracts ADD CONSTRAINT FK_Contracts_RequestClient
    FOREIGN KEY (RequestId, ClientId) REFERENCES dbo.RentalRequests (Id, ClientId);

COMMIT TRANSACTION;
GO
