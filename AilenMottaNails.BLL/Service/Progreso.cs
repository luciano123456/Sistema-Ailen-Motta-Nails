using AilenMottaNails.Models;

namespace AilenMottaNails.BLL.Service;

public sealed class AvanceCurso(Inscripcion inscripcion)
{
    public Inscripcion Inscripcion { get; } = inscripcion;
    public Leccion[] Lecciones { get; } = inscripcion.Curso.Lecciones
        .OrderBy(l => l.Orden).ThenBy(l => l.Id).ToArray();
    private readonly Dictionary<int, Progreso> estados = inscripcion.Progresos.ToDictionary(p => p.LeccionId);

    public Progreso? Estado(Leccion leccion) => estados.GetValueOrDefault(leccion.Id);
    public int Completas => Lecciones.TakeWhile(l => Estado(l)?.Completa == true && Lista(l)).Count();
    public Leccion? Siguiente => Lecciones.ElementAtOrDefault(Completas);
    public bool CertificadoDisponible => Inscripcion.Activa && Lecciones.Length > 0 && Siguiente is null
        && Inscripcion.Completado.HasValue && !string.IsNullOrWhiteSpace(Inscripcion.Certificado);

    public bool Habilitada(Leccion leccion) =>
        Inscripcion.Activa && Lecciones.Take(Completas + 1).Contains(leccion);

    public static int MinimoVideo(Leccion leccion) => leccion.Duracion - leccion.Duracion / 10;

    public bool Lista(Leccion leccion)
    {
        var estado = Estado(leccion);
        return (string.IsNullOrWhiteSpace(leccion.Pdf) || estado?.Abierto == true)
            && (string.IsNullOrWhiteSpace(leccion.Video)
                || (leccion.Duracion > 0 && estado?.Segundos >= MinimoVideo(leccion)));
    }

    private Progreso ObtenerOCrear(Leccion leccion, DateTime ahora)
    {
        if (estados.TryGetValue(leccion.Id, out var estado)) return estado;
        estado = new Progreso { InscripcionId = Inscripcion.Id, LeccionId = leccion.Id, Actualizado = ahora };
        Inscripcion.Progresos.Add(estado);
        estados.Add(leccion.Id, estado);
        return estado;
    }

    public void RegistrarVideo(Leccion leccion, int posicion, bool inicio, DateTime ahora)
    {
        var estado = ObtenerOCrear(leccion, ahora);
        if (estado.Completa) return;
        var transcurrido = ahora - estado.Actualizado;
        if (inicio || transcurrido.TotalSeconds > 20)
        {
            estado.Actualizado = ahora;
            return;
        }

        // Un latido cada 5 s. No acumular crédito por pausas, saltos ni períodos sin conexión.
        var limite = Math.Clamp(transcurrido.Ticks / TimeSpan.TicksPerSecond, 0L, 10L);
        var avance = Math.Min(Math.Min(posicion, leccion.Duracion) - (long)estado.Segundos, limite);
        if (avance <= 0) return;
        estado.Segundos += (int)avance;
        estado.Actualizado = ahora.AddTicks(-(transcurrido.Ticks % TimeSpan.TicksPerSecond));
    }

    public void AbrirPdf(Leccion leccion, DateTime ahora)
    {
        var estado = ObtenerOCrear(leccion, ahora);
        if (estado.Abierto) return;
        estado.Abierto = true;
        estado.Actualizado = ahora;
    }

    public bool Completar(Leccion leccion, DateTime ahora)
    {
        if (!Habilitada(leccion) || !Lista(leccion)) return false;
        var estado = ObtenerOCrear(leccion, ahora);
        if (estado.Completa) return true;
        estado.Completa = true;
        estado.Actualizado = ahora;
        if (Siguiente is null)
        {
            Inscripcion.Completado = ahora;
            Inscripcion.Certificado = $"AM-{Guid.NewGuid():N}".ToUpperInvariant();
        }
        return true;
    }
}
