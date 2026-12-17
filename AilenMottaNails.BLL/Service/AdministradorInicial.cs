using System.Text.RegularExpressions;
using AilenMottaNails.DAL;
using AilenMottaNails.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace AilenMottaNails.BLL.Service;

public static class AdministradorInicial
{
    public static async Task Columnas(AcademiaDb db)
    {
        if (db.Database.IsSqlite())
        {
            var conn = db.Database.GetDbConnection();
            if (conn.State != System.Data.ConnectionState.Open) await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT 1 FROM pragma_table_info('Usuarios') WHERE name = 'Confirmado'";
            if (await cmd.ExecuteScalarAsync() != null) return;
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE Usuarios ADD COLUMN Confirmado INTEGER NOT NULL DEFAULT 1");
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE Usuarios ADD COLUMN Codigo TEXT NULL");
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE Usuarios ADD COLUMN CodigoVence TEXT NULL");
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE Usuarios ADD COLUMN CodigoUso TEXT NULL");
            return;
        }

        if (!db.Database.IsSqlServer()) return;
        await db.Database.ExecuteSqlRawAsync("""
            IF COL_LENGTH(N'dbo.Usuarios', N'Confirmado') IS NULL
                ALTER TABLE dbo.Usuarios ADD Confirmado bit NOT NULL CONSTRAINT DF_Usuarios_Confirmado DEFAULT (1);
            IF COL_LENGTH(N'dbo.Usuarios', N'Codigo') IS NULL
                ALTER TABLE dbo.Usuarios ADD Codigo nvarchar(120) NULL;
            IF COL_LENGTH(N'dbo.Usuarios', N'CodigoVence') IS NULL
                ALTER TABLE dbo.Usuarios ADD CodigoVence datetime2 NULL;
            IF COL_LENGTH(N'dbo.Usuarios', N'CodigoUso') IS NULL
                ALTER TABLE dbo.Usuarios ADD CodigoUso nvarchar(20) NULL;
            """);
    }

    public static async Task TablasSitio(AcademiaDb db)
    {
        if (!db.Database.IsSqlite() && !db.Database.IsSqlServer()) return;
        var conn = db.Database.GetDbConnection();
        if (conn.State != System.Data.ConnectionState.Open) await conn.OpenAsync();
        var sqlite = db.Database.IsSqlite();
        var faltan = new List<string>();
        foreach (var tabla in new[] { "Sitios", "VentajasSitio", "PreguntasSitio" })
            if (!await Existe(conn, sqlite, tabla)) faltan.Add(tabla);
        if (faltan.Count == 0) return;

        foreach (var lote in Partir(db.Database.GenerateCreateScript()))
        {
            var tabla = TablaNueva(lote);
            var indice = IndiceNuevo(lote);
            if (tabla != null && faltan.Contains(tabla) || indice != null && faltan.Contains(indice))
                await db.Database.ExecuteSqlRawAsync(lote);
        }
    }

    static async Task<bool> Existe(System.Data.Common.DbConnection conn, bool sqlite, string tabla)
    {
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sqlite
            ? "SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = @nombre"
            : "SELECT 1 FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME = @nombre";
        var p = cmd.CreateParameter();
        p.ParameterName = "@nombre";
        p.Value = tabla;
        cmd.Parameters.Add(p);
        return await cmd.ExecuteScalarAsync() != null;
    }

    static IEnumerable<string> Partir(string script)
    {
        var sinGo = string.Join('\n', script.Replace("\r\n", "\n").Split('\n')
            .Where(linea => !linea.Trim().Equals("GO", StringComparison.OrdinalIgnoreCase)));
        foreach (var parte in sinGo.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var sql = parte.Trim();
            if (sql.StartsWith("CREATE", StringComparison.OrdinalIgnoreCase)) yield return sql;
        }
    }

    static string? TablaNueva(string sql)
    {
        var m = Regex.Match(sql, @"CREATE TABLE\s+(?:IF NOT EXISTS\s+)?(?:\[dbo\]\.)?[\[""]?(Sitios|VentajasSitio|PreguntasSitio)[\[""]?", RegexOptions.IgnoreCase);
        return m.Success ? m.Groups[1].Value : null;
    }

    static string? IndiceNuevo(string sql)
    {
        var m = Regex.Match(sql, @"CREATE\s+(?:UNIQUE\s+)?INDEX\s+.+?\s+ON\s+(?:\[dbo\]\.)?[\[""]?(Sitios|VentajasSitio|PreguntasSitio)[\[""]?", RegexOptions.IgnoreCase);
        return m.Success ? m.Groups[1].Value : null;
    }

    public static async Task Asegurar(AcademiaDb db, IPasswordHasher<Usuario> hash, IConfiguration config)
    {
        var correo = (config["Administrador:Correo"] ?? "").Trim().ToLowerInvariant();
        var clave = config["Administrador:Clave"];
        if (correo.Length >= 6 && correo.Contains('@') && clave is { Length: >= 10 })
        {
            var nombre = config["Administrador:Nombre"]?.Trim();
            if (string.IsNullOrWhiteSpace(nombre)) nombre = "Ailen Motta";
            var usuario = await db.Usuarios.SingleOrDefaultAsync(u => u.Email == correo);
            if (usuario == null)
            {
                usuario = new Usuario { Nombre = nombre, Email = correo, Rol = "Administrador", Confirmado = true };
                usuario.ClaveHash = hash.HashPassword(usuario, clave);
                db.Usuarios.Add(usuario);
            }
            else if (!Usuario.EsAdministrador(usuario.Rol))
            {
                usuario.Nombre = nombre;
                usuario.Rol = "Administrador";
                usuario.Confirmado = true;
                usuario.ClaveHash = hash.HashPassword(usuario, clave);
                usuario.Sesion = Guid.NewGuid();
            }
        }

        if (await db.Usuarios.AnyAsync(u => u.Rol == "Administrador" || u.Rol == "Admin"))
        {
            var ajustes = await db.Ajustes.SingleAsync();
            ajustes.Activado = true;
        }
        await db.SaveChangesAsync();
    }
}
