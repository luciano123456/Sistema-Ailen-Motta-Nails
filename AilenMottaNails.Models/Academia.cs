using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace AilenMottaNails.Models;

public class Usuario
{
    public int Id { get; set; }
    [MaxLength(100)] public string Nombre { get; set; } = "";
    [MaxLength(254)] public string Email { get; set; } = "";
    [JsonIgnore] public string ClaveHash { get; set; } = "";
    [MaxLength(20)] public string Rol { get; set; } = "Alumna";
    public bool Confirmado { get; set; } = true;
    [JsonIgnore, MaxLength(120)] public string? Codigo { get; set; }
    [JsonIgnore] public DateTime? CodigoVence { get; set; }
    [JsonIgnore, MaxLength(20)] public string? CodigoUso { get; set; }
    [JsonIgnore] public Guid Sesion { get; set; } = Guid.NewGuid();
    public DateTime Alta { get; set; } = DateTime.UtcNow;

    public static bool EsAdministrador(string? rol) => rol is "Administrador" or "Admin";
}

public class Curso
{
    public int Id { get; set; }
    [MaxLength(120)] public string Titulo { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public string Nivel { get; set; } = "Inicial";
    public string Imagen { get; set; } = "/rusa.webp";
    public int Precio { get; set; }
    public bool Publicado { get; set; }
    public bool Muestra { get; set; }
    [ConcurrencyCheck] public Guid Version { get; set; } = Guid.NewGuid();
    public List<Leccion> Lecciones { get; set; } = [];
}

public class Leccion
{
    public int Id { get; set; }
    public int CursoId { get; set; }
    public int Orden { get; set; }
    public string Titulo { get; set; } = "";
    public string Texto { get; set; } = "";
    public string? Video { get; set; }
    public int Duracion { get; set; }
    public string? Pdf { get; set; }
}

public class Inscripcion
{
    public int Id { get; set; }
    public int UsuarioId { get; set; }
    public Usuario Usuario { get; set; } = null!;
    public int CursoId { get; set; }
    public Curso Curso { get; set; } = null!;
    public bool Activa { get; set; } = true;
    public DateTime Fecha { get; set; } = DateTime.UtcNow;
    public DateTime? Completado { get; set; }
    [MaxLength(100)] public string? Certificado { get; set; }
    public List<Progreso> Progresos { get; set; } = [];
}

public class Progreso
{
    public int Id { get; set; }
    public int InscripcionId { get; set; }
    public int LeccionId { get; set; }
    public int Segundos { get; set; }
    public DateTime Actualizado { get; set; } = DateTime.UtcNow;
    public bool Completa { get; set; }
    public bool Abierto { get; set; }
}

public class Pago
{
    public int Id { get; set; }
    public int UsuarioId { get; set; }
    public Usuario Usuario { get; set; } = null!;
    public int CursoId { get; set; }
    public Curso Curso { get; set; } = null!;
    [MaxLength(64)] public string Referencia { get; set; } = Guid.NewGuid().ToString("N");
    public int Importe { get; set; }
    [MaxLength(80)] public string? PagoId { get; set; }
    public string? PreferenciaId { get; set; }
    public string Estado { get; set; } = "creado";
    public DateTime Fecha { get; set; } = DateTime.UtcNow;
    public DateTime Actualizado { get; set; } = DateTime.UtcNow;
    public DateTime? FechaProveedor { get; set; }
}

public class Registro
{
    public int Id { get; set; }
    public int? UsuarioId { get; set; }
    public string Evento { get; set; } = "";
    public string Detalle { get; set; } = "";
    public DateTime Fecha { get; set; } = DateTime.UtcNow;
}

public class Ajustes
{
    public int Id { get; set; }
    public string Url { get; set; } = "";
    public string? Firma { get; set; }
    public string Instructor { get; set; } = "Ailen Motta";
    [JsonIgnore] public byte[] Llave { get; set; } = System.Security.Cryptography.RandomNumberGenerator.GetBytes(64);
    [ConcurrencyCheck] public bool Activado { get; set; }
}
