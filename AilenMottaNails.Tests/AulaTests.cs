using System.Security.Claims;
using AilenMottaNails.Application.Controllers;
using AilenMottaNails.BLL.Service;
using AilenMottaNails.DAL;
using AilenMottaNails.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace AilenMottaNails.Tests;

public sealed class AulaTests : IDisposable
{
    private readonly SqliteConnection conexion = new("Data Source=:memory:");
    private readonly AcademiaDb db;
    private const string Firma = "data:image/png;base64,AA==";

    public AulaTests()
    {
        conexion.Open();
        db = new AcademiaDb(new DbContextOptionsBuilder<AcademiaDb>().UseSqlite(conexion).Options);
        db.Database.EnsureCreated();
        db.AddRange(new Ajustes { Firma = Firma }, new Usuario { Id = 1, Nombre = "Lucía", Email = "a@example.com" },
            new Usuario { Id = 2, Email = "b@example.com" },
            new Curso
            {
                Id = 7, Titulo = "Manicura",
                Lecciones = [
                    new() { Id = 10, Orden = 2, Pdf = "/guia.pdf" },
                    new() { Id = 11, Orden = 1, Video = "/intro.mp4", Duracion = 18 },
                    new() { Id = 12, Orden = 3, Texto = "Ejercicio" }
                ]
            },
            new Inscripcion { UsuarioId = 1, CursoId = 7 },
            new Pago { UsuarioId = 1, CursoId = 7, Estado = "pending" },
            new Pago { UsuarioId = 2, CursoId = 7, Estado = "approved" });
        db.SaveChanges();
    }

