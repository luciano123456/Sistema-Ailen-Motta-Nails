/*
    Sistema Ailen Motta Nails
    Contenido editable de la página pública.

    Ejecutalo sobre la base AilenMottaNails después de 002_CrearAdministrador.sql.
    El USE de abajo elige esa base.
    Es idempotente: si las tablas ya existen, no las vuelve a crear y no borra datos.

    La aplicación también crea estas tablas al iniciar si faltan.
    Los textos en español se cargan en el primer arranque, cuando Sitios está vacía,
    así la portada se ve igual que antes de poder editarla.
*/
USE AilenMottaNails;
GO


IF OBJECT_ID(N'dbo.Sitios', N'U') IS NULL
BEGIN
    CREATE TABLE [Sitios] (
        [Id] int NOT NULL IDENTITY,
        [Actualizado] datetime2 NOT NULL,
        [Marca] nvarchar(80) NOT NULL,
        [MarcaDetalle] nvarchar(20) NOT NULL,
        [Nombre] nvarchar(80) NOT NULL,
        [NavInicio] nvarchar(40) NOT NULL,
        [NavCursos] nvarchar(40) NOT NULL,
        [NavSobre] nvarchar(40) NOT NULL,
        [NavPreguntas] nvarchar(48) NOT NULL,
        [NavIngresar] nvarchar(40) NOT NULL,
        [NavCuenta] nvarchar(40) NOT NULL,
        [NavAula] nvarchar(40) NOT NULL,
        [NavPanel] nvarchar(40) NOT NULL,
        [NavSalir] nvarchar(40) NOT NULL,
        [PortadaVisible] bit NOT NULL,
        [PortadaAntetitulo] nvarchar(80) NOT NULL,
        [PortadaTitulo] nvarchar(180) NOT NULL,
        [PortadaTexto] nvarchar(500) NOT NULL,
        [PortadaBoton] nvarchar(60) NOT NULL,
        [PortadaSecundario] nvarchar(60) NOT NULL,
        [PortadaImagen] nvarchar(2000) NOT NULL,
        [PortadaAlt] nvarchar(180) NOT NULL,
        [Sello] nvarchar(80) NOT NULL,
        [SelloCentro] nvarchar(8) NOT NULL,
        [Video] nvarchar(2000) NOT NULL,
        [VideoEtiqueta] nvarchar(160) NOT NULL,
        [VentajasVisible] bit NOT NULL,
        [CursosVisible] bit NOT NULL,
        [OrdenCursos] int NOT NULL,
        [CursosTitulo] nvarchar(120) NOT NULL,
        [CursosVacio] nvarchar(200) NOT NULL,
        [FiltroTodos] nvarchar(40) NOT NULL,
        [FiltroGratis] nvarchar(40) NOT NULL,
        [VerCurso] nvarchar(40) NOT NULL,
        [IrAlAula] nvarchar(40) NOT NULL,
        [Proximamente] nvarchar(40) NOT NULL,
        [SobreVisible] bit NOT NULL,
        [OrdenSobre] int NOT NULL,
        [SobreAntetitulo] nvarchar(80) NOT NULL,
        [SobreTitulo] nvarchar(120) NOT NULL,
        [SobreUno] nvarchar(800) NOT NULL,
        [SobreDos] nvarchar(800) NOT NULL,
        [SobreFirma] nvarchar(80) NOT NULL,
        [SobreImagen] nvarchar(2000) NOT NULL,
        [SobreAlt] nvarchar(180) NOT NULL,
        [FaqVisible] bit NOT NULL,
        [OrdenFaq] int NOT NULL,
        [FaqTitulo] nvarchar(120) NOT NULL,
        [PieCursos] nvarchar(40) NOT NULL,
        [PieAula] nvarchar(40) NOT NULL,
        [PieAdmin] nvarchar(40) NOT NULL,
        [PieContacto] nvarchar(200) NOT NULL,
        [Meta] nvarchar(320) NOT NULL,
        [AvisoDatos] nvarchar(300) NOT NULL,
        [VolverCursos] nvarchar(60) NOT NULL,
        [NivelPrefijo] nvarchar(40) NOT NULL,
        [CertificadoLinea] nvarchar(120) NOT NULL,
        [Continuar] nvarchar(60) NOT NULL,
        [MuestraAviso] nvarchar(240) NOT NULL,
        [VerOtros] nvarchar(60) NOT NULL,
        [EmpezarGratis] nvarchar(60) NOT NULL,
        [Comprar] nvarchar(80) NOT NULL,
        [AvisoCuenta] nvarchar(200) NOT NULL,
        [Programa] nvarchar(80) NOT NULL,
        [AulaVacioTitulo] nvarchar(120) NOT NULL,
        [AulaVacioTexto] nvarchar(400) NOT NULL,
        [AulaVacioBoton] nvarchar(60) NOT NULL,
        CONSTRAINT [PK_Sitios] PRIMARY KEY ([Id])
    );
END
GO

IF OBJECT_ID(N'dbo.PreguntasSitio', N'U') IS NULL
BEGIN
    CREATE TABLE [PreguntasSitio] (
        [Id] int NOT NULL IDENTITY,
        [SitioId] int NOT NULL,
        [Orden] int NOT NULL,
        [Visible] bit NOT NULL,
        [Pregunta] nvarchar(220) NOT NULL,
        [Respuesta] nvarchar(1500) NOT NULL,
        CONSTRAINT [PK_PreguntasSitio] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_PreguntasSitio_Sitios_SitioId] FOREIGN KEY ([SitioId]) REFERENCES [Sitios] ([Id]) ON DELETE CASCADE
    );
END
GO

IF OBJECT_ID(N'dbo.VentajasSitio', N'U') IS NULL
BEGIN
    CREATE TABLE [VentajasSitio] (
        [Id] int NOT NULL IDENTITY,
        [SitioId] int NOT NULL,
        [Orden] int NOT NULL,
        [Visible] bit NOT NULL,
        [Icono] nvarchar(40) NOT NULL,
        [Titulo] nvarchar(80) NOT NULL,
        [Texto] nvarchar(120) NOT NULL,
        CONSTRAINT [PK_VentajasSitio] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_VentajasSitio_Sitios_SitioId] FOREIGN KEY ([SitioId]) REFERENCES [Sitios] ([Id]) ON DELETE CASCADE
    );
END
GO

IF OBJECT_ID(N'dbo.PreguntasSitio', N'U') IS NOT NULL
   AND NOT EXISTS (
        SELECT 1 FROM sys.indexes
        WHERE name = N'IX_PreguntasSitio_SitioId_Orden'
          AND object_id = OBJECT_ID(N'dbo.PreguntasSitio'))
    CREATE INDEX [IX_PreguntasSitio_SitioId_Orden] ON [PreguntasSitio] ([SitioId], [Orden]);
GO

IF OBJECT_ID(N'dbo.VentajasSitio', N'U') IS NOT NULL
   AND NOT EXISTS (
        SELECT 1 FROM sys.indexes
        WHERE name = N'IX_VentajasSitio_SitioId_Orden'
          AND object_id = OBJECT_ID(N'dbo.VentajasSitio'))
    CREATE INDEX [IX_VentajasSitio_SitioId_Orden] ON [VentajasSitio] ([SitioId], [Orden]);
GO
