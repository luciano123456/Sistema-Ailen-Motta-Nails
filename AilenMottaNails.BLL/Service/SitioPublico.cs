using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using AilenMottaNails.DAL;
using AilenMottaNails.Models;
using Microsoft.EntityFrameworkCore;

namespace AilenMottaNails.BLL.Service;

public static partial class TextoSitio
{
    public static string Html(string? texto)
    {
        var seguro = WebUtility.HtmlEncode(texto ?? "").Replace("\r\n", "\n").Replace("\r", "\n");
        return Cursiva().Replace(seguro.Replace("\n", "<br>"), "<em>$1</em>");
    }

    [GeneratedRegex(@"\*([^*\n]{1,120})\*")]
    private static partial Regex Cursiva();
}

public class SitioLectura(AcademiaDb db)
{
    SitioDocumento? cache;

    public async Task<SitioDocumento> Actual()
    {
        if (cache != null) return cache;
        var sitio = await db.Sitios.AsNoTracking().Include(s => s.Ventajas).Include(s => s.Preguntas).FirstOrDefaultAsync();
        return cache = SitioPublico.Leer(sitio);
    }
}

public static class SitioPublico
{
    public static readonly (string Id, string Nombre)[] Iconos =
    [
        ("monitor-play", "Pantalla"), ("clock-3", "Reloj"), ("award", "Certificado"), ("shield-check", "Escudo"),
        ("book-open", "Libro"), ("laptop", "Computadora"), ("sparkles", "Brillo"), ("star", "Estrella"),
        ("heart", "Corazón"), ("medal", "Medalla"), ("graduation-cap", "Egreso"), ("badge-check", "Insignia"),
        ("infinity", "Siempre"), ("users", "Personas"), ("video", "Video"), ("lock", "Candado")
    ];

    public static readonly string[] Imagenes = ["/manicura.webp", "/french.webp", "/rusa.webp", "/gel.webp", "/color.webp"];

    public static SitioDocumento Defecto() => new()
    {
        Marca = "Ailen Motta", MarcaDetalle = "NAILS", Nombre = "Ailen Motta Nails",
        NavInicio = "Inicio", NavCursos = "Cursos", NavSobre = "Sobre mí", NavPreguntas = "Preguntas frecuentes",
        NavIngresar = "Ingresar", NavCuenta = "Crear cuenta", NavAula = "Mis cursos", NavPanel = "Panel", NavSalir = "Cerrar sesión",
        PortadaVisible = true,
        PortadaAntetitulo = "Academia online de uñas",
        PortadaTitulo = "Dominá el arte de la\n*manicura rusa*",
        PortadaTexto = "Aprendé paso a paso con Ailen Motta. Cursos online para perfeccionar tu técnica y crecer como profesional.",
        PortadaBoton = "Explorar cursos", PortadaSecundario = "Ver presentación",
        PortadaImagen = "/manicura.webp", PortadaAlt = "Manicura rusa con acabado rosa traslúcido y forma almendrada",
        Sello = "AILEN MOTTA ✦ NAILS ACADEMY ✦ ", SelloCentro = "AM",
        Video = "/intro.mp4", VideoEtiqueta = "Introducción sin audio a la manicura rusa",
        VentajasVisible = true,
        Ventajas =
        [
            new() { Icono = "monitor-play", Titulo = "100% online", Texto = "Desde cualquier dispositivo" },
            new() { Icono = "clock-3", Titulo = "A tu ritmo", Texto = "Acceso las 24 horas" },
            new() { Icono = "award", Titulo = "Certificado digital", Texto = "Al finalizar cada curso" },
            new() { Icono = "shield-check", Titulo = "Pago seguro", Texto = "Con Mercado Pago" }
        ],
        CursosVisible = true, OrdenCursos = 1,
        CursosTitulo = "Nuestros *cursos*",
        CursosVacio = "Todavía no hay cursos en esta categoría.",
        FiltroTodos = "Todos", FiltroGratis = "Gratis", VerCurso = "Ver curso", IrAlAula = "Ir al aula", Proximamente = "Próximamente",
        SobreVisible = true, OrdenSobre = 2,
        SobreAntetitulo = "Sobre mí", SobreTitulo = "Soy *Ailen Motta*",
        SobreUno = "Me especializo en manicura rusa. Cuando miro un set de uñas me fijo en las pequeñas cosas: la curva del color, el perfil y cómo se refleja la luz.",
        SobreDos = "En mi academia te enseño a entrenar esa mirada. Empezá por una clase de introducción y volvé a cada detalle tantas veces como necesites.",
        SobreFirma = "Ailen Motta", SobreImagen = "/french.webp", SobreAlt = "Detalle de una francesita con terminación fina",
        FaqVisible = true, OrdenFaq = 3, FaqTitulo = "Preguntas *frecuentes*",
        Preguntas =
        [
            new() { Pregunta = "¿Qué es la manicura rusa?", Respuesta = "Es una técnica profesional en seco que usa torno y fresas para preparar la uña con precisión. Para trabajar sobre personas, complementá la teoría con práctica supervisada." },
            new() { Pregunta = "¿Necesito experiencia previa?", Respuesta = "Para los cursos de nivel inicial no necesitás experiencia. Revisá el temario de cada curso para elegir el que mejor se adapte a vos." },
            new() { Pregunta = "¿Cómo me inscribo y cómo pago?", Respuesta = "Creá tu cuenta y elegí un curso. Si es gratuito, ingresás al instante. En los cursos pagos habilitados, abonás en pesos argentinos por Mercado Pago. El acceso se activa cuando el pago queda aprobado." },
            new() { Pregunta = "¿Dónde encuentro mis clases?", Respuesta = "Ingresá con tu correo desde el celular o la compu y abrí Mis cursos. Guardamos tu avance para que puedas retomar donde dejaste." },
            new() { Pregunta = "¿Cómo obtengo el certificado?", Respuesta = "Completá todas las clases y los requisitos del aula. Al finalizar podés imprimir tu certificado de participación o guardarlo como PDF. No equivale a una matrícula profesional." }
        ],
        PieCursos = "Cursos", PieAula = "Mi aula", PieAdmin = "Administración", PieContacto = "",
        Meta = "Estudiá manicura rusa con Ailen Motta. Cursos online de uñas, técnica en seco, esmaltado y nivelación con certificado digital.",
        AvisoDatos = "Usamos tus datos para darte acceso, registrar tu progreso y emitir tu certificado.",
        VolverCursos = "Todos los cursos", NivelPrefijo = "Nivel",
        CertificadoLinea = "Certificado de finalización · Online", Continuar = "Continuar curso",
        MuestraAviso = "Próximamente · Temario y precio de muestra. Inscripciones cerradas.",
        VerOtros = "Ver otros cursos", EmpezarGratis = "Empezar gratis", Comprar = "Comprar con Mercado Pago",
        AvisoCuenta = "Necesitás una cuenta para guardar tu avance.", Programa = "Programa *del curso*",
        AulaVacioTitulo = "Todavía no tenés cursos activos",
        AulaVacioTexto = "Acá vas a encontrar tus clases y certificados. Si hiciste una compra, el curso se habilita cuando se aprueba el pago.",
        AulaVacioBoton = "Ver cursos"
    };

