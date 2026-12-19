USE [AutoCarDB];
GO
BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219174501_SeparateOrderDocuments'
)
BEGIN
    CREATE TABLE [Invoices] (
        [Id] int NOT NULL,
        [OrderId] int NOT NULL,
        [Number] nvarchar(32) NOT NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        [CustomerName] nvarchar(100) NOT NULL,
        [CustomerEmail] nvarchar(256) NULL,
        [CustomerPhone] nvarchar(max) NULL,
        [CustomerAddress] nvarchar(300) NULL,
        [Total] decimal(18,2) NOT NULL,
        [PaidAmount] decimal(18,2) NOT NULL,
        [OrderStatus] nvarchar(32) NOT NULL,
        [PaymentStatus] nvarchar(32) NOT NULL,
        [Note] nvarchar(max) NULL,
        CONSTRAINT [PK_Invoices] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Invoice_Total] CHECK ([Total] >= 0 AND [PaidAmount] >= 0),
        CONSTRAINT [FK_Invoices_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219174501_SeparateOrderDocuments'
)
BEGIN
    CREATE TABLE [PurchaseContracts] (
        [Id] int NOT NULL,
        [OrderId] int NOT NULL,
        [Number] nvarchar(32) NOT NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        [CustomerName] nvarchar(100) NOT NULL,
        [CustomerEmail] nvarchar(256) NULL,
        [CustomerPhone] nvarchar(max) NULL,
        [CustomerAddress] nvarchar(300) NULL,
        [Total] decimal(18,2) NOT NULL,
        [Status] nvarchar(32) NOT NULL,
        [PaymentDueAt] datetimeoffset NULL,
        [DeliveryDueAt] datetimeoffset NULL,
        [WarrantyMonths] int NULL,
        [CompletedAt] datetimeoffset NULL,
        [WarrantyEndsAt] datetimeoffset NULL,
        [Note] nvarchar(max) NULL,
        CONSTRAINT [PK_PurchaseContracts] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Contract_Warranty] CHECK ([WarrantyMonths] IS NULL OR [WarrantyMonths] BETWEEN 0 AND 120),
        CONSTRAINT [FK_PurchaseContracts_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219174501_SeparateOrderDocuments'
)
BEGIN
    CREATE TABLE [InvoiceItems] (
        [Id] int NOT NULL,
        [InvoiceId] int NOT NULL,
        [Code] nvarchar(50) NOT NULL,
        [Name] nvarchar(320) NOT NULL,
        [Year] int NOT NULL,
        [Quantity] int NOT NULL,
        [UnitPrice] decimal(18,2) NOT NULL,
        CONSTRAINT [PK_InvoiceItems] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_InvoiceItems_Invoices_InvoiceId] FOREIGN KEY ([InvoiceId]) REFERENCES [Invoices] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219174501_SeparateOrderDocuments'
)
BEGIN
    CREATE TABLE [PurchaseContractItems] (
        [Id] int NOT NULL,
        [PurchaseContractId] int NOT NULL,
        [Code] nvarchar(50) NOT NULL,
        [Name] nvarchar(320) NOT NULL,
        [Year] int NOT NULL,
        [Quantity] int NOT NULL,
        [UnitPrice] decimal(18,2) NOT NULL,
        CONSTRAINT [PK_PurchaseContractItems] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_PurchaseContractItems_PurchaseContracts_PurchaseContractId] FOREIGN KEY ([PurchaseContractId]) REFERENCES [PurchaseContracts] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219174501_SeparateOrderDocuments'
)
BEGIN
    CREATE INDEX [IX_InvoiceItems_InvoiceId] ON [InvoiceItems] ([InvoiceId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219174501_SeparateOrderDocuments'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Invoices_Number] ON [Invoices] ([Number]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219174501_SeparateOrderDocuments'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Invoices_OrderId] ON [Invoices] ([OrderId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219174501_SeparateOrderDocuments'
)
BEGIN
    CREATE INDEX [IX_PurchaseContractItems_PurchaseContractId] ON [PurchaseContractItems] ([PurchaseContractId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219174501_SeparateOrderDocuments'
)
BEGIN
    CREATE UNIQUE INDEX [IX_PurchaseContracts_Number] ON [PurchaseContracts] ([Number]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219174501_SeparateOrderDocuments'
)
BEGIN
    CREATE UNIQUE INDEX [IX_PurchaseContracts_OrderId] ON [PurchaseContracts] ([OrderId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219174501_SeparateOrderDocuments'
)
BEGIN
    INSERT INTO dbo.[Invoices] ([Id],[OrderId],[Number],[CreatedAt],[CustomerName],[CustomerEmail],[CustomerPhone],[CustomerAddress],[Total],[PaidAmount],[OrderStatus],[PaymentStatus],[Note])
    SELECT o.[Id],o.[Id],'HD-' + CASE WHEN o.[Id]<1000000 THEN RIGHT('000000'+CONVERT(varchar(11),o.[Id]),6) ELSE CONVERT(varchar(11),o.[Id]) END,o.[CreatedAt],u.[FullName],u.[Email],u.[PhoneNumber],u.[Address],o.[Total],
        COALESCE((SELECT SUM(p.[Amount]) FROM dbo.[Payments] p WHERE p.[OrderId]=o.[Id]),0),
        o.[Status],o.[PaymentStatus],o.[Note]
    FROM dbo.[Orders] o JOIN dbo.[AspNetUsers] u ON u.[Id]=o.[UserId] WHERE NOT EXISTS (SELECT 1 FROM dbo.[Invoices] d WHERE d.[OrderId]=o.[Id]);

    INSERT INTO dbo.[PurchaseContracts] ([Id],[OrderId],[Number],[CreatedAt],[CustomerName],[CustomerEmail],[CustomerPhone],[CustomerAddress],[Total],[Status],[PaymentDueAt],[DeliveryDueAt],[WarrantyMonths],[CompletedAt],[WarrantyEndsAt],[Note])
    SELECT o.[Id],o.[Id],'HDMX-' + CASE WHEN o.[Id]<1000000 THEN RIGHT('000000'+CONVERT(varchar(11),o.[Id]),6) ELSE CONVERT(varchar(11),o.[Id]) END,o.[CreatedAt],u.[FullName],u.[Email],u.[PhoneNumber],u.[Address],o.[Total],o.[Status],
        o.[PaymentDueAt],o.[DeliveryDueAt],o.[WarrantyMonths],o.[CompletedAt],
        CASE WHEN o.[CompletedAt] IS NOT NULL AND o.[WarrantyMonths] IS NOT NULL THEN DATEADD(month,o.[WarrantyMonths],o.[CompletedAt]) ELSE NULL END,o.[Note]
    FROM dbo.[Orders] o JOIN dbo.[AspNetUsers] u ON u.[Id]=o.[UserId] WHERE NOT EXISTS (SELECT 1 FROM dbo.[PurchaseContracts] d WHERE d.[OrderId]=o.[Id]);
    INSERT INTO dbo.[InvoiceItems] ([Id],[InvoiceId],[Code],[Name],[Year],[Quantity],[UnitPrice])
    SELECT i.[Id],i.[OrderId],v.[Code],
        b.[Name] + ' ' + m.[Name] + ' ' + v.[Name],
        v.[Year],i.[Quantity],i.[UnitPrice]
    FROM dbo.[OrderItems] i JOIN dbo.[CarVariants] v ON v.[Id]=i.[CarVariantId]
    JOIN dbo.[CarModels] m ON m.[Id]=v.[CarModelId]
    JOIN dbo.[Brands] b ON b.[Id]=m.[BrandId]
    WHERE NOT EXISTS (SELECT 1 FROM dbo.[InvoiceItems] d WHERE d.[Id]=i.[Id]);
    INSERT INTO dbo.[PurchaseContractItems] ([Id],[PurchaseContractId],[Code],[Name],[Year],[Quantity],[UnitPrice])
    SELECT i.[Id],i.[OrderId],v.[Code],
        b.[Name] + ' ' + m.[Name] + ' ' + v.[Name],
        v.[Year],i.[Quantity],i.[UnitPrice]
    FROM dbo.[OrderItems] i JOIN dbo.[CarVariants] v ON v.[Id]=i.[CarVariantId]
    JOIN dbo.[CarModels] m ON m.[Id]=v.[CarModelId]
    JOIN dbo.[Brands] b ON b.[Id]=m.[BrandId]
    WHERE NOT EXISTS (SELECT 1 FROM dbo.[PurchaseContractItems] d WHERE d.[Id]=i.[Id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219174501_SeparateOrderDocuments'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261219174501_SeparateOrderDocuments', N'8.0.31');
END;
GO

COMMIT;
GO
