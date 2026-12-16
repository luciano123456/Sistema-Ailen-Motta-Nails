using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using AilenMottaNails.DAL;
using AilenMottaNails.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace AilenMottaNails.Application.Controllers;

[ApiController, Route("api/cuenta"), EnableRateLimiting("cuenta"), RequestSizeLimit(4096)]
public class CuentaController(AcademiaDb db, IPasswordHasher<Usuario> hash, TokenValidationParameters jwt,
    IConfiguration config, IWebHostEnvironment env) : ControllerBase
{
    public record Credenciales([EmailAddress, MaxLength(254)] string Email, [MinLength(10), MaxLength(160)] string Clave,
        [MaxLength(100)] string? Nombre);
    public record Activacion([MaxLength(256)] string Clave);

    [HttpPost("registro")]
    public async Task<IActionResult> Registro(Credenciales datos)
    {
        if (datos.Nombre?.Trim().Length is not >= 3) return BadRequest(new { error = "Ingresá tu nombre y apellido." });
        var usuario = new Usuario { Nombre = datos.Nombre.Trim(), Email = datos.Email.Trim().ToLowerInvariant() };
        usuario.ClaveHash = hash.HashPassword(usuario, datos.Clave);
        if (await db.Usuarios.AnyAsync(u => u.Email == usuario.Email)) return Duplicado();
        db.Usuarios.Add(usuario);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException) when (db.Entry(usuario).State == EntityState.Added) { return Duplicado(); }
        return await Iniciar(usuario, "Registro");
    }

    IActionResult Duplicado() => Conflict(new { error = "No pudimos registrar ese correo. Si ya tenés cuenta, ingresá." });

    [HttpPost("ingresar")]
    public async Task<IActionResult> Ingresar(Credenciales datos)
    {
        var email = datos.Email.Trim().ToLowerInvariant();
        var usuario = await db.Usuarios.SingleOrDefaultAsync(u => u.Email == email);
        if (usuario == null || hash.VerifyHashedPassword(usuario, usuario.ClaveHash, datos.Clave) == PasswordVerificationResult.Failed)
        {
            if (usuario == null) hash.HashPassword(new Usuario(), datos.Clave);
            db.Registros.Add(new Registro { UsuarioId = usuario?.Id, Evento = "Ingreso rechazado" });
            await db.SaveChangesAsync();
            return Unauthorized(new { error = "Revisá tu correo y tu contraseña." });
        }
        return await Iniciar(usuario, "Ingreso");
    }

    [Authorize, HttpPost("activar")]
    public async Task<IActionResult> Activar(Activacion datos)
    {
        var ajustes = await db.Ajustes.SingleAsync();
        var esperada = config["ADMIN_PASSWORD"];
        var usuario = await Actual();
        if (ajustes.Activado || esperada is not { Length: >= 16 } ||
            !CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(esperada)),
                SHA256.HashData(Encoding.UTF8.GetBytes(datos.Clave))))
        {
            db.Registros.Add(new Registro { UsuarioId = usuario.Id, Evento = "Activación rechazada" });
            await db.SaveChangesAsync();
            return BadRequest(new { error = "Activación no disponible o clave incorrecta." });
        }
        ajustes.Activado = true;
        usuario.Rol = "Admin";
        usuario.Sesion = Guid.NewGuid();
        return await Iniciar(usuario, "Activación de la administración");
    }

    [Authorize, HttpPost("salir")]
    public async Task<IActionResult> Salir()
    {
        var usuario = await Actual();
        usuario.Sesion = Guid.NewGuid();
        db.Registros.Add(new Registro { UsuarioId = usuario.Id, Evento = "Cierre de sesiones" });
        await db.SaveChangesAsync();
        Response.Cookies.Delete("am.aula");
        return Ok(new { });
    }

    Task<Usuario> Actual() => db.Usuarios.SingleAsync(u => u.Id == int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!));

    async Task<IActionResult> Iniciar(Usuario usuario, string evento)
    {
        db.Registros.Add(new Registro { UsuarioId = usuario.Id, Evento = evento });
        await db.SaveChangesAsync();
        var vence = DateTime.UtcNow.AddHours(usuario.Rol == "Admin" ? 4 : 24);
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor {
            Issuer = jwt.ValidIssuer, Audience = jwt.ValidAudience, Expires = vence,
            SigningCredentials = new SigningCredentials(jwt.IssuerSigningKey, SecurityAlgorithms.HmacSha512),
            Subject = new ClaimsIdentity([
                new Claim(ClaimTypes.NameIdentifier, usuario.Id.ToString()),
                new Claim(ClaimTypes.Name, usuario.Nombre),
                new Claim(ClaimTypes.Role, usuario.Rol),
                new Claim("sesion", usuario.Sesion.ToString())])
        });
        Response.Cookies.Append("am.aula", token, new CookieOptions {
            Expires = vence, HttpOnly = true, SameSite = SameSiteMode.Lax, Secure = !env.IsDevelopment() || Request.IsHttps, Path = "/"
        });
        return Ok(new { usuario.Rol });
    }
}