    public static async Task Asegurar(AcademiaDb db)
    {
        if (await db.Sitios.AnyAsync()) return;
        var sitio = new Sitio();
        Aplicar(sitio, Defecto());
        db.Sitios.Add(sitio);
        await db.SaveChangesAsync();
    }

    public static SitioDocumento Leer(Sitio? sitio)
    {
        var defecto = Defecto();
        if (sitio == null) return defecto;
        var doc = new SitioDocumento();
        CopiarEscalares(sitio, doc);
        foreach (var prop in Textos(doc))
        {
            if (prop.Name == nameof(SitioDocumento.PieContacto)) continue;
            if (string.IsNullOrWhiteSpace((string?)prop.GetValue(doc)))
                prop.SetValue(doc, prop.GetValue(defecto));
        }
        doc.Ventajas = sitio.Ventajas.Count == 0 ? defecto.Ventajas : sitio.Ventajas.OrderBy(v => v.Orden)
            .Select(v => new VentajaDocumento { Icono = v.Icono, Titulo = v.Titulo, Texto = v.Texto, Visible = v.Visible }).ToList();
        doc.Preguntas = sitio.Preguntas.Count == 0 ? defecto.Preguntas : sitio.Preguntas.OrderBy(p => p.Orden)
            .Select(p => new PreguntaDocumento { Pregunta = p.Pregunta, Respuesta = p.Respuesta, Visible = p.Visible }).ToList();
        if (doc.OrdenCursos is < 1 or > 3) doc.OrdenCursos = defecto.OrdenCursos;
        if (doc.OrdenSobre is < 1 or > 3) doc.OrdenSobre = defecto.OrdenSobre;
        if (doc.OrdenFaq is < 1 or > 3) doc.OrdenFaq = defecto.OrdenFaq;
        return doc;
    }

