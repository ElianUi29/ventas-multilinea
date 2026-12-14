USE VentasMultilinea;
GO

-- Eliminar la clave foránea y tabla en plural anterior
IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Ventas_Usuarios')
    ALTER TABLE dbo.Ventas DROP CONSTRAINT FK_Ventas_Usuarios;
GO

DROP TABLE IF EXISTS dbo.Usuarios;
DROP TABLE IF EXISTS dbo.Usuario;
GO

-- Crear la tabla Usuario (singular) con TODAS las columnas que usa AuthEndpoints.cs
CREATE TABLE dbo.Usuario (
    Id               INT IDENTITY(1,1) PRIMARY KEY,
    NombreUsuario    NVARCHAR(50)  NOT NULL UNIQUE,
    NombreCompleto   NVARCHAR(120) NOT NULL,
    Email            NVARCHAR(150) NULL,
    EmailNormalizado NVARCHAR(150) NULL,
    PasswordHash     NVARCHAR(256) NOT NULL,
    Rol              NVARCHAR(20)  NOT NULL DEFAULT 'Vendedor' CHECK (Rol IN ('Admin', 'Vendedor', 'Cajero')),
    Activo           BIT           NOT NULL DEFAULT 1,
    EmailVerificado  BIT           NOT NULL DEFAULT 1,
    CodigoHash       NVARCHAR(256) NULL,
    CodigoExpira     DATETIME2     NULL,
    CodigoIntentos   INT           NOT NULL DEFAULT 0,
    FechaCreacion    DATETIME2     NOT NULL DEFAULT SYSDATETIME()
);
GO

-- Volver a enlazar Ventas con Usuario
IF COL_LENGTH('dbo.Ventas', 'UsuarioId') IS NULL
    ALTER TABLE dbo.Ventas ADD UsuarioId INT NULL;
GO

ALTER TABLE dbo.Ventas
    ADD CONSTRAINT FK_Ventas_Usuario FOREIGN KEY (UsuarioId) REFERENCES dbo.Usuario(Id);
GO