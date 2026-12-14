USE VentasMultilinea;
GO

-- 1. Eliminar la tabla vieja en singular si quedó creada por error
DROP TABLE IF EXISTS dbo.Usuario;
GO

-- 2. Crear la tabla Usuarios (en plural) solo si no existe
IF OBJECT_ID('dbo.Usuarios', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Usuarios (
        Id             INT IDENTITY(1,1) PRIMARY KEY,
        NombreUsuario  NVARCHAR(50)  NOT NULL UNIQUE,
        NombreCompleto NVARCHAR(120) NOT NULL,
        PasswordHash   NVARCHAR(256) NOT NULL,
        Rol            NVARCHAR(20)  NOT NULL DEFAULT 'Vendedor' CHECK (Rol IN ('Admin', 'Vendedor', 'Cajero')),
        Activo         BIT           NOT NULL DEFAULT 1,
        FechaCreacion  DATETIME2     NOT NULL DEFAULT SYSDATETIME()
    );
END
GO

-- 3. Agregar la columna UsuarioId y su clave foránea a Ventas solo si no existen
IF COL_LENGTH('dbo.Ventas', 'UsuarioId') IS NULL
BEGIN
    ALTER TABLE dbo.Ventas ADD UsuarioId INT NULL
        CONSTRAINT FK_Ventas_Usuarios FOREIGN KEY REFERENCES dbo.Usuarios(Id);
END
GO

-- 4. Crear el índice solo si no existe
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Ventas_Usuario' AND object_id = OBJECT_ID('dbo.Ventas'))
BEGIN
    CREATE INDEX IX_Ventas_Usuario ON dbo.Ventas(UsuarioId);
END
GO