USE [Build];
GO

-- Обновление существующей базы. Ограничения проверяют все сохранённые записи.
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.CK_RequestItems_DailyPrice', N'C') IS NULL
    ALTER TABLE dbo.RequestItems WITH CHECK ADD CONSTRAINT CK_RequestItems_DailyPrice CHECK (DailyPrice > 0);

IF OBJECT_ID(N'dbo.CK_Clients_CompanyName', N'C') IS NULL
    ALTER TABLE dbo.Clients WITH CHECK ADD CONSTRAINT CK_Clients_CompanyName
        CHECK (ClientType <> N'Юридическое лицо' OR NULLIF(LTRIM(RTRIM(CompanyName)), N'') IS NOT NULL);

IF OBJECT_ID(N'dbo.UQ_HandoverActs_ContractMachineType', N'UQ') IS NULL
    ALTER TABLE dbo.HandoverActs ADD CONSTRAINT UQ_HandoverActs_ContractMachineType
        UNIQUE (ContractId, MachineId, ActType);

IF OBJECT_ID(N'dbo.UQ_RentalRequests_IdClient', N'UQ') IS NULL
    ALTER TABLE dbo.RentalRequests ADD CONSTRAINT UQ_RentalRequests_IdClient UNIQUE (Id, ClientId);

IF OBJECT_ID(N'dbo.FK_Contracts_RequestClient', N'F') IS NULL
    ALTER TABLE dbo.Contracts WITH CHECK ADD CONSTRAINT FK_Contracts_RequestClient
        FOREIGN KEY (RequestId, ClientId) REFERENCES dbo.RentalRequests (Id, ClientId);

COMMIT TRANSACTION;
GO
