# Sistema Ailen Motta Nails

Academia online en ASP.NET Core MVC y EF Core 9, la misma generación que Punto Impulso. La tienda, las vistas Razor del aula y la administración se sirven desde la misma aplicación. No requiere Node, APIs de terceros ni cuentas de pago para estudiar el curso introductorio.

## Inicio rápido

Con el SDK .NET 9 (el que ya usa Visual Studio con Punto Impulso), abrí `Sistema Ailen Motta Nails.sln` y seleccioná `AilenMottaNails.Application` como proyecto de inicio, o ejecutá:

```sh
dotnet restore
dotnet test
dotnet run --project AilenMottaNails.Application
```

Abrí `http://127.0.0.1:46271`. En Development, si `ConnectionStrings:Academia` está vacía o no existe, no hace falta SQL Server: el sitio usa SQLite en `AilenMottaNails.Application/academia.db` y la inicializa sola. Para correr en local no necesitás SQL Server. La base, los secretos y los binarios no se suben a Git.

1. Creá una cuenta con tu correo y entrá al curso gratis. Si el correo está configurado, te llega un código de 6 dígitos y la cuenta entra recién al confirmarlo. La introducción incluye un video ilustrado sin audio, una guía PDF y un ejercicio de lectura. El resto del catálogo es de muestra: no acepta pagos.
2. El correo sale por el mismo Gmail de Punto Impulso. Copiá el bloque `Correo` de `ImpulsoDigital\PuntoImpulso.Application\appsettings.local.json` a `AilenMottaNails.Application\appsettings.local.json` (hay un ejemplo vacío en `appsettings.local.ejemplo.json`). Host `smtp.gmail.com`, puerto 587. `Clave` es la clave de aplicación de Gmail, no la contraseña de la cuenta. Ese archivo no se sube a Git.
3. El administrador usa el mismo correo y la misma contraseña que en Punto Impulso, con rol **Administrador**. Completá `Administrador:Correo` y `Administrador:Clave` en `appsettings.local.json` y reiniciá: el sitio crea la cuenta y habilita el panel. Esas claves no van en el repositorio. `002_CrearAdministrador.sql` deja el correo y el hash vacíos; si ya tenés un hash de ASP.NET Core Identity, podés pegarlo ahí. La primera persona que se registra no queda administradora.
4. Con el correo listo, cada alta, cada código de recuperación y cada compra aprobada, devuelta o contracargada avisan a la alumna y al mismo buzón. Sin `Correo:Clave` el sitio sigue andando y la cuenta entra directo, sin código.
5. En **Configuración** guardá el nombre docente y, si querés, una foto de la firma. Es una imagen que aparecerá en todos los certificados, no una firma digital con validez criptográfica. Usá una imagen destinada a este fin.
6. Desde **Nuevo curso**, elegí la portada, el nivel y el precio en pesos enteros (0 = gratuito). Agregá clases con texto, enlaces HTTPS directos a PDF o MP4 y la duración real del video en segundos. Usá un alojamiento de confianza con reproducción y solicitudes de rango. No se aceptan páginas de YouTube como MP4. Marcá **Publicar** para abrir inscripciones. Los enlaces externos no tienen DRM; una persona inscripta podría compartirlos. Los recursos de ejemplo son públicos.
7. Podés editar una muestra y abrirla cuando todas las clases tengan material, o guardarla sin publicar para ocultarla. Una vez que existe una inscripción o intento de compra, el temario queda fijo para preservar el progreso. Para cambiar las clases, creá otra edición. Despublicar no quita accesos previos.

## Base de datos

La academia tiene su propia base de SQL Server: **AilenMottaNails**. Los scripts están en la carpeta `AilenMottaNails.DataBaseScripts/`. En SSMS, conectado a la instancia, ejecutálos en este orden:

