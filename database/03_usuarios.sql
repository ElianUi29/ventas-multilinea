-- Ejecutar DESPUÉS de 01_schema.sql y 02_seed.sql
-- El usuario "admin" lo crea la API automáticamente la primera vez que arranca
-- (la contraseña inicial se muestra en la consola de "dotnet run").
USE VentasMultilinea;
GO

CREATE TABLE Usuario (
    Id             INT IDENTITY(1,1) PRIMARY KEY,
    NombreUsuario  NVARCHAR(30)  NOT NULL UNIQUE,
    NombreCompleto NVARCHAR(120) NOT NULL,
    PasswordHash   NVARCHAR(200) NOT NULL,
    Rol            NVARCHAR(20)  NOT NULL CHECK (Rol IN ('Admin','Vendedor','Almacen')),
    Activo         BIT NOT NULL DEFAULT 1,
    FechaCreacion  DATETIME2 NOT NULL DEFAULT SYSDATETIME()
);
GO

-- Cada venta guarda quién la registró
ALTER TABLE Venta ADD UsuarioId INT NULL
    CONSTRAINT FK_Venta_Usuario REFERENCES Usuario(Id);
GO
CREATE INDEX IX_Venta_Usuario ON Venta(UsuarioId);
GO
