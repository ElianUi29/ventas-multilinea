-- Ejecutar DESPUÉS de 01, 02 y 03.
-- Agrega correo, verificación por código y amplía el nombre de usuario (el correo se guarda como usuario).
USE VentasMultilinea;
SET QUOTED_IDENTIFIER ON;
GO

ALTER TABLE Usuario ALTER COLUMN NombreUsuario NVARCHAR(254) NOT NULL;
GO

ALTER TABLE Usuario ADD
    Email            NVARCHAR(254) NULL,
    EmailNormalizado NVARCHAR(254) NULL,   -- Gmail ignora los puntos: a.b@gmail.com = ab@gmail.com
    EmailVerificado  BIT NOT NULL CONSTRAINT DF_Usuario_EmailVerificado DEFAULT 1,  -- usuarios existentes: verificados
    CodigoHash       NVARCHAR(64) NULL,    -- NUNCA se guarda el código en claro, solo su hash
    CodigoExpira     DATETIME2 NULL,
    CodigoIntentos   INT NOT NULL CONSTRAINT DF_Usuario_CodigoIntentos DEFAULT 0;
GO

CREATE UNIQUE INDEX UX_Usuario_EmailNormalizado
    ON Usuario(EmailNormalizado) WHERE EmailNormalizado IS NOT NULL;
GO

-- Consulta de control: la contraseña aparece como un hash ilegible, jamás en texto
-- SELECT Id, NombreCompleto, Email, EmailVerificado, PasswordHash, Rol FROM Usuario;
