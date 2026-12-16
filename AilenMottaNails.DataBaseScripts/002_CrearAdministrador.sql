/*
    Sistema Ailen Motta Nails
    Columnas de confirmación por correo y usuario administrador.

    Ejecutalo en la base Academia después de 001_CrearBase.sql.
    Es idempotente: si las columnas o el usuario ya existen, no los pisa.

    La contraseña es la misma con la que entrás a Punto Impulso.
    No se guarda en texto plano. Los dos sitios usan ASP.NET Core Identity
    PasswordHasher, así que el hash de Usuarios.Contrasena de Punto Impulso
    sirve tal cual en ClaveHash.

    1. En SSMS, sobre la base PuntoImpulso:
         SELECT Correo, Contrasena
         FROM dbo.Usuarios u
         INNER JOIN dbo.Roles r ON r.Id = u.IdRol
         WHERE r.Nombre = N'Administrador';
    2. Pegá ese correo y ese hash en las dos variables de abajo.
    3. Ejecutá este archivo sobre la base de la academia.

    El correo de salida (Gmail, smtp.gmail.com, puerto 587) no va en este
    script. Copiá el bloque "Correo" de
    ImpulsoDigital\PuntoImpulso.Application\appsettings.local.json
    a AilenMottaNails.Application\appsettings.local.json.
    Si además completás Administrador:Correo y Administrador:Clave
    con el mismo usuario y la misma contraseña de Punto Impulso,
    el sitio crea la cuenta al arrancar aunque este INSERT quede vacío.
*/

IF COL_LENGTH(N'dbo.Usuarios', N'Confirmado') IS NULL
    ALTER TABLE dbo.Usuarios ADD Confirmado bit NOT NULL
        CONSTRAINT DF_Usuarios_Confirmado DEFAULT (1);
GO

IF COL_LENGTH(N'dbo.Usuarios', N'Codigo') IS NULL
    ALTER TABLE dbo.Usuarios ADD Codigo nvarchar(120) NULL;
GO

IF COL_LENGTH(N'dbo.Usuarios', N'CodigoVence') IS NULL
    ALTER TABLE dbo.Usuarios ADD CodigoVence datetime2 NULL;
GO

IF COL_LENGTH(N'dbo.Usuarios', N'CodigoUso') IS NULL
    ALTER TABLE dbo.Usuarios ADD CodigoUso nvarchar(20) NULL;
GO

DECLARE @Correo nvarchar(254) = N'';
DECLARE @Nombre nvarchar(100) = N'Ailen Motta';
DECLARE @ClaveHash nvarchar(max) = N'';

IF @Correo <> N'' AND @ClaveHash <> N''
   AND NOT EXISTS (SELECT 1 FROM dbo.Usuarios WHERE Email = LOWER(@Correo))
BEGIN
    INSERT INTO dbo.Usuarios (Nombre, Email, ClaveHash, Rol, Confirmado, Sesion, Alta)
    VALUES (@Nombre, LOWER(@Correo), @ClaveHash, N'Administrador', 1, NEWID(), SYSUTCDATETIME());
END

IF EXISTS (SELECT 1 FROM dbo.Usuarios WHERE Rol IN (N'Administrador', N'Admin'))
    UPDATE dbo.Ajustes SET Activado = 1;
GO
