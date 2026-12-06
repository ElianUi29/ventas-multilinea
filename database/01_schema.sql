-- Ejecutar en SQL Server Management Studio (SSMS)
IF DB_ID('VentasMultilinea') IS NULL CREATE DATABASE VentasMultilinea;
GO
USE VentasMultilinea;
GO

CREATE TABLE LineaNegocio (
    Id          INT IDENTITY(1,1) PRIMARY KEY,
    Nombre      NVARCHAR(80)  NOT NULL UNIQUE,
    Descripcion NVARCHAR(250) NULL,
    Activo      BIT NOT NULL DEFAULT 1
);

CREATE TABLE Producto (
    Id          INT IDENTITY(1,1) PRIMARY KEY,
    LineaId     INT NOT NULL REFERENCES LineaNegocio(Id),
    Codigo      NVARCHAR(30)  NOT NULL UNIQUE,
    Nombre      NVARCHAR(120) NOT NULL,
    PrecioVenta DECIMAL(12,2) NOT NULL CHECK (PrecioVenta >= 0),
    Costo       DECIMAL(12,2) NOT NULL CHECK (Costo >= 0),
    Stock       INT NOT NULL DEFAULT 0 CHECK (Stock >= 0),
    StockMinimo INT NOT NULL DEFAULT 5,
    Activo      BIT NOT NULL DEFAULT 1
);

CREATE TABLE Cliente (
    Id        INT IDENTITY(1,1) PRIMARY KEY,
    Documento NVARCHAR(20)  NOT NULL UNIQUE,
    Nombre    NVARCHAR(120) NOT NULL,
    Email     NVARCHAR(120) NULL,
    Telefono  NVARCHAR(30)  NULL
);

CREATE TABLE Venta (
    Id        INT IDENTITY(1,1) PRIMARY KEY,
    Fecha     DATETIME2 NOT NULL DEFAULT SYSDATETIME(),
    ClienteId INT NOT NULL REFERENCES Cliente(Id),
    Total     DECIMAL(14,2) NOT NULL,
    Estado    NVARCHAR(20) NOT NULL DEFAULT 'Completada'
);

CREATE TABLE VentaDetalle (
    Id             INT IDENTITY(1,1) PRIMARY KEY,
    VentaId        INT NOT NULL REFERENCES Venta(Id) ON DELETE CASCADE,
    ProductoId     INT NOT NULL REFERENCES Producto(Id),
    Cantidad       INT NOT NULL CHECK (Cantidad > 0),
    PrecioUnitario DECIMAL(12,2) NOT NULL,
    Subtotal AS (Cantidad * PrecioUnitario) PERSISTED
);

CREATE INDEX IX_Producto_Linea ON Producto(LineaId);
CREATE INDEX IX_Venta_Fecha    ON Venta(Fecha);
CREATE INDEX IX_Detalle_Venta  ON VentaDetalle(VentaId);
CREATE INDEX IX_Detalle_Prod   ON VentaDetalle(ProductoId);
GO
