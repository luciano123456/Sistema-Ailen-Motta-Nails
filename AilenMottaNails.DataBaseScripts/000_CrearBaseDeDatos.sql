/*
    Sistema Ailen Motta Nails
    Crea la base propia de la academia.

    Ejecutalo primero, en SSMS, contra la instancia de SQL Server.
    Después, en este orden: 001_CrearBase.sql, 002_CrearAdministrador.sql
    y 003_ContenidoSitio.sql.

    Es idempotente. Si AilenMottaNails ya existe, no la vuelve a crear
    y no borra tablas ni datos.
*/

IF DB_ID(N'AilenMottaNails') IS NULL CREATE DATABASE AilenMottaNails;
GO
USE AilenMottaNails;
GO
