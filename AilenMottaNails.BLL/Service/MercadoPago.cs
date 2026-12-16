using System.Data;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AilenMottaNails.DAL;
using AilenMottaNails.Models;
using Microsoft.EntityFrameworkCore;

namespace AilenMottaNails.BLL.Service;

public sealed class MercadoPago(AcademiaDb db, HttpClient http, string token, IAvisos? avisos = null)
{
    private const string Api = "https://api.mercadopago.com";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
    };

    private sealed record Preferencia(string Id, string InitPoint);
    private sealed record Cobro(long Id, string? ExternalReference, decimal TransactionAmount,
        string CurrencyId, string Status, string? StatusDetail, decimal TransactionAmountRefunded,
        DateTimeOffset DateLastUpdated, bool? LiveMode);

    public static bool IdValido([NotNullWhen(true)] string? id) =>
        long.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var numero)
        && numero > 0 && numero.ToString(CultureInfo.InvariantCulture) == id;

    public static bool FirmaValida(string id, string requestId, string firma, string secreto, DateTimeOffset ahora)
    {
        if (!IdValido(id) || string.IsNullOrWhiteSpace(secreto) || string.IsNullOrWhiteSpace(requestId)
            || requestId.Contains(';') || requestId.Contains(',')) return false;

        string? ts = null, v1 = null;
        foreach (var campo in firma.Split(',', StringSplitOptions.TrimEntries))
        {
            var partes = campo.Split('=', 2, StringSplitOptions.TrimEntries);
            if (partes.Length != 2) return false;
            switch (partes[0])
            {
                case "ts" when ts is null: ts = partes[1]; break;
                case "v1" when v1 is null: v1 = partes[1]; break;
                case "ts" or "v1": return false;
            }
        }

        // Mercado Pago documenta ejemplos con segundos y con milisegundos.
        if (ts?.Length is not (10 or 13) || !long.TryParse(ts, NumberStyles.None,
                CultureInfo.InvariantCulture, out var tiempo) || v1?.Length != 64
            || !v1.All(char.IsAsciiHexDigit)) return false;
        if (ts.Length == 10) tiempo *= 1000;
        if (Math.Abs(ahora.ToUnixTimeMilliseconds() - tiempo) > 300_000) return false;

        var mensaje = $"id:{id};request-id:{requestId};ts:{ts};";
        var mac = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secreto), Encoding.UTF8.GetBytes(mensaje));
        return CryptographicOperations.FixedTimeEquals(mac, Convert.FromHexString(v1));
    }

    public async Task<string> CrearPreferenciaAsync(Curso curso, int usuarioId, string sitio, CancellationToken ct)
    {
        var pago = new Pago { UsuarioId = usuarioId, CursoId = curso.Id, Importe = curso.Precio };
        db.Pagos.Add(pago);
        Registrar(pago);
        await db.SaveChangesAsync(ct);

        var regreso = $"{sitio}/mis-cursos";
        using var solicitud = new HttpRequestMessage(HttpMethod.Post, $"{Api}/checkout/preferences")
        {
            Content = JsonContent.Create(new
            {
                items = new[] { new { id = curso.Id.ToString(CultureInfo.InvariantCulture), title = curso.Titulo,
                    quantity = 1, currency_id = "ARS", unit_price = pago.Importe } },
                external_reference = pago.Referencia,
                back_urls = new { success = regreso, failure = regreso, pending = regreso },
                auto_return = "approved",
                notification_url = $"{sitio}/api/pagos/webhook?source_news=webhooks"
            })
        };
        solicitud.Headers.Add("X-Idempotency-Key", pago.Referencia);
        Preferencia preferencia;
        try
        {
            preferencia = await EnviarAsync<Preferencia>(solicitud, ct);
            if (string.IsNullOrWhiteSpace(preferencia.Id)
                || !Uri.TryCreate(preferencia.InitPoint, UriKind.Absolute, out var url)
                || url.Scheme != Uri.UriSchemeHttps || !url.IsDefaultPort || url.UserInfo != ""
                || url.Host is not ("www.mercadopago.com.ar" or "www.mercadopago.com"))
                throw new JsonException("Preferencia inválida.");
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or OperationCanceledException)
        {
            pago.Estado = "error_preferencia";
            Registrar(pago);
            await db.SaveChangesAsync(CancellationToken.None);
            throw;
        }

        pago.PreferenciaId = preferencia.Id;
        pago.Estado = "preferencia";
        Registrar(pago);
        await db.SaveChangesAsync(ct);
        return preferencia.InitPoint;
    }

    private async Task<T> EnviarAsync<T>(HttpRequestMessage solicitud, CancellationToken ct)
    {
        solicitud.Headers.Authorization = new("Bearer", token);
        using var respuesta = await http.SendAsync(solicitud, ct);
        respuesta.EnsureSuccessStatusCode();
        return await respuesta.Content.ReadFromJsonAsync<T>(Json, ct) ?? throw new JsonException();
    }

    public async Task<string?> SincronizarAsync(string id, int? usuarioId, CancellationToken ct)
    {
        if (!IdValido(id)) return null;
        using var solicitud = new HttpRequestMessage(HttpMethod.Get, $"{Api}/v1/payments/{id}");
        Cobro cobro;
        try
        {
            cobro = await EnviarAsync<Cobro>(solicitud, ct);
        }
        catch (HttpRequestException e) when (usuarioId.HasValue && e.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        var productivo = !token.StartsWith("TEST-", StringComparison.Ordinal);
        var estado = EstadoDelCobro(cobro);
        if (estado == null || cobro.LiveMode != productivo || cobro.Id.ToString(CultureInfo.InvariantCulture) != id
            || !Guid.TryParseExact(cobro.ExternalReference, "N", out _)
            || cobro.CurrencyId != "ARS" || cobro.TransactionAmount <= 0
            || cobro.DateLastUpdated == default || cobro.TransactionAmountRefunded < 0) return null;

        // La llamada de red queda fuera de la transacción. Webhook y retorno usan el mismo camino.
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var original = await db.Pagos.SingleOrDefaultAsync(p => p.Referencia == cobro.ExternalReference, ct);
        if (original == null || original.Referencia != cobro.ExternalReference || original.PreferenciaId == null
            || original.Importe != cobro.TransactionAmount || (usuarioId.HasValue && original.UsuarioId != usuarioId))
            return null;

        var pago = await BuscarIntentoAsync(original, id, ct);
        if (pago == null) return null;
        var fecha = cobro.DateLastUpdated.UtcDateTime;
        if (fecha < pago.FechaProveedor || (fecha == pago.FechaProveedor && Prioridad(estado) <= Prioridad(pago.Estado))
            || (Prioridad(pago.Estado) == 3 && Prioridad(estado) < 3)) return pago.Estado;

        pago.PagoId = id;
        pago.FechaProveedor = fecha;
        pago.Actualizado = DateTime.UtcNow;
        var cambio = pago.Estado != estado;
        if (cambio)
        {
            if (estado == "approved" || pago.Estado == "approved")
                await ActualizarInscripcionAsync(pago, estado == "approved", ct);
            pago.Estado = estado;
            Registrar(pago);
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        if (cambio && avisos != null)
            await avisos.CompraAsync(pago.UsuarioId, pago.CursoId, estado, pago.Importe, ct);
        return pago.Estado;
    }

    // Una preferencia admite reintentos con distintos IDs (por ejemplo, otra tarjeta).
    // El primer cobro usa la fila original. Los demás mantienen su propio historial.
    private async Task<Pago?> BuscarIntentoAsync(Pago original, string id, CancellationToken ct)
    {
        if (original.PagoId == id) return original;
        var intento = await db.Pagos.SingleOrDefaultAsync(p => p.PagoId == id, ct);
        var referencia = $"{original.Referencia}-{id}";
        if (intento != null) return intento.Referencia == referencia ? intento : null;
        if (original.PagoId == null) return original;

        return db.Pagos.Add(new Pago
        {
            Referencia = referencia, PreferenciaId = original.PreferenciaId,
            UsuarioId = original.UsuarioId, CursoId = original.CursoId, Importe = original.Importe
        }).Entity;
    }

    private static string? EstadoDelCobro(Cobro cobro) => cobro.Status switch
    {
        "approved" when cobro.TransactionAmountRefunded >= cobro.TransactionAmount
            || cobro.StatusDetail is "refunded" or "bpp_refunded" => "refunded",
        "approved" when cobro.TransactionAmountRefunded > 0
            || cobro.StatusDetail is "partially_refunded" or "partially_bpp_refunded"
                or "partially_bpp_covered" => "partially_refunded",
        "pending" or "in_process" or "authorized" or "in_mediation" or "approved"
            or "rejected" or "cancelled" or "refunded" or "charged_back" => cobro.Status,
        _ => null
    };

    // Desempate ante marcas de tiempo idénticas: una devolución siempre gana.
    private static int Prioridad(string estado) => estado switch
    {
        "refunded" or "partially_refunded" or "charged_back" => 3,
        "cancelled" or "rejected" or "in_mediation" => 2,
        "approved" => 1,
        _ => 0
    };

    private async Task ActualizarInscripcionAsync(Pago pago, bool activar, CancellationToken ct)
    {
        if (!activar && await db.Pagos.AnyAsync(p => p.UsuarioId == pago.UsuarioId
            && p.CursoId == pago.CursoId && p.Id != pago.Id && p.Estado == "approved", ct)) return;

        var inscripcion = await db.Inscripciones.SingleOrDefaultAsync(i => i.UsuarioId == pago.UsuarioId
            && i.CursoId == pago.CursoId, ct);
        if (inscripcion != null) inscripcion.Activa = activar;
        else if (activar) db.Inscripciones.Add(new Inscripcion { UsuarioId = pago.UsuarioId, CursoId = pago.CursoId });
    }

    private void Registrar(Pago pago)
    {
        pago.Actualizado = DateTime.UtcNow;
        db.Registros.Add(new Registro
        {
            UsuarioId = pago.UsuarioId,
            Evento = $"pago.{pago.Estado}",
            Detalle = $"Curso {pago.CursoId} · ARS {pago.Importe} · Ref. {pago.Referencia} · MP {pago.PagoId ?? "—"}"
        });
    }
}
