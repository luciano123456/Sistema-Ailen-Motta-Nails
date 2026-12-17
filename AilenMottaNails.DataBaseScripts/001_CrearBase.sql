/*
    Sistema Ailen Motta Nails
    Tablas de la academia. No crea la base: eso lo hace 000_CrearBaseDeDatos.sql.

    Ejecutalo una sola vez sobre AilenMottaNails, después de 000.
    Si las tablas ya existen, no lo vuelvas a correr: este script no es idempotente.
    No borra tablas.
*/
USE AilenMottaNails;
GO

CREATE TABLE [Ajustes] (
    [Id] int NOT NULL IDENTITY,
    [Url] nvarchar(max) NOT NULL,
    [Firma] nvarchar(max) NULL,
    [Instructor] nvarchar(max) NOT NULL,
    [Llave] varbinary(max) NOT NULL,
    [Activado] bit NOT NULL,
    CONSTRAINT [PK_Ajustes] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [Cursos] (
    [Id] int NOT NULL IDENTITY,
    [Titulo] nvarchar(120) NOT NULL,
    [Descripcion] nvarchar(max) NOT NULL,
    [Nivel] nvarchar(max) NOT NULL,
    [Imagen] nvarchar(max) NOT NULL,
    [Precio] int NOT NULL,
    [Publicado] bit NOT NULL,
    [Muestra] bit NOT NULL,
    [Version] uniqueidentifier NOT NULL,
    CONSTRAINT [PK_Cursos] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [Registros] (
    [Id] int NOT NULL IDENTITY,
    [UsuarioId] int NULL,
    [Evento] nvarchar(max) NOT NULL,
    [Detalle] nvarchar(max) NOT NULL,
    [Fecha] datetime2 NOT NULL,
    CONSTRAINT [PK_Registros] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [Usuarios] (
    [Id] int NOT NULL IDENTITY,
    [Nombre] nvarchar(100) NOT NULL,
    [Email] nvarchar(254) NOT NULL,
    [ClaveHash] nvarchar(max) NOT NULL,
    [Rol] nvarchar(20) NOT NULL,
    [Confirmado] bit NOT NULL,
    [Codigo] nvarchar(120) NULL,
    [CodigoVence] datetime2 NULL,
    [CodigoUso] nvarchar(20) NULL,
    [Sesion] uniqueidentifier NOT NULL,
    [Alta] datetime2 NOT NULL,
    CONSTRAINT [PK_Usuarios] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [Lecciones] (
    [Id] int NOT NULL IDENTITY,
    [CursoId] int NOT NULL,
    [Orden] int NOT NULL,
    [Titulo] nvarchar(max) NOT NULL,
    [Texto] nvarchar(max) NOT NULL,
    [Video] nvarchar(max) NULL,
    [Duracion] int NOT NULL,
    [Pdf] nvarchar(max) NULL,
    CONSTRAINT [PK_Lecciones] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Lecciones_Cursos_CursoId] FOREIGN KEY ([CursoId]) REFERENCES [Cursos] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [Inscripciones] (
    [Id] int NOT NULL IDENTITY,
    [UsuarioId] int NOT NULL,
    [CursoId] int NOT NULL,
    [Activa] bit NOT NULL,
    [Fecha] datetime2 NOT NULL,
    [Completado] datetime2 NULL,
    [Certificado] nvarchar(100) NULL,
    CONSTRAINT [PK_Inscripciones] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Inscripciones_Cursos_CursoId] FOREIGN KEY ([CursoId]) REFERENCES [Cursos] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_Inscripciones_Usuarios_UsuarioId] FOREIGN KEY ([UsuarioId]) REFERENCES [Usuarios] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [Pagos] (
    [Id] int NOT NULL IDENTITY,
    [UsuarioId] int NOT NULL,
    [CursoId] int NOT NULL,
    [Referencia] nvarchar(64) NOT NULL,
    [Importe] int NOT NULL,
    [PagoId] nvarchar(80) NULL,
    [PreferenciaId] nvarchar(max) NULL,
    [Estado] nvarchar(max) NOT NULL,
    [Fecha] datetime2 NOT NULL,
    [Actualizado] datetime2 NOT NULL,
    [FechaProveedor] datetime2 NULL,
    CONSTRAINT [PK_Pagos] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Pagos_Cursos_CursoId] FOREIGN KEY ([CursoId]) REFERENCES [Cursos] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_Pagos_Usuarios_UsuarioId] FOREIGN KEY ([UsuarioId]) REFERENCES [Usuarios] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [Progresos] (
    [Id] int NOT NULL IDENTITY,
    [InscripcionId] int NOT NULL,
    [LeccionId] int NOT NULL,
    [Segundos] int NOT NULL,
    [Actualizado] datetime2 NOT NULL,
    [Completa] bit NOT NULL,
    [Abierto] bit NOT NULL,
    CONSTRAINT [PK_Progresos] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Progresos_Inscripciones_InscripcionId] FOREIGN KEY ([InscripcionId]) REFERENCES [Inscripciones] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_Progresos_Lecciones_LeccionId] FOREIGN KEY ([LeccionId]) REFERENCES [Lecciones] ([Id]) ON DELETE NO ACTION
);
GO


CREATE INDEX [IX_Cursos_Publicado_Id] ON [Cursos] ([Publicado], [Id]);
GO


CREATE UNIQUE INDEX [IX_Inscripciones_Certificado] ON [Inscripciones] ([Certificado]) WHERE [Certificado] IS NOT NULL;
GO


CREATE INDEX [IX_Inscripciones_CursoId] ON [Inscripciones] ([CursoId]);
GO


CREATE UNIQUE INDEX [IX_Inscripciones_UsuarioId_CursoId] ON [Inscripciones] ([UsuarioId], [CursoId]);
GO


CREATE INDEX [IX_Lecciones_CursoId_Orden] ON [Lecciones] ([CursoId], [Orden]);
GO


CREATE INDEX [IX_Pagos_CursoId] ON [Pagos] ([CursoId]);
GO


CREATE UNIQUE INDEX [IX_Pagos_PagoId] ON [Pagos] ([PagoId]) WHERE [PagoId] IS NOT NULL;
GO


CREATE UNIQUE INDEX [IX_Pagos_Referencia] ON [Pagos] ([Referencia]);
GO


CREATE INDEX [IX_Pagos_UsuarioId_CursoId_Fecha] ON [Pagos] ([UsuarioId], [CursoId], [Fecha]);
GO


CREATE UNIQUE INDEX [IX_Progresos_InscripcionId_LeccionId] ON [Progresos] ([InscripcionId], [LeccionId]);
GO


CREATE INDEX [IX_Progresos_LeccionId] ON [Progresos] ([LeccionId]);
GO


CREATE INDEX [IX_Registros_Fecha] ON [Registros] ([Fecha]);
GO


CREATE UNIQUE INDEX [IX_Usuarios_Email] ON [Usuarios] ([Email]);
GO


