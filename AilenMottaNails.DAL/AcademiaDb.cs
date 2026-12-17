using AilenMottaNails.Models;
using Microsoft.EntityFrameworkCore;

namespace AilenMottaNails.DAL;

public class AcademiaDb(DbContextOptions<AcademiaDb> options) : DbContext(options)
{
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Curso> Cursos => Set<Curso>();
    public DbSet<Leccion> Lecciones => Set<Leccion>();
    public DbSet<Inscripcion> Inscripciones => Set<Inscripcion>();
    public DbSet<Progreso> Progresos => Set<Progreso>();
    public DbSet<Pago> Pagos => Set<Pago>();
    public DbSet<Ajustes> Ajustes => Set<Ajustes>();
    public DbSet<Registro> Registros => Set<Registro>();
    public DbSet<Sitio> Sitios => Set<Sitio>();
    public DbSet<VentajaSitio> VentajasSitio => Set<VentajaSitio>();
    public DbSet<PreguntaSitio> PreguntasSitio => Set<PreguntaSitio>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Usuario>().HasIndex(u => u.Email).IsUnique();
        model.Entity<Curso>().HasIndex(c => new { c.Publicado, c.Id });
        model.Entity<Leccion>().HasIndex(l => new { l.CursoId, l.Orden });
        model.Entity<Inscripcion>().HasIndex(i => new { i.UsuarioId, i.CursoId }).IsUnique();
        model.Entity<Inscripcion>().HasIndex(i => i.Certificado).IsUnique().HasFilter("[Certificado] IS NOT NULL");
        model.Entity<Progreso>().HasIndex(p => new { p.InscripcionId, p.LeccionId }).IsUnique();
        model.Entity<Progreso>().HasOne<Leccion>().WithMany().HasForeignKey(p => p.LeccionId).OnDelete(DeleteBehavior.Restrict);
        model.Entity<Progreso>().Property(p => p.Actualizado).IsConcurrencyToken();
        model.Entity<Pago>().HasIndex(p => p.Referencia).IsUnique();
        model.Entity<Pago>().HasIndex(p => p.PagoId).IsUnique().HasFilter("[PagoId] IS NOT NULL");
        model.Entity<Pago>().HasIndex(p => new { p.UsuarioId, p.CursoId, p.Fecha });
        model.Entity<Pago>().Property(p => p.Actualizado).IsConcurrencyToken();
        model.Entity<Registro>().HasIndex(r => r.Fecha);
        model.Entity<Sitio>().HasMany(s => s.Ventajas).WithOne().HasForeignKey(v => v.SitioId).OnDelete(DeleteBehavior.Cascade);
        model.Entity<Sitio>().HasMany(s => s.Preguntas).WithOne().HasForeignKey(p => p.SitioId).OnDelete(DeleteBehavior.Cascade);
        model.Entity<VentajaSitio>().HasIndex(v => new { v.SitioId, v.Orden });
        model.Entity<PreguntaSitio>().HasIndex(p => new { p.SitioId, p.Orden });
    }
}
