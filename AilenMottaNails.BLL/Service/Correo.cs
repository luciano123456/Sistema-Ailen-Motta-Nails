using System.Globalization;
using System.Net;
using AilenMottaNails.DAL;
using AilenMottaNails.Models;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace AilenMottaNails.BLL.Service;

public sealed class CorreoOpciones
{
    public const string Seccion = "Correo";
    public bool Habilitado { get; set; } = true;
    public string Host { get; set; } = "smtp.gmail.com";
    public int Puerto { get; set; } = 587;
    public string Usuario { get; set; } = "";
    public string Clave { get; set; } = "";
    public string Remitente { get; set; } = "";
    public string NombreRemitente { get; set; } = "Ailen Motta Nails";
    public string UrlPublica { get; set; } = "";

    public bool Listo => Habilitado && Puerto is > 0 and <= 65535
        && !string.IsNullOrWhiteSpace(Host)
        && !string.IsNullOrWhiteSpace(Usuario)
        && !string.IsNullOrWhiteSpace(Clave);
}

public interface ICorreoSalida
{
    bool Listo { get; }
    string Buzon { get; }
    Task EnviarAsync(string destino, string asunto, string texto, CancellationToken ct = default);
}

public sealed class CorreoSalida(IOptions<CorreoOpciones> opciones, ILogger<CorreoSalida> log) : ICorreoSalida
{
    readonly CorreoOpciones correo = opciones.Value;

    public bool Listo => correo.Listo;

    public string Buzon =>
        correo.Remitente.Contains('@') ? correo.Remitente.Trim() :
        correo.Usuario.Contains('@') ? correo.Usuario.Trim() : "";

    public async Task EnviarAsync(string destino, string asunto, string texto, CancellationToken ct = default)
    {
        if (!Listo || !destino.Contains('@')) return;
        var mensaje = new MimeMessage();
        mensaje.From.Add(new MailboxAddress(
            string.IsNullOrWhiteSpace(correo.NombreRemitente) ? "Ailen Motta Nails" : correo.NombreRemitente.Trim(),
            Buzon.Length > 0 ? Buzon : correo.Usuario.Trim()));
        mensaje.To.Add(MailboxAddress.Parse(destino.Trim()));
        mensaje.Subject = asunto;
        var seguro = WebUtility.HtmlEncode(texto);
        mensaje.Body = new BodyBuilder
        {
            TextBody = texto,
            HtmlBody = $"""
                <div style="font-family:Georgia,serif;color:#38242a;max-width:560px">
                <p style="font-size:18px;line-height:1.5">{seguro}</p>
                <p style="color:#756569">Ailen Motta Nails</p>
                </div>
                """
        }.ToMessageBody();

        using var smtp = new SmtpClient();
        try
        {
            await smtp.ConnectAsync(correo.Host.Trim(), correo.Puerto,
                correo.Puerto == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls, ct);
            await smtp.AuthenticateAsync(correo.Usuario.Trim(), correo.Clave.Replace(" ", ""), ct);
            await smtp.SendAsync(mensaje, ct);
            await smtp.DisconnectAsync(true, ct);
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "No se pudo enviar el correo a {Destino}.", destino);
            throw;
        }
    }
}

public interface IAvisos
{
    Task CompraAsync(int usuarioId, int cursoId, string estado, int importe, CancellationToken ct = default);
}

public sealed class Avisos(AcademiaDb db, ICorreoSalida correo, ILogger<Avisos> log) : IAvisos
{
    public async Task CompraAsync(int usuarioId, int cursoId, string estado, int importe, CancellationToken ct = default)
    {
        if (!correo.Listo || estado is not ("approved" or "refunded" or "charged_back" or "partially_refunded")) return;
        var alumna = await db.Usuarios.AsNoTracking().Where(u => u.Id == usuarioId)
            .Select(u => new { u.Nombre, u.Email }).SingleOrDefaultAsync(ct);
        var titulo = await db.Cursos.AsNoTracking().Where(c => c.Id == cursoId).Select(c => c.Titulo).SingleOrDefaultAsync(ct) ?? "un curso";
        if (alumna == null) return;
        var pesos = importe.ToString("C0", CultureInfo.GetCultureInfo("es-AR"));
        var (asunto, texto) = estado == "approved"
            ? ($"Ya tenés {titulo}", $"{alumna.Nombre}, el pago de {pesos} por «{titulo}» quedó aprobado. Entrá a Mis cursos para empezar.")
            : ($"Actualizamos el pago de {titulo}", $"{alumna.Nombre}, el pago de {pesos} por «{titulo}» pasó a {estado}. Si fue una devolución, el acceso al aula se ajusta solo.");
        await Enviar(alumna.Email, asunto, texto, ct);
        if (correo.Buzon.Length > 0 && !string.Equals(correo.Buzon, alumna.Email, StringComparison.OrdinalIgnoreCase))
            await Enviar(correo.Buzon, $"[Academia] {asunto}", $"{alumna.Nombre} ({alumna.Email}): {texto}", ct);
    }

    async Task Enviar(string destino, string asunto, string texto, CancellationToken ct)
    {
        try { await correo.EnviarAsync(destino, asunto, texto, ct); }
        catch (Exception ex) { log.LogWarning(ex, "El aviso de compra no salió hacia {Destino}.", destino); }
    }
}
