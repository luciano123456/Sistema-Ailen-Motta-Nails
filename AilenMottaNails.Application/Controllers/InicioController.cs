using System.Security.Claims;
using AilenMottaNails.BLL.Service;
using AilenMottaNails.DAL;
using AilenMottaNails.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AilenMottaNails.Application.Controllers;

public record Ficha(int Id, string Titulo, string Nivel, string Descripcion, string Imagen, int Precio,
    bool Muestra, int Clases, bool Inscripta);
public record Portada(List<Ficha> Cursos, SitioDocumento Sitio);

public class InicioController(AcademiaDb db, SitioLectura sitio) : Controller
{
    int Alumna => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;
    bool Editor => Request.Query["editor"] == "1" && (User.IsInRole("Administrador") || User.IsInRole("Admin"));

    [HttpGet("/")]
    public async Task<IActionResult> Index()
    {
        var id = Alumna;
        var editor = Editor;
        var pagina = await sitio.Actual();
        ViewData["Sitio"] = pagina;
        var cursos = await db.Cursos.AsNoTracking().Where(c => c.Publicado)
            .OrderBy(c => c.Muestra).ThenByDescending(c => c.Muestra ? -c.Id : c.Id)
            .Select(c => new Ficha(c.Id, c.Titulo, c.Nivel, c.Descripcion, c.Imagen, c.Precio,
                c.Muestra, c.Lecciones.Count, !editor && db.Inscripciones.Any(i => i.UsuarioId == id && i.CursoId == c.Id && i.Activa)))
            .ToListAsync();
        return View(new Portada(cursos, pagina));
    }

    [HttpGet("/cursos/{id:int}")]
    public async Task<IActionResult> Curso(int id)
    {
        var curso = await db.Cursos.AsNoTracking().Include(c => c.Lecciones.OrderBy(l => l.Orden))
            .SingleOrDefaultAsync(c => c.Publicado && c.Id == id);
        if (curso == null) return NotFound();
        var uid = Alumna;
        ViewBag.Inscripta = await db.Inscripciones.AnyAsync(i => i.UsuarioId == uid && i.CursoId == id && i.Activa);
        return View(curso);
    }

    [Authorize, HttpPost("/api/inscripciones/{id:int}")]
    public async Task<IActionResult> Inscribir(int id)
    {
        var uid = Alumna;
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        if (!await db.Cursos.AnyAsync(c => c.Id == id && c.Publicado && c.Precio == 0 && !c.Muestra))
            return BadRequest(new { error = "Este curso no tiene inscripción gratuita." });
        var inscripcion = await db.Inscripciones.SingleOrDefaultAsync(i => i.CursoId == id && i.UsuarioId == uid);
        if (inscripcion is not { Activa: true })
        {
            if (inscripcion == null) db.Inscripciones.Add(new Inscripcion { CursoId = id, UsuarioId = uid });
            else inscripcion.Activa = true;
            db.Registros.Add(new Registro { UsuarioId = uid, Evento = "Inscripción gratuita", Detalle = $"Curso {id}" });
            await db.SaveChangesAsync();
        }
        await tx.CommitAsync();
        return Ok(new { url = $"/aula/{id}" });
    }
}
