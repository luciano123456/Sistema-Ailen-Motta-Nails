using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using AilenMottaNails.BLL.Service;
using AilenMottaNails.DAL;
using AilenMottaNails.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AilenMottaNails.Application.Controllers;

public record Panel(List<Curso> Cursos, List<Pago> Pagos, List<Registro> Registros,
    List<Usuario> Usuarios, Ajustes Ajustes, int Inscriptas, bool PagosConfigurados);
public record Tema([Required, MaxLength(160)] string Titulo, [MaxLength(30000)] string? Texto,
    [MaxLength(2000)] string? Video, [Range(0, 43200)] int Duracion, [MaxLength(2000)] string? Pdf);
public record Edicion(int Id, Guid Version, [Required, MaxLength(120)] string Titulo,
    [Required, MaxLength(2000)] string Descripcion, [Required, MaxLength(2000)] string Imagen,
    [Required] string Nivel, [Range(0, 50000000)] int Precio, bool Publicado, List<Tema>? Lecciones);
public record Configuracion([MaxLength(255)] string? Url, [Required, MaxLength(100)] string Instructor,
    [MaxLength(550000)] string? Firma, bool Quitar);
public record EditorSitio(SitioDocumento Sitio, List<Curso> Cursos, DateTime Actualizado);

[Authorize]
public class AdminController(AcademiaDb db, IConfiguration config) : Controller
{
    int Uid => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet("/administracion")]
    public async Task<IActionResult> Index()
    {
        if (!User.IsInRole("Administrador") && !User.IsInRole("Admin")) return View("Activar", !(await db.Ajustes.Select(a => a.Activado).SingleAsync()));
        var ajustes = await db.Ajustes.AsNoTracking().SingleAsync();
        return View(new Panel(
            await db.Cursos.AsNoTracking().OrderByDescending(c => c.Id).ToListAsync(),
            await db.Pagos.AsNoTracking().Include(p => p.Usuario).Include(p => p.Curso).OrderByDescending(p => p.Actualizado).Take(100).ToListAsync(),
            await db.Registros.AsNoTracking().OrderByDescending(r => r.Id).Take(150).ToListAsync(),
            await db.Usuarios.AsNoTracking().OrderByDescending(u => u.Id).Take(100).ToListAsync(),
            ajustes, await db.Inscripciones.CountAsync(i => i.Activa),
            !string.IsNullOrWhiteSpace(config["MP_ACCESS_TOKEN"]) && !string.IsNullOrWhiteSpace(config["MP_WEBHOOK_SECRET"]) && ajustes.Url != ""));
    }

    async Task<bool> Bloqueado(int cursoId) =>
        await db.Inscripciones.AnyAsync(i => i.CursoId == cursoId) ||
        await db.Pagos.AnyAsync(p => p.CursoId == cursoId && p.Estado != "error_preferencia");

    [Authorize(Roles = "Administrador,Admin"), HttpGet("/administracion/curso/{id:int}")]
    public async Task<IActionResult> Editar(int id)
    {
        ViewBag.Bloqueado = id != 0 && await Bloqueado(id);
        if (id == 0) return View(new Curso { Lecciones = [new()] });
        var curso = await db.Cursos.AsNoTracking().Include(c => c.Lecciones.OrderBy(l => l.Orden)).SingleOrDefaultAsync(c => c.Id == id);
        return curso == null ? NotFound() : View(curso);
    }

    static bool Https(string? url) => Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps && uri.UserInfo == "" && uri.IsWellFormedOriginalString();

    static bool Recurso(string? url, string local) => string.IsNullOrWhiteSpace(url) || url == local || Https(url);

    [Authorize(Roles = "Administrador,Admin"), HttpPost("/api/admin/curso"), RequestSizeLimit(3500000)]
    public async Task<IActionResult> Guardar([FromBody] Edicion datos)
    {
        if (!ModelState.IsValid || datos == null || datos.Nivel is not ("Inicial" or "Intermedio" or "Avanzado") ||
            !(datos.Imagen is "/rusa.webp" or "/gel.webp" or "/french.webp" or "/color.webp" || Https(datos.Imagen)))
            return BadRequest(new { error = "Revisá los campos, el precio y la URL de la portada." });
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var curso = datos.Id == 0 ? new Curso() :
            await db.Cursos.Include(c => c.Lecciones).SingleOrDefaultAsync(c => c.Id == datos.Id);
        if (curso == null) return NotFound();
        if (datos.Id != 0 && datos.Version != curso.Version)
            return Conflict(new { error = "Este curso cambió. Recargá la página." });
        if (datos.Id == 0 || !await Bloqueado(datos.Id))
        {
            if (datos.Lecciones is not { Count: > 0 and <= 100 })
                return BadRequest(new { error = "Cargá de 1 a 100 clases." });
            curso.Lecciones.Clear();
            foreach (var t in datos.Lecciones)
            {
                var video = string.IsNullOrWhiteSpace(t.Video) ? null : t.Video.Trim();
                var pdf = string.IsNullOrWhiteSpace(t.Pdf) ? null : t.Pdf.Trim();
                if (!Recurso(video, "/intro.mp4") || !Recurso(pdf, "/guia.pdf") || video != null && t.Duracion < 1)
                    return BadRequest(new { error = "Usá enlaces HTTPS y completá la duración de cada video." });
                curso.Lecciones.Add(new Leccion { Orden = curso.Lecciones.Count + 1, Titulo = t.Titulo.Trim(),
                    Texto = t.Texto?.Trim() ?? "", Pdf = pdf, Video = video, Duracion = video == null ? 0 : t.Duracion });
            }
            curso.Muestra = curso.Lecciones.Any(l => l.Texto == "" && l.Video == null && l.Pdf == null);
            if (curso.Muestra && datos.Publicado)
                return BadRequest(new { error = "Completá todas las clases antes de publicar o guardá como borrador." });
        }
        else if (datos.Lecciones != null)
            return Conflict(new { error = "Ya hay inscripciones o compras. Recargá para conservar las clases." });
        curso.Version = Guid.NewGuid();
        curso.Titulo = datos.Titulo.Trim();
        curso.Descripcion = datos.Descripcion.Trim();
        curso.Precio = datos.Precio;
        curso.Nivel = datos.Nivel;
        curso.Imagen = datos.Imagen;
        curso.Publicado = datos.Publicado;
        if (datos.Id == 0) db.Cursos.Add(curso);
        await db.SaveChangesAsync();
        db.Registros.Add(new Registro { UsuarioId = Uid, Evento = curso.Publicado ? "Curso publicado" : "Curso en borrador",
            Detalle = $"Curso {curso.Id} · {curso.Titulo} · ARS {curso.Precio}" });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return Ok(new { curso.Id });
    }

    [Authorize(Roles = "Administrador,Admin"), HttpPost("/api/admin/ajustes"), RequestSizeLimit(600000)]
    public async Task<IActionResult> Ajustar([FromBody] Configuracion datos)
    {
        var url = datos?.Url?.Trim().TrimEnd('/') ?? "";
        if (!ModelState.IsValid || datos == null || (url != "" && (!Https(url) || new Uri(url).PathAndQuery != "/" || new Uri(url).Fragment != "")))
            return BadRequest(new { error = "Revisá el nombre y el dominio HTTPS, sin rutas ni parámetros." });
        var ajustes = await db.Ajustes.SingleAsync();
        ajustes.Url = url;
        ajustes.Instructor = datos.Instructor.Trim();
        if (datos.Quitar) ajustes.Firma = null;
        else if (!string.IsNullOrEmpty(datos.Firma))
        {
            const string prefix = "data:image/png;base64,";
            var buffer = new byte[420000];
            if (!datos.Firma.StartsWith(prefix, StringComparison.Ordinal) ||
                !Convert.TryFromBase64String(datos.Firma[prefix.Length..], buffer, out var count) || count < 24 ||
                !buffer.AsSpan(0, 8).SequenceEqual(new byte[]{137,80,78,71,13,10,26,10}))
                return BadRequest(new { error = "Usá una firma PNG válida." });
            ajustes.Firma = datos.Firma;
        }
        db.Registros.Add(new Registro { UsuarioId = Uid, Evento = "Edición de configuración" });
        await db.SaveChangesAsync();
        return Ok(new { });
    }

    [Authorize(Roles = "Administrador,Admin"), HttpGet("/administracion/sitio")]
    public async Task<IActionResult> Sitio()
    {
        await SitioPublico.Asegurar(db);
        var sitio = await db.Sitios.AsNoTracking().Include(s => s.Ventajas).Include(s => s.Preguntas).SingleAsync();
        return View(new EditorSitio(SitioPublico.Leer(sitio),
            await db.Cursos.AsNoTracking().OrderByDescending(c => c.Id).ToListAsync(), sitio.Actualizado));
    }

    [Authorize(Roles = "Administrador,Admin"), HttpPost("/api/admin/sitio"), RequestSizeLimit(500000)]
    public async Task<IActionResult> GuardarSitio([FromBody] SitioDocumento? datos)
    {
        if (datos == null) return BadRequest(new { error = "No llegaron los cambios." });
        SitioPublico.Normalizar(datos);
        ModelState.Clear();
        if (!TryValidateModel(datos))
            return BadRequest(new { error = "Revisá los textos: hay un campo vacío o demasiado largo." });
        var error = SitioPublico.Validar(datos);
        if (error != null) return BadRequest(new { error });
        var sitio = await db.Sitios.Include(s => s.Ventajas).Include(s => s.Preguntas).SingleAsync();
        SitioPublico.Aplicar(sitio, datos);
        db.Registros.Add(new Registro { UsuarioId = Uid, Evento = "Edición del sitio", Detalle = sitio.PortadaTitulo });
        await db.SaveChangesAsync();
        return Ok(new { });
    }
}
