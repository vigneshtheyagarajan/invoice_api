-- InvoiceApi - Initial Schema
-- Run this if you prefer plain SQL over EF migrations.
-- Compatible with SQL Server 2019+ and Azure SQL.

CREATE TABLE Invoices (
    Id              UNIQUEIDENTIFIER    NOT NULL DEFAULT NEWSEQUENTIALID(),
    TenantId        UNIQUEIDENTIFIER    NOT NULL,
    Number          NVARCHAR(50)        NOT NULL,
    CustomerName    NVARCHAR(200)       NOT NULL,
    CustomerEmail   NVARCHAR(200)       NOT NULL,
    CustomerReference NVARCHAR(100)     NULL,
    IssuedOn        DATE                NOT NULL,
    DueOn           DATE                NOT NULL,
    TaxAmount       DECIMAL(18,2)       NOT NULL DEFAULT 0,
    Currency        NCHAR(3)            NOT NULL DEFAULT 'USD',
    Status          INT                 NOT NULL DEFAULT 0,  -- 0 = Draft
    Notes           NVARCHAR(2000)      NULL,
    CreatedAt       DATETIME2           NOT NULL DEFAULT SYSUTCDATETIME(),
    UpdatedAt       DATETIME2           NOT NULL DEFAULT SYSUTCDATETIME(),
    CreatedBy       NVARCHAR(200)       NOT NULL DEFAULT '',

    CONSTRAINT PK_Invoices PRIMARY KEY (Id),
    -- Invoice numbers are unique per tenant, not globally
    CONSTRAINT UQ_Invoices_TenantNumber UNIQUE (TenantId, Number)
);

CREATE TABLE LineItems (
    Id          UNIQUEIDENTIFIER    NOT NULL DEFAULT NEWSEQUENTIALID(),
    InvoiceId   UNIQUEIDENTIFIER    NOT NULL,
    Description NVARCHAR(500)       NOT NULL,
    Quantity    DECIMAL(18,4)       NOT NULL,
    UnitPrice   DECIMAL(18,2)       NOT NULL,
    SortOrder   INT                 NOT NULL DEFAULT 0,

    CONSTRAINT PK_LineItems PRIMARY KEY (Id),
    CONSTRAINT FK_LineItems_Invoices FOREIGN KEY (InvoiceId)
        REFERENCES Invoices (Id) ON DELETE CASCADE
);

-- ── Indexes ───────────────────────────────────────────────────────────────────
-- Leading column is always TenantId because every app query is tenant-scoped.
-- This keeps each index tight and avoids cross-tenant index scans.

CREATE INDEX IX_Invoices_TenantId_Status
    ON Invoices (TenantId, Status)
    INCLUDE (Number, CustomerName, DueOn, CreatedAt);

CREATE INDEX IX_Invoices_TenantId_DueOn
    ON Invoices (TenantId, DueOn)
    INCLUDE (Status, CustomerName);

CREATE INDEX IX_Invoices_TenantId_CreatedAt
    ON Invoices (TenantId, CreatedAt DESC)
    INCLUDE (Number, CustomerName, Status);

CREATE INDEX IX_Invoices_TenantId_CustomerEmail
    ON Invoices (TenantId, CustomerEmail);

CREATE INDEX IX_LineItems_InvoiceId
    ON LineItems (InvoiceId);
