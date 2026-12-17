/*
    Sistema Ailen Motta Nails
    Columnas de confirmación por correo y usuario administrador.

    Ejecutalo sobre la base AilenMottaNails después de 000_CrearBaseDeDatos.sql
    y 001_CrearBase.sql. El USE de abajo elige esa base.
    Es idempotente: si las columnas o el usuario ya existen, no los pisa
    y no borra tablas.

    No guardes una contraseña en este archivo. Dejá @Correo y @ClaveHash
    vacíos. El sitio crea la cuenta al arrancar si completás
    Administrador:Correo y Administrador:Clave en
    AilenMottaNails.Application\appsettings.local.json
    (ese archivo no se sube a Git).

    Si ya tenés un hash de ASP.NET Core Identity PasswordHasher, podés
    pegarlo en @ClaveHash junto con el correo. No es texto plano.

    El correo de salida (Gmail, smtp.gmail.com, puerto 587) tampoco va acá.
    Completá el bloque Correo en appsettings.local.json. Hay un ejemplo
    vacío en appsettings.local.ejemplo.json.
*/
USE AilenMottaNails;
GO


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
