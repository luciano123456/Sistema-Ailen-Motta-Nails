using System.ComponentModel.DataAnnotations;

namespace AilenMottaNails.Models;

public class SitioDocumento
{
    [Required, MaxLength(80)] public string Marca { get; set; } = "";
    [Required, MaxLength(20)] public string MarcaDetalle { get; set; } = "";
    [Required, MaxLength(80)] public string Nombre { get; set; } = "";
    [Required, MaxLength(40)] public string NavInicio { get; set; } = "";
    [Required, MaxLength(40)] public string NavCursos { get; set; } = "";
    [Required, MaxLength(40)] public string NavSobre { get; set; } = "";
    [Required, MaxLength(48)] public string NavPreguntas { get; set; } = "";
    [Required, MaxLength(40)] public string NavIngresar { get; set; } = "";
    [Required, MaxLength(40)] public string NavCuenta { get; set; } = "";
    [Required, MaxLength(40)] public string NavAula { get; set; } = "";
    [Required, MaxLength(40)] public string NavPanel { get; set; } = "";
    [Required, MaxLength(40)] public string NavSalir { get; set; } = "";
    public bool PortadaVisible { get; set; } = true;
    [Required, MaxLength(80)] public string PortadaAntetitulo { get; set; } = "";
    [Required, MaxLength(180)] public string PortadaTitulo { get; set; } = "";
    [Required, MaxLength(500)] public string PortadaTexto { get; set; } = "";
    [Required, MaxLength(60)] public string PortadaBoton { get; set; } = "";
    [Required, MaxLength(60)] public string PortadaSecundario { get; set; } = "";
    [Required, MaxLength(2000)] public string PortadaImagen { get; set; } = "";
    [Required, MaxLength(180)] public string PortadaAlt { get; set; } = "";
    [Required, MaxLength(80)] public string Sello { get; set; } = "";
    [Required, MaxLength(8)] public string SelloCentro { get; set; } = "";
    [Required, MaxLength(2000)] public string Video { get; set; } = "";
    [Required, MaxLength(160)] public string VideoEtiqueta { get; set; } = "";
    public bool VentajasVisible { get; set; } = true;
    public List<VentajaDocumento> Ventajas { get; set; } = [];
    public bool CursosVisible { get; set; } = true;
    [Range(1, 3)] public int OrdenCursos { get; set; } = 1;
    [Required, MaxLength(120)] public string CursosTitulo { get; set; } = "";
    [Required, MaxLength(200)] public string CursosVacio { get; set; } = "";
    [Required, MaxLength(40)] public string FiltroTodos { get; set; } = "";
    [Required, MaxLength(40)] public string FiltroGratis { get; set; } = "";
    [Required, MaxLength(40)] public string VerCurso { get; set; } = "";
    [Required, MaxLength(40)] public string IrAlAula { get; set; } = "";
    [Required, MaxLength(40)] public string Proximamente { get; set; } = "";
    public bool SobreVisible { get; set; } = true;
    [Range(1, 3)] public int OrdenSobre { get; set; } = 2;
    [Required, MaxLength(80)] public string SobreAntetitulo { get; set; } = "";
    [Required, MaxLength(120)] public string SobreTitulo { get; set; } = "";
    [Required, MaxLength(800)] public string SobreUno { get; set; } = "";
    [Required, MaxLength(800)] public string SobreDos { get; set; } = "";
    [Required, MaxLength(80)] public string SobreFirma { get; set; } = "";
    [Required, MaxLength(2000)] public string SobreImagen { get; set; } = "";
    [Required, MaxLength(180)] public string SobreAlt { get; set; } = "";
    public bool FaqVisible { get; set; } = true;
    [Range(1, 3)] public int OrdenFaq { get; set; } = 3;
    [Required, MaxLength(120)] public string FaqTitulo { get; set; } = "";
    public List<PreguntaDocumento> Preguntas { get; set; } = [];
    [Required, MaxLength(40)] public string PieCursos { get; set; } = "";
    [Required, MaxLength(40)] public string PieAula { get; set; } = "";
    [Required, MaxLength(40)] public string PieAdmin { get; set; } = "";
    [MaxLength(200)] public string PieContacto { get; set; } = "";
    [Required, MaxLength(320)] public string Meta { get; set; } = "";
    [Required, MaxLength(300)] public string AvisoDatos { get; set; } = "";
    [Required, MaxLength(60)] public string VolverCursos { get; set; } = "";
    [Required, MaxLength(40)] public string NivelPrefijo { get; set; } = "";
    [Required, MaxLength(120)] public string CertificadoLinea { get; set; } = "";
    [Required, MaxLength(60)] public string Continuar { get; set; } = "";
    [Required, MaxLength(240)] public string MuestraAviso { get; set; } = "";
    [Required, MaxLength(60)] public string VerOtros { get; set; } = "";
    [Required, MaxLength(60)] public string EmpezarGratis { get; set; } = "";
    [Required, MaxLength(80)] public string Comprar { get; set; } = "";
    [Required, MaxLength(200)] public string AvisoCuenta { get; set; } = "";
    [Required, MaxLength(80)] public string Programa { get; set; } = "";
    [Required, MaxLength(120)] public string AulaVacioTitulo { get; set; } = "";
    [Required, MaxLength(400)] public string AulaVacioTexto { get; set; } = "";
    [Required, MaxLength(60)] public string AulaVacioBoton { get; set; } = "";
}

public class VentajaDocumento
{
    [Required, MaxLength(40)] public string Icono { get; set; } = "";
    [Required, MaxLength(80)] public string Titulo { get; set; } = "";
    [Required, MaxLength(120)] public string Texto { get; set; } = "";
    public bool Visible { get; set; } = true;
}

public class PreguntaDocumento
{
    [Required, MaxLength(220)] public string Pregunta { get; set; } = "";
    [Required, MaxLength(1500)] public string Respuesta { get; set; } = "";
    public bool Visible { get; set; } = true;
}