    public static void Normalizar(SitioDocumento datos)
    {
        datos.Ventajas ??= [];
        datos.Preguntas ??= [];
        CopiarEscalares(datos, datos);
        foreach (var v in datos.Ventajas)
        {
            v.Icono = (v.Icono ?? "").Trim();
            v.Titulo = (v.Titulo ?? "").Trim();
            v.Texto = (v.Texto ?? "").Trim();
        }
        foreach (var p in datos.Preguntas)
        {
            p.Pregunta = Limpiar(p.Pregunta);
            p.Respuesta = Limpiar(p.Respuesta);
        }
    }

    public static string? Validar(SitioDocumento datos)
    {
        if (datos.Ventajas.Count > 8) return "Podés mostrar hasta 8 ventajas.";
        if (datos.Preguntas.Count > 30) return "Podés cargar hasta 30 preguntas.";
        var orden = new[] { datos.OrdenCursos, datos.OrdenSobre, datos.OrdenFaq };
        if (orden.Distinct().Count() != 3 || orden.Any(n => n is < 1 or > 3))
            return "Ordená Cursos, Sobre mí y Preguntas con 1, 2 y 3, sin repetir.";
        if (!Imagen(datos.PortadaImagen) || !Imagen(datos.SobreImagen))
            return "Usá una foto del sitio o una dirección HTTPS.";
        if (datos.Video != "/intro.mp4" && !Https(datos.Video))
            return "El video tiene que ser /intro.mp4 o un enlace HTTPS.";
        if (Textos(datos).Any(p => !Legible((string?)p.GetValue(datos))))
            return "El texto tiene caracteres que no se pueden mostrar.";
        if (datos.Ventajas.Any(v => !Iconos.Any(i => i.Id == v.Icono)))
            return "Elegí un ícono de la lista.";
        if (datos.Ventajas.Any(v => string.IsNullOrWhiteSpace(v.Titulo) || string.IsNullOrWhiteSpace(v.Texto) || v.Titulo.Length > 80 || v.Texto.Length > 120))
            return "Completá el título y el texto de cada ventaja.";
        if (datos.Preguntas.Any(p => string.IsNullOrWhiteSpace(p.Pregunta) || string.IsNullOrWhiteSpace(p.Respuesta) || p.Pregunta.Length > 220 || p.Respuesta.Length > 1500 || !Legible(p.Pregunta) || !Legible(p.Respuesta)))
            return "Completá cada pregunta y su respuesta.";
        return null;
    }

    public static void Aplicar(Sitio sitio, SitioDocumento datos)
    {
        CopiarEscalares(datos, sitio);
        sitio.Actualizado = DateTime.UtcNow;
        sitio.Ventajas.Clear();
        var orden = 1;
        foreach (var v in datos.Ventajas)
            sitio.Ventajas.Add(new VentajaSitio { Orden = orden++, Icono = v.Icono.Trim(), Titulo = v.Titulo.Trim(), Texto = v.Texto.Trim(), Visible = v.Visible });
        sitio.Preguntas.Clear();
        orden = 1;
        foreach (var p in datos.Preguntas)
            sitio.Preguntas.Add(new PreguntaSitio { Orden = orden++, Pregunta = p.Pregunta.Trim(), Respuesta = p.Respuesta.Trim(), Visible = p.Visible });
    }

    public static bool Https(string? url) => Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps && uri.UserInfo == "" && uri.IsWellFormedOriginalString();

    public static bool Imagen(string? url) => Imagenes.Contains(url) || Https(url);

    static string Limpiar(string? texto) => (texto ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Trim();

    static bool Legible(string? texto) => texto == null || texto.All(c => !char.IsControl(c) || c is '\n' or '\t');

    static IEnumerable<PropertyInfo> Textos(object objeto) => objeto.GetType().GetProperties()
        .Where(p => p.PropertyType == typeof(string) && p.CanWrite);

    static void CopiarEscalares(object origen, object destino)
    {
        foreach (var prop in destino.GetType().GetProperties())
        {
            if (!prop.CanWrite || prop.PropertyType != typeof(string) && prop.PropertyType != typeof(bool) && prop.PropertyType != typeof(int))
                continue;
            var otra = origen.GetType().GetProperty(prop.Name);
            if (otra == null || otra.PropertyType != prop.PropertyType) continue;
            var valor = otra.GetValue(origen);
            if (prop.PropertyType != typeof(string)) { prop.SetValue(destino, valor); continue; }
            var crudo = ((string?)valor ?? "").Replace("\r\n", "\n").Replace('\r', '\n');
            prop.SetValue(destino, prop.Name == nameof(SitioDocumento.Sello)
                ? (string.IsNullOrWhiteSpace(crudo) ? "" : crudo.TrimStart())
                : crudo.Trim());
        }
    }
}
