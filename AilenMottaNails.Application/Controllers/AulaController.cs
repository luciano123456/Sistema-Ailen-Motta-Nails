using System.Security.Claims;
using AilenMottaNails.BLL.Service;
using AilenMottaNails.DAL;
using AilenMottaNails.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AilenMottaNails.Application.Controllers;

public record PanelAlumno(AvanceCurso[] Cursos, List<Pago> Pagos);
public record Clase(AvanceCurso Avance, Leccion Leccion);
public record Diploma(Inscripcion Inscripcion, string Instructor, string? Firma);
public record SolicitudAula(int CursoId, int LeccionId, int Segundos = 0, bool Inicio = false);

[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AulaController(AcademiaDb db) : Controller
{
    private int AlumnoId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private IQueryable<Inscripcion> Inscripciones() => db.Inscripciones
        .Where(i => i.Activa && i.UsuarioId == AlumnoId)
        .Include(i => i.Curso).ThenInclude(c => c.Lecciones)
        .Include(i => i.Progresos).AsSplitQuery();

    [HttpGet("/mis-cursos")]
    public async Task<IActionResult> MisCursos(CancellationToken ct)
    {
        var cursos = await Inscripciones().AsNoTracking().OrderByDescending(i => i.Fecha).ToListAsync(ct);
        var pagos = await db.Pagos.AsNoTracking().Include(p => p.Curso)
            .Where(p => p.UsuarioId == AlumnoId).OrderByDescending(p => p.Fecha).ThenByDescending(p => p.Id)
            .Take(10).ToListAsync(ct);
        return View(new PanelAlumno(cursos.Select(i => new AvanceCurso(i)).ToArray(), pagos));
    }

    [HttpGet("/aula/{cursoId:int}")]
    public async Task<IActionResult> Aula(int cursoId, int? leccionId, CancellationToken ct)
    {
        var inscripcion = await Inscripciones().AsNoTracking().SingleOrDefaultAsync(i => i.CursoId == cursoId, ct);
        if (inscripcion is null) return NotFound(new { error = "No tenés acceso a este curso." });
        var avance = new AvanceCurso(inscripcion);
        var leccion = leccionId.HasValue
            ? avance.Lecciones.FirstOrDefault(l => l.Id == leccionId)
            : avance.Siguiente ?? avance.Lecciones.FirstOrDefault();
        if (leccion is null) return NotFound(new { error = "No se encontró la clase." });
        if (!avance.Habilitada(leccion)) return Bloqueada();
        return View(new Clase(avance, leccion));
    }

    [HttpGet("/certificado/{cursoId:int}")]
    public async Task<IActionResult> Certificado(int cursoId, CancellationToken ct)
    {
        var inscripcion = await Inscripciones().AsNoTracking().Include(i => i.Usuario)
            .SingleOrDefaultAsync(i => i.CursoId == cursoId, ct);
        if (inscripcion is null || !new AvanceCurso(inscripcion).CertificadoDisponible)
            return NotFound(new { error = "El certificado no está disponible." });

        var datos = await db.Ajustes.Select(a => new { a.Instructor, a.Firma }).SingleAsync(ct);
        return View(new Diploma(inscripcion, datos.Instructor, datos.Firma));
    }

    private enum Accion { Video, Pdf, Completar }

    [HttpPost("/api/aula/progreso")]
    public Task<IActionResult> Progreso([FromBody] SolicitudAula? datos, CancellationToken ct) =>
        Actualizar(datos, Accion.Video, ct);

    [HttpPost("/api/aula/pdf")]
    public Task<IActionResult> Pdf([FromBody] SolicitudAula? datos, CancellationToken ct) =>
        Actualizar(datos, Accion.Pdf, ct);

    [HttpPost("/api/aula/completar")]
    public Task<IActionResult> Completar([FromBody] SolicitudAula? datos, CancellationToken ct) =>
        Actualizar(datos, Accion.Completar, ct);

    private ObjectResult Bloqueada() =>
        StatusCode(403, new { error = "Primero completá las clases anteriores." });

    private async Task<IActionResult> Actualizar(SolicitudAula? datos, Accion accion, CancellationToken ct)
    {
        if (!ModelState.IsValid || datos is null || datos.Segundos < 0)
            return BadRequest(new { error = "Los datos de la clase no son válidos." });

        var inscripcion = await Inscripciones().SingleOrDefaultAsync(i => i.CursoId == datos.CursoId, ct);
        var leccion = inscripcion?.Curso.Lecciones.FirstOrDefault(l => l.Id == datos.LeccionId);
        if (inscripcion is null || leccion is null)
            return NotFound(new { error = "No tenés acceso a esta clase." });

        var avance = new AvanceCurso(inscripcion);
        if (!avance.Habilitada(leccion)) return Bloqueada();
        var ahora = DateTime.UtcNow;
        switch (accion)
        {
            case Accion.Video:
                if (string.IsNullOrWhiteSpace(leccion.Video) || leccion.Duracion <= 0)
                    return BadRequest(new { error = "Esta clase no tiene un video disponible." });
                avance.RegistrarVideo(leccion, datos.Segundos, datos.Inicio, ahora);
                break;
            case Accion.Pdf:
                if (string.IsNullOrWhiteSpace(leccion.Pdf) ||
                    !(Url.IsLocalUrl(leccion.Pdf) || Uri.TryCreate(leccion.Pdf, UriKind.Absolute, out var url)
                        && url.Scheme == Uri.UriSchemeHttps))
                    return BadRequest(new { error = "El material no está disponible." });
                avance.AbrirPdf(leccion, ahora);
                break;
            case Accion.Completar:
                var emitido = avance.CertificadoDisponible;
                if (!avance.Completar(leccion, ahora))
                    return Conflict(new { error = "Todavía te falta ver el video o abrir el material de esta clase." });
                if (!emitido && avance.CertificadoDisponible)
                    db.Registros.Add(new Registro
                    {
                        UsuarioId = AlumnoId, Evento = "Certificado emitido", Detalle = $"Curso {datos.CursoId}"
                    });
                break;
        }

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Actualizado es un token de concurrencia; dos pestañas también pueden intentar crear el primer registro.
            return Conflict(new { error = "No pudimos guardar tu avance. Volvé a intentarlo." });
        }

        if (accion == Accion.Completar)
        {
            var destino = avance.Siguiente is { } siguiente
                ? $"/aula/{datos.CursoId}?leccionId={siguiente.Id}"
                : $"/certificado/{datos.CursoId}";
            return Ok(new { destino });
        }

        var estado = avance.Estado(leccion)!;
        return Ok(new
        {
            segundos = estado.Segundos,
            lista = avance.Lista(leccion),
            url = accion == Accion.Pdf ? leccion.Pdf : null
        });
    }
}