    private AulaController Aula(int usuario = 1)
    {
        db.ChangeTracker.Clear();
        var contexto = new ControllerContext
        {
            RouteData = new(),
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                    [new Claim(ClaimTypes.NameIdentifier, usuario.ToString())], "jwt"))
            }
        };
        return new AulaController(db) { ControllerContext = contexto, Url = new UrlHelper(contexto) };
    }

    [Fact]
    public void LosLatidosNoAdelantanElRelojNiAcumulanTiempoInactivo()
    {
        var video = new Leccion { Id = 1, Video = "/video.mp4", Duracion = 101 };
        var avance = new AvanceCurso(new Inscripcion { Curso = new Curso { Lecciones = [video] } });
        var inicio = DateTime.UtcNow;
        void Latido(double tiempo, int posicion = int.MaxValue) =>
            avance.RegistrarVideo(video, posicion, false, inicio.AddSeconds(tiempo));

        Latido(0);
        var estado = Assert.Single(avance.Inscripcion.Progresos);
        Assert.Equal(0, estado.Segundos);
        Latido(2.6);
        Latido(2.9);
        Assert.Equal(2, estado.Segundos);
        Latido(3.1);
        Assert.Equal(3, estado.Segundos);
        Latido(18);
        Assert.Equal(13, estado.Segundos);
        Latido(100);
        Latido(101, 2);
        Assert.Equal(13, estado.Segundos);
        avance.RegistrarVideo(video, 101, true, inicio.AddSeconds(104));
        Latido(105);
        Assert.Equal(14, estado.Segundos);
        estado.Segundos = 90;
        Assert.False(avance.Completar(video, inicio.AddSeconds(105)));
        Latido(106);
        Assert.True(avance.Lista(video));
        Latido(116);
        Latido(120);
        Assert.Equal(101, estado.Segundos);
    }

    [Fact]
    public async Task PanelPersonalYAccesoSoloConInscripcionActiva()
    {
        var panel = Assert.IsType<PanelAlumno>(Assert.IsType<ViewResult>(await Aula().MisCursos(default)).Model);
        Assert.Equal("pending", Assert.Single(panel.Pagos).Estado);
        Assert.Equal(7, Assert.Single(panel.Cursos).Inscripcion.CursoId);
        Assert.IsType<NotFoundObjectResult>(await Aula(2).Aula(7, null, default));
        Assert.IsType<NotFoundObjectResult>(await Aula(2).Progreso(new(7, 11, 18), default));
        Assert.IsType<NotFoundObjectResult>(await Aula().Completar(new(7, 999), default));
        Assert.IsType<NotFoundObjectResult>(await Aula().Certificado(7, default));
        Assert.Empty(db.Progresos);
    }

    [Fact]
    public async Task VideoPdfTextoYCertificadoSonSecuencialesYReintentables()
    {
        async Task<Clase> Reanudar() =>
            Assert.IsType<Clase>(Assert.IsType<ViewResult>(await Aula().Aula(7, null, default)).Model);

        Assert.Equal(11, (await Reanudar()).Leccion.Id);
        Assert.Equal(403, Assert.IsType<ObjectResult>(await Aula().Aula(7, 10, default)).StatusCode);
        Assert.Equal(403, Assert.IsType<ObjectResult>(await Aula().Pdf(new(7, 10), default)).StatusCode);
        Assert.Equal(403, Assert.IsType<ObjectResult>(await Aula().Completar(new(7, 12), default)).StatusCode);
        Assert.IsType<OkObjectResult>(await Aula().Progreso(new(7, 11, 18), default));
        Assert.IsType<ConflictObjectResult>(await Aula().Completar(new(7, 11, 18), default));
        var video = db.Progresos.Single();
        Assert.Equal(0, video.Segundos);
        video.Segundos = 16;
        db.SaveChanges();
        Assert.IsType<ConflictObjectResult>(await Aula().Completar(new(7, 11), default));
        video = db.Progresos.Single();
        video.Segundos = 17;
        db.SaveChanges();
        var clase = await Reanudar();
        Assert.Equal(17, clase.Avance.Estado(clase.Leccion)!.Segundos);
        Assert.IsType<OkObjectResult>(await Aula().Completar(new(7, 11), default));
        Assert.Equal(10, (await Reanudar()).Leccion.Id);
        Assert.IsType<ConflictObjectResult>(await Aula().Completar(new(7, 10), default));
        Assert.IsType<OkObjectResult>(await Aula().Pdf(new(7, 10), default));
        Assert.IsType<OkObjectResult>(await Aula().Completar(new(7, 10), default));
        Assert.Equal(12, (await Reanudar()).Leccion.Id);
        Assert.IsType<NotFoundObjectResult>(await Aula().Certificado(7, default));
        Assert.IsType<OkObjectResult>(await Aula().Completar(new(7, 12), default));
        var diploma = Assert.IsType<Diploma>(Assert.IsType<ViewResult>(await Aula().Certificado(7, default)).Model);
        Assert.NotNull(diploma.Inscripcion.Certificado);
        Assert.Equal("Lucía", diploma.Inscripcion.Usuario.Nombre);
        Assert.Equal(Firma, diploma.Firma);
        Assert.IsType<OkObjectResult>(await Aula().Completar(new(7, 12), default));
        Assert.Equal(diploma.Inscripcion.Certificado, db.Inscripciones.Single().Certificado);
        Assert.Single(db.Registros);
        Assert.IsType<NotFoundObjectResult>(await Aula(2).Certificado(7, default));
        db.Inscripciones.Single().Activa = false;
        db.SaveChanges();
        Assert.IsType<NotFoundObjectResult>(await Aula().Certificado(7, default));
        Assert.IsType<NotFoundObjectResult>(await Aula().Aula(7, null, default));
    }

    [Fact]
    public async Task LaFechaYElCodigoNoReemplazanElProgresoReal()
    {
        var inscripcion = db.Inscripciones.Single();
        inscripcion.Completado = DateTime.UtcNow;
        inscripcion.Certificado = "AM-INCOMPLETO";
        db.SaveChanges();
        Assert.IsType<NotFoundObjectResult>(await Aula().Certificado(7, default));
    }

    public void Dispose()
    {
        db.Dispose();
        conexion.Dispose();
    }
}
