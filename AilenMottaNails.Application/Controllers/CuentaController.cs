using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using AilenMottaNails.BLL.Service;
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
    IConfiguration config, IWebHostEnvironment env, ICorreoSalida correo, ILogger<CuentaController> log) : ControllerBase
{
    public record Credenciales([EmailAddress, MaxLength(254)] string Email, [MaxLength(160)] string? Clave,
        [MaxLength(100)] string? Nombre, [MaxLength(6)] string? Codigo);
    public record Activacion([MaxLength(256)] string Clave);

    const string AvisoCodigo = "Si hay una cuenta con ese correo, te enviamos un código de 6 dígitos. Revisá la bandeja y el spam.";

    [HttpPost("registro")]
    public async Task<IActionResult> Registro(Credenciales datos)
    {
        if (datos.Nombre?.Trim().Length is not >= 3) return BadRequest(new { error = "Ingresá tu nombre y apellido." });
        if (datos.Clave is not { Length: >= 10 }) return BadRequest(new { error = "La contraseña necesita al menos 10 caracteres." });
        var usuario = new Usuario { Nombre = datos.Nombre.Trim(), Email = Normal(datos.Email), Confirmado = !correo.Listo };
        usuario.ClaveHash = hash.HashPassword(usuario, datos.Clave);
        if (await db.Usuarios.AnyAsync(u => u.Email == usuario.Email)) return Duplicado();
        var codigoAlta = correo.Listo ? PrepararCodigo(usuario, "alta") : null;
        db.Usuarios.Add(usuario);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException) when (db.Entry(usuario).State == EntityState.Added) { return Duplicado(); }
        if (codigoAlta == null) return await Iniciar(usuario, "Registro");
        if (!await EnviarCodigo(usuario, codigoAlta, "Confirmá tu cuenta", "Para entrar a la academia usá este código"))
            return StatusCode(503, new { error = "Creamos la cuenta, pero no pudimos enviar el correo. Pedí otro código." });
        await AvisarBuzon("Nueva alumna", $"{usuario.Nombre} ({usuario.Email}) se registró en la academia.");
        return Ok(new { pendiente = true, mensaje = "Te enviamos un código de 6 dígitos para confirmar el correo. Revisá la bandeja y el spam." });
    }

    IActionResult Duplicado() => Conflict(new { error = "No pudimos registrar ese correo. Si ya tenés cuenta, ingresá." });

    [HttpPost("ingresar")]
    public async Task<IActionResult> Ingresar(Credenciales datos)
    {
        if (datos.Clave is not { Length: >= 10 }) return Unauthorized(new { error = "Revisá tu correo y tu contraseña." });
        var usuario = await db.Usuarios.SingleOrDefaultAsync(u => u.Email == Normal(datos.Email));
        if (usuario == null || hash.VerifyHashedPassword(usuario, usuario.ClaveHash, datos.Clave) == PasswordVerificationResult.Failed)
        {
            if (usuario == null) hash.HashPassword(new Usuario(), datos.Clave);
            db.Registros.Add(new Registro { UsuarioId = usuario?.Id, Evento = "Ingreso rechazado" });
            await db.SaveChangesAsync();
            return Unauthorized(new { error = "Revisá tu correo y tu contraseña." });
        }
        if (!usuario.Confirmado)
            return Ok(new { pendiente = true, mensaje = "Confirmá el código que te enviamos por correo." });
        return await Iniciar(usuario, "Ingreso");
    }

    [HttpPost("confirmar")]
    public async Task<IActionResult> Confirmar(Credenciales datos)
    {
        var usuario = await BuscarCodigo(datos, "alta");
        if (usuario == null) return CodigoInvalido();
        usuario.Confirmado = true;
        usuario.Codigo = null;
        usuario.CodigoVence = null;
        usuario.CodigoUso = null;
        await AvisarBuzon("Correo confirmado", $"{usuario.Nombre} ({usuario.Email}) confirmó la cuenta.");
        return await Iniciar(usuario, "Correo confirmado");
    }

    [HttpPost("reenviar")]
    public async Task<IActionResult> Reenviar(Credenciales datos)
    {
        var usuario = await db.Usuarios.SingleOrDefaultAsync(u => u.Email == Normal(datos.Email));
        if (usuario is { Confirmado: false } && correo.Listo)
        {
            var codigo = PrepararCodigo(usuario, "alta");
            await db.SaveChangesAsync();
            await EnviarCodigo(usuario, codigo, "Tu código de acceso", "Usá este código para confirmar la cuenta");
        }
        return Ok(new { pendiente = true, mensaje = AvisoCodigo });
    }

    [HttpPost("olvide")]
    public async Task<IActionResult> Olvide(Credenciales datos)
    {
        var usuario = await db.Usuarios.SingleOrDefaultAsync(u => u.Email == Normal(datos.Email) && u.Confirmado);
        if (usuario != null && correo.Listo)
        {
            var codigo = PrepararCodigo(usuario, "clave");
            await db.SaveChangesAsync();
            await EnviarCodigo(usuario, codigo, "Recuperar tu contraseña", "Usá este código para elegir una contraseña nueva. Vence en 15 minutos");
            await AvisarBuzon("Recuperación de contraseña", $"{usuario.Nombre} ({usuario.Email}) pidió un código para cambiar la contraseña.");
        }
        return Ok(new { enviado = true, mensaje = AvisoCodigo });
    }

    [HttpPost("restablecer")]
    public async Task<IActionResult> Restablecer(Credenciales datos)
    {
        if (datos.Clave is not { Length: >= 10 }) return BadRequest(new { error = "La contraseña necesita al menos 10 caracteres." });
        var usuario = await BuscarCodigo(datos, "clave");
        if (usuario == null) return CodigoInvalido();
        usuario.ClaveHash = hash.HashPassword(usuario, datos.Clave);
        usuario.Codigo = null;
        usuario.CodigoVence = null;
        usuario.CodigoUso = null;
        usuario.Sesion = Guid.NewGuid();
        await AvisarBuzon("Contraseña actualizada", $"{usuario.Nombre} ({usuario.Email}) cambió la contraseña.");
        try { await correo.EnviarAsync(usuario.Email, "Cambiaste tu contraseña", $"{usuario.Nombre}, la contraseña de la academia quedó actualizada. Si no fuiste vos, escribinos."); }
        catch (Exception ex) { log.LogWarning(ex, "No salió el aviso de contraseña actualizada."); }
        return await Iniciar(usuario, "Contraseña restablecida");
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
        usuario.Rol = "Administrador";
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

    static string Normal(string email) => email.Trim().ToLowerInvariant();

    async Task<Usuario?> BuscarCodigo(Credenciales datos, string uso)
    {
        if (datos.Codigo is not { Length: 6 }) return null;
        var usuario = await db.Usuarios.SingleOrDefaultAsync(u => u.Email == Normal(datos.Email));
        if (usuario == null || usuario.CodigoUso != uso || usuario.CodigoVence < DateTime.UtcNow || !Coincide(usuario.Codigo, datos.Codigo))
            return null;
        return usuario;
    }

    IActionResult CodigoInvalido() => BadRequest(new { error = "El código no coincide o ya venció. Pedí otro." });

    static string PrepararCodigo(Usuario usuario, string uso)
    {
        var codigo = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        var salt = RandomNumberGenerator.GetBytes(16);
        var digest = SHA256.HashData(salt.Concat(Encoding.UTF8.GetBytes(codigo)).ToArray());
        usuario.Codigo = Convert.ToHexString(salt) + "." + Convert.ToHexString(digest);
        usuario.CodigoVence = DateTime.UtcNow.AddMinutes(15);
        usuario.CodigoUso = uso;
        return codigo;
    }

    static bool Coincide(string? guardado, string codigo)
    {
        var partes = guardado?.Split('.');
        if (partes is not [var sal, var dig]) return false;
        try
        {
            var digest = SHA256.HashData(Convert.FromHexString(sal).Concat(Encoding.UTF8.GetBytes(codigo)).ToArray());
            return CryptographicOperations.FixedTimeEquals(digest, Convert.FromHexString(dig));
        }
        catch (FormatException) { return false; }
    }

    async Task<bool> EnviarCodigo(Usuario usuario, string codigo, string asunto, string intro)
    {
        try
        {
            await correo.EnviarAsync(usuario.Email, asunto, $"{usuario.Nombre}, {intro}: {codigo}. Vence en 15 minutos.");
            return true;
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "No se pudo enviar el código a {Email}.", usuario.Email);
            return false;
        }
    }

    async Task AvisarBuzon(string asunto, string texto)
    {
        if (correo.Buzon.Length == 0) return;
        try { await correo.EnviarAsync(correo.Buzon, $"[Academia] {asunto}", texto); }
        catch (Exception ex) { log.LogWarning(ex, "No se pudo avisar al buzón de la academia."); }
    }

    async Task<IActionResult> Iniciar(Usuario usuario, string evento)
    {
        db.Registros.Add(new Registro { UsuarioId = usuario.Id, Evento = evento });
        await db.SaveChangesAsync();
        var vence = DateTime.UtcNow.AddHours(Usuario.EsAdministrador(usuario.Rol) ? 4 : 24);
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
