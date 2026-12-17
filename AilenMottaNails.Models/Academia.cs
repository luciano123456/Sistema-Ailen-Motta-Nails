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

public class Sitio
{
    public int Id { get; set; }
    public DateTime Actualizado { get; set; } = DateTime.UtcNow;
    [MaxLength(80)] public string Marca { get; set; } = "";
    [MaxLength(20)] public string MarcaDetalle { get; set; } = "";
    [MaxLength(80)] public string Nombre { get; set; } = "";
    [MaxLength(40)] public string NavInicio { get; set; } = "";
    [MaxLength(40)] public string NavCursos { get; set; } = "";
    [MaxLength(40)] public string NavSobre { get; set; } = "";
    [MaxLength(48)] public string NavPreguntas { get; set; } = "";
    [MaxLength(40)] public string NavIngresar { get; set; } = "";
    [MaxLength(40)] public string NavCuenta { get; set; } = "";
    [MaxLength(40)] public string NavAula { get; set; } = "";
    [MaxLength(40)] public string NavPanel { get; set; } = "";
    [MaxLength(40)] public string NavSalir { get; set; } = "";
    public bool PortadaVisible { get; set; } = true;
    [MaxLength(80)] public string PortadaAntetitulo { get; set; } = "";
    [MaxLength(180)] public string PortadaTitulo { get; set; } = "";
    [MaxLength(500)] public string PortadaTexto { get; set; } = "";
    [MaxLength(60)] public string PortadaBoton { get; set; } = "";
    [MaxLength(60)] public string PortadaSecundario { get; set; } = "";
    [MaxLength(2000)] public string PortadaImagen { get; set; } = "";
    [MaxLength(180)] public string PortadaAlt { get; set; } = "";
    [MaxLength(80)] public string Sello { get; set; } = "";
    [MaxLength(8)] public string SelloCentro { get; set; } = "";
    [MaxLength(2000)] public string Video { get; set; } = "";
    [MaxLength(160)] public string VideoEtiqueta { get; set; } = "";
    public bool VentajasVisible { get; set; } = true;
    public bool CursosVisible { get; set; } = true;
    public int OrdenCursos { get; set; } = 1;
    [MaxLength(120)] public string CursosTitulo { get; set; } = "";
    [MaxLength(200)] public string CursosVacio { get; set; } = "";
    [MaxLength(40)] public string FiltroTodos { get; set; } = "";
    [MaxLength(40)] public string FiltroGratis { get; set; } = "";
    [MaxLength(40)] public string VerCurso { get; set; } = "";
    [MaxLength(40)] public string IrAlAula { get; set; } = "";
    [MaxLength(40)] public string Proximamente { get; set; } = "";
    public bool SobreVisible { get; set; } = true;
    public int OrdenSobre { get; set; } = 2;
    [MaxLength(80)] public string SobreAntetitulo { get; set; } = "";
    [MaxLength(120)] public string SobreTitulo { get; set; } = "";
    [MaxLength(800)] public string SobreUno { get; set; } = "";
    [MaxLength(800)] public string SobreDos { get; set; } = "";
    [MaxLength(80)] public string SobreFirma { get; set; } = "";
    [MaxLength(2000)] public string SobreImagen { get; set; } = "";
    [MaxLength(180)] public string SobreAlt { get; set; } = "";
    public bool FaqVisible { get; set; } = true;
    public int OrdenFaq { get; set; } = 3;
    [MaxLength(120)] public string FaqTitulo { get; set; } = "";
    [MaxLength(40)] public string PieCursos { get; set; } = "";
    [MaxLength(40)] public string PieAula { get; set; } = "";
    [MaxLength(40)] public string PieAdmin { get; set; } = "";
    [MaxLength(200)] public string PieContacto { get; set; } = "";
    [MaxLength(320)] public string Meta { get; set; } = "";
    [MaxLength(300)] public string AvisoDatos { get; set; } = "";
    [MaxLength(60)] public string VolverCursos { get; set; } = "";
    [MaxLength(40)] public string NivelPrefijo { get; set; } = "";
    [MaxLength(120)] public string CertificadoLinea { get; set; } = "";
    [MaxLength(60)] public string Continuar { get; set; } = "";
    [MaxLength(240)] public string MuestraAviso { get; set; } = "";
    [MaxLength(60)] public string VerOtros { get; set; } = "";
    [MaxLength(60)] public string EmpezarGratis { get; set; } = "";
    [MaxLength(80)] public string Comprar { get; set; } = "";
    [MaxLength(200)] public string AvisoCuenta { get; set; } = "";
    [MaxLength(80)] public string Programa { get; set; } = "";
    [MaxLength(120)] public string AulaVacioTitulo { get; set; } = "";
    [MaxLength(400)] public string AulaVacioTexto { get; set; } = "";
    [MaxLength(60)] public string AulaVacioBoton { get; set; } = "";
    public List<VentajaSitio> Ventajas { get; set; } = [];
    public List<PreguntaSitio> Preguntas { get; set; } = [];
}

public class VentajaSitio
{
    public int Id { get; set; }
    public int SitioId { get; set; }
    public int Orden { get; set; }
    public bool Visible { get; set; } = true;
    [MaxLength(40)] public string Icono { get; set; } = "";
    [MaxLength(80)] public string Titulo { get; set; } = "";
    [MaxLength(120)] public string Texto { get; set; } = "";
}

public class PreguntaSitio
{
    public int Id { get; set; }
    public int SitioId { get; set; }
    public int Orden { get; set; }
    public bool Visible { get; set; } = true;
    [MaxLength(220)] public string Pregunta { get; set; } = "";
    [MaxLength(1500)] public string Respuesta { get; set; } = "";
}