1. `000_CrearBaseDeDatos.sql` crea la base `AilenMottaNails` si no existe (`IF DB_ID(...) IS NULL CREATE DATABASE`) y hace `USE AilenMottaNails`. Es idempotente: no la vuelve a crear y no borra tablas.
2. `001_CrearBase.sql` crea las tablas. No crea la base. Ejecutalo una sola vez. Si las tablas ya existen, no lo vuelvas a correr: no es idempotente y fallaría al crearlas de nuevo. No borra nada.
3. `002_CrearAdministrador.sql` agrega las columnas de confirmación por correo y, solo si completás las variables, el usuario administrador. Es idempotente.
4. `003_ContenidoSitio.sql` crea las tablas del contenido editable del sitio. Es idempotente.

`001`, `002` y `003` también hacen `USE AilenMottaNails`, así que corren sobre esa misma base.

Para que el sitio publicado use esa base, configurá la cadena fuera del repositorio, con autenticación de Windows y sin contraseña:

- En JSON, la clave es `ConnectionStrings:Academia`.
- En el entorno o en el gestor de secretos, la variable es `ConnectionStrings__Academia`.

Ejemplo:

```text
Server=localhost;Database=AilenMottaNails;Trusted_Connection=True;Encrypt=True;TrustServerCertificate=True
```

No guardes usuario ni contraseña de SQL en el repositorio. En Development, con `ConnectionStrings:Academia` vacía, el sitio no abre SQL Server: usa el archivo SQLite `AilenMottaNails.Application/academia.db`.

## Producción

- Seguí el orden de la sección anterior en SSMS o sqlcmd. Usá una cuenta de aplicación con permisos de lectura y escritura sobre `AilenMottaNails` y conexión cifrada.
- Publicá con `dotnet publish AilenMottaNails.Application -c Release -o ./artifacts/web` y desplegá **solo la salida** en un servicio compatible con ASP.NET Core 9, por ejemplo IIS con el Hosting Bundle correspondiente. No sirvas el repositorio como archivos estáticos. Usá HTTPS, `ASPNETCORE_ENVIRONMENT=Production`, `ConnectionStrings__Academia` (con `Database=AilenMottaNails`) y `ADMIN_PASSWORD` en el gestor de secretos. El servidor rechaza Production sin SQL Server. Arrancá una instancia para inicializar los datos, luego activá la cuenta administrativa. No copies la base de desarrollo.
- Configurá el dominio HTTPS en el panel administrativo y seguí [Mercado Pago Argentina: Checkout Pro, webhooks y pruebas](docs/mercado-pago.md). Usá `MP_ACCESS_TOKEN` y `MP_WEBHOOK_SECRET` del mismo ambiente **en el host .NET**. Verificá la compra de prueba, la notificación y la devolución antes de abrir ventas. No hay cobros si falta la configuración.
- Hacé copias de seguridad cifradas y probá su restauración. Protegé los datos personales y la llave de firma JWT almacenada en `Ajustes`. Si usás varias instancias, compartí las claves de ASP.NET Data Protection, terminá HTTPS de forma confiable y configurá límites de uso en el proxy. Personalizá términos, contacto comercial, privacidad y política de devolución antes de lanzar el sitio.

## Capas y garantías

`Application` contiene controladores y vistas, `BLL` las reglas de pagos y progreso, `DAL` el contexto e índices, `Models` las entidades, `DataBaseScripts` el esquema y `Tests` las pruebas xUnit con SQLite aislada y un cliente Mercado Pago simulado.

La sesión usa JWT firmado en cookie HttpOnly (Secure en producción), revocable al cerrar todas las sesiones. Las contraseñas usan PasswordHasher de ASP.NET Core Identity. Las escrituras llevan token antifalsificación, excepto el webhook firmado. El historial de eventos y los intentos de cobro quedan en SQL; el panel muestra los últimos 150 eventos y 100 transacciones.

El servidor comprueba inscripción, secuencia de clases, apertura del enlace al PDF y avance del video (90 % mínimo, con límite por tiempo transcurrido). Esto no prueba la atención ni la comprensión. La constancia privada de finalización tiene código único y se puede imprimir o guardar como PDF. No es un título habilitante.
